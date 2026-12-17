import time

import pytest

from task import count_pairs

INT32_MAX = 2**31 - 1
INT32_MIN = -(2**31)


def test_sample() -> None:
    assert count_pairs([1, 5, 3, 4, 2], 2) == 3


@pytest.mark.parametrize(
    ("arr", "k", "want"),
    [
        pytest.param([1, 2, 3], 5, 0, id="no-pair"),
        pytest.param([10, 20, 30, 40], 10, 3, id="all-neighbours"),
        pytest.param([-3, 0, 3, -6], 3, 3, id="negative-numbers"),
        pytest.param([7, 1, 4], 3, 2, id="order-does-not-matter"),
        # V Go tyhle dva testy hlídají přetečení int32 (x + k). Python int nepřetéká,
        # takže projdou samy — jsou tu, abys viděl, co v Pythonu řešit NEMUSÍŠ.
        pytest.param([INT32_MAX, INT32_MIN], 1, 0, id="int32-edge-no-wraparound"),
        pytest.param([INT32_MAX, 0], INT32_MAX, 1, id="int32-edge-valid-pair"),
    ],
)
def test_count_pairs(arr: list[int], k: int, want: int) -> None:
    assert count_pairs(arr, k) == want


def test_large() -> None:
    n = 150_000
    arr = [i * 3 for i in range(n)]  # 0, 3, 6, … → každý má partnera s rozdílem 3 kromě posledního

    start = time.perf_counter()
    got = count_pairs(arr, 3)
    elapsed = time.perf_counter() - start

    assert got == n - 1
    assert elapsed < 2.0, f"n = 1,5·10^5 trvalo {elapsed:.1f} s — `x + k in arr` na listu je O(n), použij set"
