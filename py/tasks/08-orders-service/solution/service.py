"""Task 08 — OrdersService. Vzorové řešení.

Doménová logika objednávek. O HTTP ani o Pydanticu neví nic.
"""

from collections.abc import Callable, Sequence
from dataclasses import dataclass, replace
from datetime import UTC, datetime
from typing import Literal
from uuid import uuid4

from errors import InvalidOrder, OrderNotFound
from inventory import InventoryPort


@dataclass(frozen=True)
class OrderItem:
    sku: str
    qty: int


@dataclass(frozen=True)
class Order:
    id: str
    items: tuple[OrderItem, ...]
    total_cents: int
    status: Literal["reserved", "cancelled"]
    created_at: datetime


def utc_now() -> datetime:
    return datetime.now(UTC)


def new_uuid() -> str:
    return str(uuid4())


class OrdersService:
    def __init__(
        self,
        inventory: InventoryPort,
        *,
        clock: Callable[[], datetime] = utc_now,
        new_id: Callable[[], str] = new_uuid,
    ) -> None:
        self._inventory = inventory
        self._clock = clock
        self._new_id = new_id
        self._orders: dict[str, Order] = {}

    async def place_order(self, items: Sequence[OrderItem]) -> Order:
        # 1) Validace dřív, než se sáhne na sklad. Dataclass sama nic nehlídá
        #    a service nesmí spoléhat na to, že ji volá jen HTTP vrstva.
        if not items:
            raise InvalidOrder("order must have at least one item")
        if any(item.qty < 1 for item in items):
            raise InvalidOrder("qty must be at least 1")
        if len({item.sku for item in items}) != len(items):
            raise InvalidOrder("each SKU may appear only once")

        # 2) Rezervace řádek po řádku. Každý `await` je místo, kde může běžet jiný
        #    request, takže „nejdřív zkontroluj všechno, pak odečti" by byl race.
        #    Atomická je jen jedna `reserve`. Celek držím kompenzací: co jsem
        #    stihl zarezervovat, při chybě vrátím (saga v malém).
        reserved: list[OrderItem] = []
        total_cents = 0
        try:
            for item in items:
                price = await self._inventory.price_cents(item.sku)
                await self._inventory.reserve(item.sku, item.qty)
                reserved.append(item)  # až PO úspěchu: řádek, který selhal, se nevrací
                total_cents += price * item.qty
        except BaseException:
            # BaseException: i zrušený request (CancelledError) musí rezervace vrátit.
            # Nejen OutOfStock: stejně tak UnknownSku nebo spadlé spojení.
            for item in reversed(reserved):
                await self._inventory.release(item.sku, item.qty)
            raise

        order = Order(
            id=self._new_id(),
            items=tuple(items),
            total_cents=total_cents,
            status="reserved",
            created_at=self._clock(),
        )
        self._orders[order.id] = order
        return order

    def get_order(self, order_id: str) -> Order:
        try:
            return self._orders[order_id]
        except KeyError:
            raise OrderNotFound(order_id) from None

    async def cancel_order(self, order_id: str) -> Order:
        order = self.get_order(order_id)
        if order.status == "cancelled":
            return order  # idempotentní: druhé zrušení na sklad nic nevrací

        # Stav přepnu PŘED prvním `await`. Kdyby přepnutí přišlo až po `release`,
        # dvě souběžná zrušení by obě prošla kontrolou výš a vrátila zboží dvakrát.
        cancelled = replace(order, status="cancelled")
        self._orders[order_id] = cancelled
        for item in order.items:
            await self._inventory.release(item.sku, item.qty)
        return cancelled
