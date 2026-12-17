import pytest

from drill import Money


def test_repr_looks_like_the_constructor_call() -> None:
    assert repr(Money(1250, "CZK")) == "Money(1250, 'CZK')"
    # list (a hláška v assertu) používá repr prvků, ne str
    assert str([Money(5, "EUR")]) == "[Money(5, 'EUR')]"


def test_eq_compares_values_not_identity() -> None:
    assert Money(100, "CZK") == Money(100, "CZK")
    assert Money(100, "CZK") != Money(101, "CZK")
    assert Money(100, "CZK") != Money(100, "EUR")


def test_eq_with_foreign_type_is_false_not_an_exception() -> None:
    # nápověda: `if not isinstance(other, Money): return NotImplemented`
    assert (Money(100, "CZK") == 100) is False
    assert Money(100, "CZK") != "Money(100, 'CZK')"


def test_works_as_dict_key_and_in_set() -> None:
    # definuješ-li __eq__ bez __hash__, Python hash vypne → TypeError: unhashable type
    prices = {Money(100, "CZK"): "cheap"}
    assert prices[Money(100, "CZK")] == "cheap"
    assert len({Money(1, "CZK"), Money(1, "CZK"), Money(1, "EUR")}) == 2
    assert hash(Money(7, "USD")) == hash(Money(7, "USD"))


def test_add_returns_new_object_and_keeps_operands() -> None:
    a, b = Money(100, "CZK"), Money(250, "CZK")
    total = a + b
    assert total == Money(350, "CZK")
    assert total is not a and total is not b, "__add__ vrací nový objekt, nemění self"
    assert (a.amount_cents, b.amount_cents) == (100, 250)


def test_add_rejects_currency_mismatch() -> None:
    with pytest.raises(ValueError):
        Money(100, "CZK") + Money(100, "EUR")


def test_sum_works_with_a_start_value() -> None:
    # sum() volá __add__; bez startu by začal od int 0
    assert sum([Money(1, "CZK"), Money(2, "CZK")], Money(0, "CZK")) == Money(3, "CZK")
