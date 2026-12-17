from dataclasses import FrozenInstanceError, is_dataclass

import pytest

from drill import Product, reprice


def test_is_a_dataclass_with_generated_repr_and_eq() -> None:
    p = Product("book-1", "Book", 25000, id="p1")
    assert is_dataclass(p)
    assert (p.sku, p.name, p.price_cents, p.tags, p.id) == ("book-1", "Book", 25000, (), "p1")
    assert p == Product("book-1", "Book", 25000, id="p1")
    assert p != Product("book-1", "Book", 19900, id="p1")
    assert "price_cents=25000" in repr(p)


def test_is_frozen() -> None:
    p = Product("book-1", "Book", 25000)
    with pytest.raises(FrozenInstanceError):
        p.price_cents = 1  # type: ignore[misc]
    assert p.price_cents == 25000


def test_usable_in_a_set_and_as_dict_key() -> None:
    # eq bez frozen=True nastaví __hash__ na None → TypeError: unhashable type
    a = Product("book-1", "Book", 25000, tags=("paper",), id="p1")
    same = Product("book-1", "Book", 25000, tags=("paper",), id="p1")
    other = Product("pen-1", "Pen", 900, id="p2")
    assert len({a, same, other}) == 2
    assert {a: "x"}[same] == "x"


def test_every_instance_gets_its_own_id() -> None:
    # past: `id: str = uuid4().hex` se vyhodnotí JEDNOU při definici třídy
    first, second = Product("a", "A", 1), Product("a", "A", 1)
    assert isinstance(first.id, str) and first.id
    assert first.id != second.id
    assert first != second


def test_post_init_validates() -> None:
    with pytest.raises(ValueError, match="sku must not be empty"):
        Product("", "Book", 100)
    with pytest.raises(ValueError, match="price_cents must be >= 0"):
        Product("book-1", "Book", -1)
    assert Product("free-1", "Free sample", 0).price_cents == 0


def test_reprice_returns_a_new_object() -> None:
    original = Product("book-1", "Book", 25000, tags=("paper", "cs"))
    cheaper = reprice(original, 19900)
    assert cheaper is not original
    assert cheaper.price_cents == 19900
    assert original.price_cents == 25000
    # ručně poskládaný `Product(p.sku, p.name, price, p.tags)` by vygeneroval nové id
    assert (cheaper.sku, cheaper.name, cheaper.tags) == ("book-1", "Book", ("paper", "cs"))
    assert cheaper.id == original.id


def test_reprice_runs_validation_again() -> None:
    original = Product("book-1", "Book", 25000)
    with pytest.raises(ValueError, match="price_cents must be >= 0"):
        reprice(original, -5)
