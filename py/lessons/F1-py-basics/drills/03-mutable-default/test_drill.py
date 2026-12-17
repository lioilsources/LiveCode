from drill import Basket, add_tag


def test_add_tag_without_list_starts_empty_every_time() -> None:
    assert add_tag("a") == ["a"]
    assert add_tag("b") == ["b"], "mutable default: list vznikl jednou při `def` a pamatuje si minulé volání"


def test_add_tag_result_is_not_shared_between_calls() -> None:
    first = add_tag("a")
    first.append("leak")
    assert add_tag("b") == ["b"]


def test_add_tag_does_not_mutate_callers_list() -> None:
    mine = ["x"]
    out = add_tag("y", mine)
    assert out == ["x", "y"]
    assert mine == ["x"], "vrať nový list ([*tags, tag]); tags.append mění list volajícího"
    assert out is not mine


def test_add_tag_accepts_an_empty_list() -> None:
    mine: list[str] = []
    assert add_tag("y", mine) == ["y"]
    assert mine == []


def test_no_mutable_default_values() -> None:
    # i když default zrovna nemutuješ, `= []` v signatuře je mina pro příští úpravu
    for function in (add_tag, Basket.__init__):
        defaults = function.__defaults__ or ()
        assert not any(isinstance(d, (list, dict, set)) for d in defaults), "default má být None"


def test_baskets_do_not_share_items() -> None:
    a, b = Basket(), Basket()
    a.add("pen")
    assert a.items == ["pen"]
    assert b.items == [], "list patří do __init__ jako self.items = …, ne na úroveň třídy ani do defaultu"


def test_basket_copies_the_list_it_was_given() -> None:
    seed = ["pen"]
    basket = Basket(seed)
    basket.add("ink")
    assert basket.items == ["pen", "ink"]
    assert seed == ["pen"], "self.items = items je alias na list volajícího; udělej list(items)"
    seed.append("paper")
    assert basket.items == ["pen", "ink"]


def test_two_baskets_from_the_same_seed_are_independent() -> None:
    seed = ["pen"]
    a, b = Basket(seed), Basket(seed)
    a.add("ink")
    assert b.items == ["pen"]
