"""Unit testy OrdersService s ručně psaným fake skladem. Žádné HTTP, žádný FastAPI."""

import asyncio
import itertools
from datetime import UTC, datetime

import pytest

from errors import InvalidOrder, OrderNotFound, OutOfStock, UnknownSku
from service import OrderItem, OrdersService

NOW = datetime(2026, 1, 5, 12, 0, tzinfo=UTC)


class FakeInventory:
    """Fake portu `InventoryPort`: sklad ve slovníku + záznam volání.

    Nedědí nic. `Protocol` je strukturální, stačí mít správné metody.
    Každá metoda obsahuje `await asyncio.sleep(0)`: opravdové místo přepnutí,
    jako u I/O, aby se souběžná volání mohla proplést.
    """

    def __init__(self, stock: dict[str, int], prices: dict[str, int]) -> None:
        self.stock = dict(stock)
        self.prices = dict(prices)
        self.calls: list[tuple[str, str, int]] = []
        self.reserve_errors: dict[str, Exception] = {}  # sku → chyba infrastruktury

    async def price_cents(self, sku: str) -> int:
        await asyncio.sleep(0)
        if sku not in self.prices:
            raise UnknownSku(sku)
        return self.prices[sku]

    async def reserve(self, sku: str, qty: int) -> None:
        self.calls.append(("reserve", sku, qty))
        await asyncio.sleep(0)
        if sku in self.reserve_errors:
            raise self.reserve_errors[sku]
        if sku not in self.stock:
            raise UnknownSku(sku)
        if qty > self.stock[sku]:
            raise OutOfStock(sku, requested=qty, available=self.stock[sku])
        self.stock[sku] -= qty

    async def release(self, sku: str, qty: int) -> None:
        self.calls.append(("release", sku, qty))
        await asyncio.sleep(0)
        self.stock[sku] += qty

    def released(self) -> list[tuple[str, int]]:
        return sorted((sku, qty) for op, sku, qty in self.calls if op == "release")


STOCK = {"A": 10, "B": 5, "C": 1}
PRICES = {"A": 250, "B": 1000, "C": 99}


@pytest.fixture
def inventory() -> FakeInventory:
    return FakeInventory(STOCK, PRICES)


@pytest.fixture
def service(inventory: FakeInventory) -> OrdersService:
    ids = (f"ord-{n}" for n in itertools.count(1))
    return OrdersService(inventory, clock=lambda: NOW, new_id=lambda: next(ids))


def items(*pairs: tuple[str, int]) -> list[OrderItem]:
    return [OrderItem(sku, qty) for sku, qty in pairs]


# --- place_order ------------------------------------------------------------------


async def test_place_order_reserves_every_item(service: OrdersService, inventory: FakeInventory) -> None:
    order = await service.place_order(items(("A", 3), ("B", 2)))

    assert inventory.stock == {"A": 7, "B": 3, "C": 1}
    assert sorted(inventory.calls) == [("reserve", "A", 3), ("reserve", "B", 2)]  # pořadí rezervací není předepsané
    assert order.items == (OrderItem("A", 3), OrderItem("B", 2))
    assert order.status == "reserved"


async def test_place_order_computes_total_in_cents(service: OrdersService) -> None:
    order = await service.place_order(items(("A", 3), ("B", 2)))

    assert order.total_cents == 3 * 250 + 2 * 1000
    assert type(order.total_cents) is int


async def test_place_order_takes_id_and_time_from_injected_dependencies(service: OrdersService) -> None:
    first = await service.place_order(items(("A", 1)))
    second = await service.place_order(items(("A", 1)))

    assert (first.id, second.id) == ("ord-1", "ord-2")
    assert first.created_at == NOW


async def test_placed_order_can_be_read_back(service: OrdersService) -> None:
    order = await service.place_order(items(("A", 1)))

    assert service.get_order(order.id) == order


async def test_out_of_stock_on_the_third_item_releases_the_first_two(
    service: OrdersService, inventory: FakeInventory
) -> None:
    with pytest.raises(OutOfStock) as excinfo:
        await service.place_order(items(("A", 3), ("B", 2), ("C", 2)))  # C je jen 1 kus

    assert (excinfo.value.sku, excinfo.value.requested, excinfo.value.available) == ("C", 2, 1)
    assert inventory.stock == STOCK, "všechno, nebo nic: sklad musí být přesně jako před objednávkou"
    assert inventory.released() == [("A", 3), ("B", 2)], "vrací se jen to, co se opravdu zarezervovalo"


