import time

import pytest

from drill import pair_with_sum


@pytest.mark.parametrize(
    ("nums", "target", "want"),
    [
        pytest.param([1, 2, 4, 7, 11], 9, (1, 3), id="middle-pair"),
        pytest.param([1, 2, 4, 7, 11], 12, (0, 4), id="outer-pair"),
        pytest.param([1, 2, 4, 7, 11], 100, None, id="no-pair"),
        pytest.param([-5, -1, 0, 3, 8], 2, (1, 3), id="negative-numbers"),
        pytest.param([3, 3], 6, (0, 1), id="two-equal-elements"),
        pytest.param([3], 6, None, id="single-element-cannot-pair-with-itself"),
        pytest.param([], 0, None, id="empty"),
    ],
)
def test_pair_with_sum(nums: list[int], target: int, want: tuple[int, int] | None) -> None:
    assert pair_with_sum(nums, target) == want


def test_is_linear() -> None:
    n = 100_000
    nums = [2 * i for i in range(n)]  # sudá čísla → lichý target nemá řešení
    target = 2 * n + 1  # uprostřed rozsahu součtů: nepomůže ani předčasný break

    start = time.perf_counter()
    got = pair_with_sum(nums, target)
    elapsed = time.perf_counter() - start

    assert got is None, "řešení neexistuje"
    assert elapsed < 2.0, f"trvalo {elapsed:.1f} s — to není O(n) (dva cykly? `x in list`?)"
