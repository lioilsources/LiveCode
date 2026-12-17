import copy
import time

import pytest

from task import merge_intervals


@pytest.mark.parametrize(
    ("intervals", "want"),
    [
        pytest.param([[1, 3], [8, 10], [2, 6], [15, 18]], [[1, 6], [8, 10], [15, 18]], id="sample"),
        pytest.param([[1, 3], [3, 5]], [[1, 5]], id="touching"),
        pytest.param([[1, 10], [2, 3], [4, 5]], [[1, 10]], id="nested-end-must-not-shrink"),
        pytest.param([[5, 6], [1, 2]], [[1, 2], [5, 6]], id="no-overlap"),
        pytest.param([[1, 1]], [[1, 1]], id="single"),
        pytest.param([], [], id="empty"),
        pytest.param([[1, 2], [2, 3], [3, 4], [10, 11]], [[1, 4], [10, 11]], id="chain"),
        pytest.param([[-5, -1], [-3, 2], [3, 4]], [[-5, 2], [3, 4]], id="negative"),
    ],
)
def test_merge_intervals(intervals: list[list[int]], want: list[list[int]]) -> None:
    assert merge_intervals(intervals) == want


def test_does_not_mutate_input() -> None:
    intervals = [[8, 10], [1, 3], [2, 6]]
    before = copy.deepcopy(intervals)

    got = merge_intervals(intervals)

    assert got == [[1, 6], [8, 10]]
    assert intervals == before, (
        "vstup se změnil — `intervals.sort()` přeháže list volajícího a `merged.append(interval)` "
        "vloží TENTÝŽ vnitřní list, takže `merged[-1][1] = …` přepíše i vstup"
    )


def test_large() -> None:
    n = 40_000
    disjoint = [[3 * i, 3 * i + 1] for i in range(n - 1, -1, -1)]  # pozpátku, nic se nepřekrývá
    chain = [[i, i + 1] for i in range(n - 1, -1, -1)]  # všechno se dotýká → jeden interval

    start = time.perf_counter()
    got_disjoint = merge_intervals(disjoint)
    got_chain = merge_intervals(chain)
    elapsed = time.perf_counter() - start

    assert got_disjoint == [[3 * i, 3 * i + 1] for i in range(n)]
    assert got_chain == [[0, n]]
    assert elapsed < 2.0, f"2× 4·10^4 intervalů trvalo {elapsed:.1f} s — porovnáváš každý s každým?"
