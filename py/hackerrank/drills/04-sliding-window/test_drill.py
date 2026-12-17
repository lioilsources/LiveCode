import time
from itertools import accumulate

import pytest

from drill import max_window_sum


@pytest.mark.parametrize(
    ("nums", "k", "want"),
    [
        pytest.param([1, 4, 2, 10, 2, 3, 1, 0, 20], 4, 24, id="window-in-the-middle"),
        pytest.param([-1, -2, -3, -4], 2, -3, id="all-negative"),  # best nezačínej na 0!
        pytest.param([5], 1, 5, id="single-element"),
        pytest.param([1, 2, 3], 3, 6, id="window-is-the-whole-list"),
        pytest.param([1, 2, 3], 4, None, id="k-too-big"),
        pytest.param([1, 2, 3], 0, None, id="k-zero"),
        pytest.param([1, 2, 3], -1, None, id="k-negative"),  # nums[:-1] by tiše prošlo
        pytest.param([], 1, None, id="empty"),
    ],
)
def test_max_window_sum(nums: list[int], k: int, want: int | None) -> None:
    assert max_window_sum(nums, k) == want


def test_zero_sum_is_not_none() -> None:
    got = max_window_sum([-1, 1], 2)
    assert got == 0
    assert got is not None, "součet 0 je platný výsledek, None znamená „okno neexistuje“"


def test_is_linear() -> None:
    n = 200_000
    nums = [i % 7 for i in range(n)]
    nums[-1] = 1000  # nejlepší okno je to poslední — nesmíš ho přeskočit
    k = n // 2
    prefix = [0, *accumulate(nums)]
    want = max(prefix[i + k] - prefix[i] for i in range(n - k + 1))

    start = time.perf_counter()
    got = max_window_sum(nums, k)
    elapsed = time.perf_counter() - start

    assert got == want
    assert elapsed < 2.0, f"trvalo {elapsed:.1f} s — přepočítáváš okno od nuly (`sum(nums[i:i+k])`)?"
