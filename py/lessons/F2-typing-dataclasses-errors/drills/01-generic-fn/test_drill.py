from collections.abc import Iterator

from drill import first, group_by


def numbers_then_boom(n: int) -> Iterator[int]:
    """Vydá 0..n-1; kdo si řekne o další prvek, nečte líně."""
    yield from range(n)
    raise AssertionError("first() má skončit u prvního nálezu, ne dočítat celý vstup")


def test_first_without_predicate() -> None:
    assert first([1, 2, 3]) == 1
    assert first("abc") == "a"
    assert first([]) is None


def test_first_returns_falsy_elements() -> None:
    # past: `xs[0] or None`, `filter(None, xs)` a podobné zkratky zahodí 0 a ""
    assert first([0, 1]) == 0
    assert first(["", "a"]) == ""
    assert first([False, True]) is False


def test_first_with_predicate() -> None:
    assert first([1, 3, 4, 6], lambda n: n % 2 == 0) == 4
    assert first([1, 3, 5], lambda n: n % 2 == 0) is None
    assert first([3, 0, 4], lambda n: n % 2 == 0) == 0
    assert first(["bob", "ann"], lambda s: s.startswith("a")) == "ann"


def test_first_works_on_a_generator() -> None:
    # generátor nejde indexovat (`xs[0]`) a je vždy truthy (`if xs`)
    assert first(n * n for n in [5, 6]) == 25
    assert first(n for n in range(0)) is None


def test_first_is_lazy() -> None:
    assert first(numbers_then_boom(3)) == 0
    assert first(numbers_then_boom(5), lambda n: n == 4) == 4


def test_group_by_keeps_first_seen_order() -> None:
    words = ["pear", "apple", "plum", "avocado", "cherry"]
    groups = group_by(words, lambda w: w[0])
    assert groups == {"p": ["pear", "plum"], "a": ["apple", "avocado"], "c": ["cherry"]}
    # dict drží pořadí vložení; sorted + itertools.groupby by dalo a, c, p
    assert list(groups) == ["p", "a", "c"]


def test_group_by_any_hashable_key() -> None:
    assert group_by([1, 2, 3, 4, 5], lambda n: n % 2 == 0) == {False: [1, 3, 5], True: [2, 4]}
    points = [(1, 1), (-1, 2), (3, 4)]
    assert group_by(points, lambda p: (p[0] > 0, p[1] > 0)) == {
        (True, True): [(1, 1), (3, 4)],
        (False, True): [(-1, 2)],
    }


def test_group_by_reads_any_iterable_once() -> None:
    assert group_by((w for w in ["aa", "b", "cc"]), len) == {2: ["aa", "cc"], 1: ["b"]}
    assert group_by([], len) == {}


def test_group_by_does_not_mutate_input() -> None:
    words = ["b", "a", "b"]
    group_by(words, lambda w: w)
    assert words == ["b", "a", "b"]


def test_written_with_pep695_type_parameters() -> None:
    # typové parametry z `def f[T](...)` jsou za běhu vidět v __type_params__
    # (u starého zápisu přes TypeVar je tuple prázdná); typy samotné ale nikdo nevynucuje
    assert len(first.__type_params__) == 1, "def first[T](...)"
    params = group_by.__type_params__
    assert len(params) == 2, "def group_by[T, K: Hashable](...)"
    assert any(p.__bound__ is not None for p in params), "klíč má mít bound: [K: Hashable] (≈ Go comparable)"
