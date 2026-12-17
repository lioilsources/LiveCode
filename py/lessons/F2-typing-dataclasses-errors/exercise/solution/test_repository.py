from collections.abc import Iterator
from dataclasses import dataclass, replace

import pytest

from repository import DuplicateIdError, InMemoryRepository, NotFoundError, Page, RepositoryError
from stats import CustomerRevenue, Order, Status, status_counts, top_customers


@dataclass(frozen=True)
class Product:  # z HasId nedědí: stačí, že má id
    id: str
    name: str
    price: int
    category: str = "hw"


@dataclass(frozen=True)
class Cart:
    """Prázdný košík je falsy (má __len__). Repozitář si ho nesmí splést s „nenalezeno"."""

    id: str
    items: tuple[str, ...] = ()

    def __len__(self) -> int:
        return len(self.items)


MOUSE = Product("p1", "Mouse", 490)
BOOK = Product("p2", "Book", 490, category="books")
CABLE = Product("p3", "Cable", 99)


@pytest.fixture
def repo() -> InMemoryRepository[Product]:
    r = InMemoryRepository[Product]()
    for product in (MOUSE, BOOK, CABLE):
        r.add(product)
    return r


@pytest.fixture
def catalog() -> InMemoryRepository[Product]:
    r = InMemoryRepository[Product]()
    for i, (name, price) in enumerate([("C", 30), ("A", 10), ("E", 100), ("B", 9), ("D", 40)], start=1):
        r.add(Product(f"p{i}", name, price))
    return r


def names(page: Page[Product]) -> list[str]:
    return [p.name for p in page.items]


# --- add / find / get --------------------------------------------------------


def test_add_returns_the_entity_and_stores_it() -> None:
    r = InMemoryRepository[Product]()
    assert r.add(MOUSE) == MOUSE
    assert r.find("p1") == MOUSE
    assert r.get("p1") == MOUSE


def test_add_duplicate_id_raises_and_keeps_the_original(repo: InMemoryRepository[Product]) -> None:
    with pytest.raises(DuplicateIdError) as info:
        repo.add(Product("p1", "Imposter", 1))
    assert info.value.id == "p1"
    assert str(info.value) == "entity p1 already exists"
    assert repo.get("p1") == MOUSE


def test_find_returns_none_and_get_raises(repo: InMemoryRepository[Product]) -> None:
    assert repo.find("nope") is None
    with pytest.raises(NotFoundError) as info:
        repo.get("nope")
    assert info.value.id == "nope"
    assert str(info.value) == "entity nope not found"


def test_errors_share_a_root(repo: InMemoryRepository[Product]) -> None:
    assert issubclass(NotFoundError, RepositoryError)
    assert issubclass(DuplicateIdError, RepositoryError)
    with pytest.raises(RepositoryError):
        repo.get("nope")
    with pytest.raises(RepositoryError):
        repo.add(MOUSE)


def test_falsy_entity_is_not_missing() -> None:
    carts = InMemoryRepository[Cart]()
    empty = Cart("c1")
    assert not empty
    carts.add(empty)
    assert carts.find("c1") == empty
    # `if not entity: raise NotFoundError(...)` by tady spadlo; testuj `is None` / `in`
    assert carts.get("c1") == empty
    with pytest.raises(DuplicateIdError):
        carts.add(Cart("c1"))
    assert carts.update(Cart("c1", ("pen",))) == Cart("c1", ("pen",))
    carts.add(Cart("c2"))
    assert carts.delete("c2") is True


# --- update / delete ---------------------------------------------------------


def test_update_replaces_and_keeps_position(repo: InMemoryRepository[Product]) -> None:
    cheaper = replace(MOUSE, price=390)
    assert repo.update(cheaper) == cheaper
    assert repo.get("p1").price == 390
    assert [p.id for p in repo.page().items] == ["p1", "p2", "p3"]


def test_update_missing_raises_and_does_not_insert(repo: InMemoryRepository[Product]) -> None:
    with pytest.raises(NotFoundError) as info:
        repo.update(Product("p9", "Ghost", 1))
    assert info.value.id == "p9"
    assert repo.find("p9") is None, "update není upsert"
    assert repo.page().total == 3


def test_delete(repo: InMemoryRepository[Product]) -> None:
    assert repo.delete("p1") is True
    assert repo.delete("p1") is False
    assert repo.find("p1") is None
    assert repo.page().total == 2


# --- find_by -----------------------------------------------------------------


def test_find_by_predicate_in_insertion_order(repo: InMemoryRepository[Product]) -> None:
    assert repo.find_by(lambda p: p.category == "hw") == [MOUSE, CABLE]
    assert repo.find_by(lambda p: p.category == "hw" and p.price == 490) == [MOUSE]
    assert repo.find_by(lambda p: p.price > 10_000) == []
    assert len(repo.find_by(lambda p: True)) == 3


def test_returned_lists_are_not_internal_state(repo: InMemoryRepository[Product]) -> None:
    repo.find_by(lambda p: True).clear()
    repo.page().items.clear()
    assert len(repo.page().items) == 3
    assert len(repo.find_by(lambda p: True)) == 3


# --- page --------------------------------------------------------------------


def test_page_default_is_insertion_order(catalog: InMemoryRepository[Product]) -> None:
    page = catalog.page()
    assert isinstance(page, Page)
    assert page.total == 5
    assert names(page) == ["C", "A", "E", "B", "D"]
    assert names(catalog.page(reverse=True)) == ["D", "B", "E", "A", "C"]


