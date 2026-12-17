import pytest

from drill import Page, paginate

ITEMS = list(range(1, 24))  # 1..23


@pytest.mark.parametrize(
    ("page", "size", "want_items", "want_pages", "want_next"),
    [
        (1, 10, [1, 2, 3, 4, 5, 6, 7, 8, 9, 10], 3, True),
        (2, 10, [11, 12, 13, 14, 15, 16, 17, 18, 19, 20], 3, True),
        (3, 10, [21, 22, 23], 3, False),
        (4, 10, [], 3, False),
        (2, 5, [6, 7, 8, 9, 10], 5, True),
        (1, 23, ITEMS, 1, False),
        (1, 100, ITEMS, 1, False),
        (23, 1, [23], 23, False),
    ],
    ids=[
        "first",
        "middle",
        "last-partial",
        "past-the-end",
        "other-size",
        "size-equals-total",
        "size-over-total",
        "size-one-last",
    ],
)
def test_paginate(page: int, size: int, want_items: list[int], want_pages: int, want_next: bool) -> None:
    got = paginate(ITEMS, page, size)

    assert isinstance(got, Page)
    assert got.items == want_items
    assert got.total == 23, "total je počet všech položek, ne délka stránky"
    assert got.pages == want_pages
    assert got.has_next is want_next


def test_last_page_that_is_exactly_full_has_no_next() -> None:
    # 20 položek po 10: druhá stránka je plná, a přesto poslední.
    # Chytá `has_next = len(items) == size` i `pages = total // size + 1`.
    got = paginate(list(range(20)), 2, 10)

    assert got.items == list(range(10, 20))
    assert got.pages == 2
    assert got.has_next is False


def test_empty_input() -> None:
    nothing: list[int] = []

    got = paginate(nothing, 1, 10)

    assert (got.items, got.total, got.pages, got.has_next) == ([], 0, 0, False)


def test_is_generic_and_accepts_any_sequence() -> None:
    got = paginate(("a", "b", "c"), 2, 2)  # tuple, ne list

    assert got.items == ["c"]
    assert isinstance(got.items, list), "Page.items má být list, i když přišel tuple"
    assert (got.total, got.pages) == (3, 2)


def test_does_not_mutate_or_alias_the_input() -> None:
    items = [1, 2, 3]

    got = paginate(items, 1, 10)
    got.items.append(99)  # kdyby `items` byl tentýž list, rozbil bych volajícímu data

    assert items == [1, 2, 3]


@pytest.mark.parametrize(("page", "size"), [(0, 10), (-1, 10), (1, 0), (1, -5)])
def test_invalid_page_or_size_raises_value_error(page: int, size: int) -> None:
    with pytest.raises(ValueError):
        paginate(ITEMS, page, size)
