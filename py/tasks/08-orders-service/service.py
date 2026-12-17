"""Task 08 — OrdersService. Zadání: README.md.

Doménová logika objednávek. O HTTP ani o Pydanticu neví nic.
"""

from collections.abc import Callable, Sequence
from dataclasses import dataclass
from datetime import UTC, datetime
from typing import Literal
from uuid import uuid4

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
        """Zvaliduje, zarezervuje VŠECHNY položky (jinak žádnou), spočítá cenu a objednávku uloží.

        Prázdný seznam, qty < 1 nebo stejné SKU dvakrát → InvalidOrder, na sklad se nesáhne.
        Když kterákoli rezervace selže (OutOfStock, UnknownSku, cokoli jiného),
        už hotové rezervace se vrátí a chyba letí dál beze změny.
        """
        raise NotImplementedError("TODO")

    def get_order(self, order_id: str) -> Order:
        """Neexistuje → OrderNotFound."""
        raise NotImplementedError("TODO")

    async def cancel_order(self, order_id: str) -> Order:
        """Vrátí zásoby, status `cancelled`. Idempotentní: druhé zrušení už nic nevrací."""
        raise NotImplementedError("TODO")
