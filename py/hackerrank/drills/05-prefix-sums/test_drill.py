import time

import pytest

from drill import Prefix


@pytest.mark.parametrize(
    ("left", "right", "want"),
    [
        pytest.param(0, 5, 3, id="whole-list"),
        pytest.param(0, 0, 3, id="first-element"),  # left == 0: pre[left - 1] by sáhlo na pre[-1]
        pytest.param(5, 5, -9, id="last-element"),
        pytest.param(1, 3, 4, id="middle"),
        pytest.param(2, 4, 10, id="middle-2"),
    ],
)
def test_sum(left: int, right: int, want: int) -> None:
    prefix = Prefix([3, -1, 4, 1, 5, -9])
    assert prefix.sum(left, right) == want


def test_empty_list_does_not_crash() -> None:
    Prefix([])


def test_sum_is_constant_time() -> None:
    n, queries = 200_000, 50_000
    prefix = Prefix([1] * n)

    start = time.perf_counter()
    total = 0
    for q in range(queries):
        total += prefix.sum(0, n - 1 - q % 1000)
    elapsed = time.perf_counter() - start

    assert total == sum(n - q % 1000 for q in range(queries))
    assert elapsed < 2.0, f"5·10^4 dotazů trvalo {elapsed:.1f} s — sum iteruje nebo dělá slice?"