async def test_unknown_sku_on_a_later_item_releases_the_earlier_ones(
    service: OrdersService, inventory: FakeInventory
) -> None:
    with pytest.raises(UnknownSku) as excinfo:
        await service.place_order(items(("A", 3), ("NOPE", 1)))

    assert excinfo.value.sku == "NOPE"
    assert inventory.stock == STOCK


async def test_infrastructure_error_also_rolls_back_and_propagates_unchanged(
    service: OrdersService, inventory: FakeInventory
) -> None:
    boom = ConnectionError("inventory is down")
    inventory.reserve_errors["C"] = boom

    with pytest.raises(ConnectionError) as excinfo:
        await service.place_order(items(("A", 3), ("B", 2), ("C", 1)))

    # Rollback jen v `except OutOfStock:` by tady nechal A a B zarezervované napořád.
    assert excinfo.value is boom
    assert inventory.stock == STOCK
    assert inventory.released() == [("A", 3), ("B", 2)]


@pytest.mark.parametrize(
    "bad_items",
    [
        pytest.param([], id="no items"),
        pytest.param([("A", 0)], id="qty 0"),
        pytest.param([("A", 1), ("B", -2)], id="negative qty"),
        pytest.param([("A", 1), ("A", 2)], id="duplicate sku"),
    ],
)
async def test_invalid_order_is_rejected_before_touching_the_inventory(
    service: OrdersService, inventory: FakeInventory, bad_items: list[tuple[str, int]]
) -> None:
    # Dataclass nevaliduje a service se volá i mimo HTTP (fronta, CLI). Hlídá se sama.
    with pytest.raises(InvalidOrder):
        await service.place_order(items(*bad_items))

    assert inventory.calls == []
    assert inventory.stock == STOCK


async def test_concurrent_orders_cannot_both_take_the_last_pieces(
    service: OrdersService, inventory: FakeInventory
) -> None:
    results = await asyncio.gather(
        service.place_order(items(("B", 3))),
        service.place_order(items(("B", 3))),  # B je 5 kusů: projde jen jedna
        return_exceptions=True,
    )

    assert sorted(type(r).__name__ for r in results) == ["Order", "OutOfStock"]
    assert inventory.stock["B"] == 2


# --- get_order ------------------------------------------------------------------


def test_get_unknown_order_raises_order_not_found(service: OrdersService) -> None:
    with pytest.raises(OrderNotFound) as excinfo:
        service.get_order("nope")

    assert excinfo.value.order_id == "nope"


# --- cancel_order -----------------------------------------------------------------


async def test_cancel_releases_stock_and_marks_the_order_cancelled(
    service: OrdersService, inventory: FakeInventory
) -> None:
    order = await service.place_order(items(("A", 4), ("B", 5)))
    assert inventory.stock == {"A": 6, "B": 0, "C": 1}

    cancelled = await service.cancel_order(order.id)

    assert cancelled.status == "cancelled"
    assert inventory.stock == STOCK
    assert service.get_order(order.id).status == "cancelled"
    assert cancelled.id == order.id and cancelled.total_cents == order.total_cents


async def test_cancel_is_idempotent(service: OrdersService, inventory: FakeInventory) -> None:
    order = await service.place_order(items(("A", 4)))

    first = await service.cancel_order(order.id)
    second = await service.cancel_order(order.id)

    assert (first.status, second.status) == ("cancelled", "cancelled")
    assert inventory.released() == [("A", 4)], "druhé zrušení už na sklad nic nevrací"
    assert inventory.stock == STOCK


async def test_concurrent_cancels_release_stock_only_once(
    service: OrdersService, inventory: FakeInventory
) -> None:
    order = await service.place_order(items(("A", 4)))

    results = await asyncio.gather(service.cancel_order(order.id), service.cancel_order(order.id))

    # Kontrola stavu → await release → přepnutí stavu je race i v jednom vlákně:
    # druhé zrušení projde kontrolou, zatímco první čeká na sklad.
    assert [r.status for r in results] == ["cancelled", "cancelled"]
    assert inventory.released() == [("A", 4)]
    assert inventory.stock == STOCK


async def test_cancel_unknown_order_raises_order_not_found(service: OrdersService) -> None:
    with pytest.raises(OrderNotFound):
        await service.cancel_order("nope")