def test_page_sort_key(catalog: InMemoryRepository[Product]) -> None:
    assert [p.price for p in catalog.page(sort_key=lambda p: p.price).items] == [9, 10, 30, 40, 100]
    assert names(catalog.page(sort_key=lambda p: p.name, reverse=True)) == ["E", "D", "C", "B", "A"]


def test_page_does_not_reorder_the_repository(catalog: InMemoryRepository[Product]) -> None:
    catalog.page(sort_key=lambda p: p.price)
    assert names(catalog.page()) == ["C", "A", "E", "B", "D"]


def test_page_offset_and_limit_apply_after_sorting(catalog: InMemoryRepository[Product]) -> None:
    page = catalog.page(sort_key=lambda p: p.name, reverse=True, offset=1, limit=2)
    assert names(page) == ["D", "C"]
    assert page.total == 5, "total = počet před stránkováním"
    assert names(catalog.page(offset=3)) == ["B", "D"]
    assert catalog.page(offset=10) == Page(items=[], total=5)
    assert catalog.page(limit=0) == Page(items=[], total=5)


def test_page_default_limit_is_20() -> None:
    r = InMemoryRepository[Product]()
    for i in range(25):
        r.add(Product(f"p{i:02d}", f"N{i}", i))
    page = r.page()
    assert (len(page.items), page.total) == (20, 25)
    assert page.items[-1].id == "p19"


def test_page_tuple_key_and_stability() -> None:
    r = InMemoryRepository[Product]()
    for i, (name, price) in enumerate([("B", 20), ("D", 10), ("A", 20), ("C", 10)], start=1):
        r.add(Product(f"p{i}", name, price))
    # tuple jako klíč: cena sestupně, jméno vzestupně
    assert names(r.page(sort_key=lambda p: (-p.price, p.name))) == ["A", "B", "C", "D"]
    # řazení je stabilní i s reverse=True: shody zůstávají v pořadí vložení
    # (`sorted(...)[::-1]` by je otočilo na A, B, C, D)
    assert names(r.page(sort_key=lambda p: p.price, reverse=True)) == ["B", "A", "D", "C"]
    assert names(r.page(sort_key=lambda p: p.price)) == ["D", "C", "B", "A"]


def test_page_rejects_negative_offset_and_limit(catalog: InMemoryRepository[Product]) -> None:
    # past: záporný index si slice tiše vyloží „od konce" (items[-1:19], items[0:-1])
    with pytest.raises(ValueError):
        catalog.page(offset=-1)
    with pytest.raises(ValueError):
        catalog.page(limit=-1)


# --- stats -------------------------------------------------------------------

ORDERS = [
    Order("1", "bob", 100, Status.PAID),
    Order("2", "ann", 50, Status.PAID),
    Order("3", "ann", 50, Status.PAID),
    Order("4", "cyril", 1000, Status.CANCELLED),
    Order("5", "dan", 30, Status.PAID),
    Order("6", "dan", 999),  # status = OPEN
]


def test_top_customers_sums_paid_only_and_breaks_ties_by_id() -> None:
    assert top_customers(ORDERS, 2) == [CustomerRevenue("ann", 100), CustomerRevenue("bob", 100)]
    # cyril nemá nic zaplaceného: ve výsledku není vůbec (ani s nulou)
    assert top_customers(ORDERS, 10) == [("ann", 100), ("bob", 100), ("dan", 30)]


def test_top_customers_edges() -> None:
    assert top_customers([], 3) == []
    assert top_customers(ORDERS, 0) == []
    assert isinstance(top_customers(ORDERS, 1)[0], CustomerRevenue)


def test_top_customers_reads_the_input_once() -> None:
    def stream() -> Iterator[Order]:
        yield from ORDERS

    # generátor jde projít jen jednou: druhý průchod by už nic nenašel
    assert top_customers(stream(), 3) == [("ann", 100), ("bob", 100), ("dan", 30)]


def test_status_counts_lists_every_status() -> None:
    assert status_counts(ORDERS) == {Status.OPEN: 1, Status.PAID: 4, Status.CANCELLED: 1}
    # Counter klíče s nulou nemá; tady mají být všechny stavy, v pořadí definice enumu
    assert status_counts([ORDERS[0]]) == {Status.OPEN: 0, Status.PAID: 1, Status.CANCELLED: 0}
    assert list(status_counts([])) == [Status.OPEN, Status.PAID, Status.CANCELLED]
    assert status_counts(o for o in ORDERS[:2]) == {Status.OPEN: 0, Status.PAID: 2, Status.CANCELLED: 0}


def test_stats_over_a_repository_of_orders() -> None:
    orders = InMemoryRepository[Order]()  # stejný repozitář, jiná entita
    for order in ORDERS:
        orders.add(order)
    paid = orders.find_by(lambda o: o.status is Status.PAID)
    assert top_customers(paid, 1) == [CustomerRevenue("ann", 100)]
    orders.update(replace(ORDERS[5], status=Status.PAID))  # dan: 30 + 999
    assert top_customers(orders.page(limit=100).items, 1) == [CustomerRevenue("dan", 1029)]
    assert status_counts(orders.page(limit=100).items)[Status.OPEN] == 0
