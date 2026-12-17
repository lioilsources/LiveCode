import time

import pytest

from drill import most_frequent


@pytest.mark.parametrize(
    ("nums", "want"),
    [
        pytest.param([1, 2, 2, 3, 2], 2, id="clear-winner"),
        pytest.param([7], 7, id="single-element"),
        pytest.param([5, 3, 5, 3, 9], 3, id="tie-smallest-wins"),
        pytest.param([4, 9, 1, 6], 1, id="all-once-smallest-wins"),
        pytest.param([-2, -2, 0, 0, -5], -2, id="negative-numbers"),
        pytest.param([0, 0, -2, -2, -5], -2, id="tie-smaller-value-seen-later"),
    ],
)
def test_most_frequent(nums: list[int], want: int) -> None:
    # dict drží pořadí vložení: „první nalezený" při shodě = první v nums, ne nejmenší
    assert most_frequent(nums) == want


def test_large_input_needs_a_counter() -> None:
    distinct = 50_000
    nums = list(range(distinct, 0, -1)) * 2 + [7]  # každá hodnota 2×, sedmička 3×

    start = time.perf_counter()
    got = most_frequent(nums)
    elapsed = time.perf_counter() - start

    assert got == 7
    assert elapsed < 2.0, f"10^5 čísel trvalo {elapsed:.1f} s — `nums.count(x)` v cyklu je O(n²)"
