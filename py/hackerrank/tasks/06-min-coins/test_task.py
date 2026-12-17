import time

import pytest

from task import min_coins


@pytest.mark.parametrize(
    ("coins", "amount", "want"),
    [
        pytest.param([1, 2, 5], 11, 3, id="sample"),
        pytest.param([1, 3, 4], 6, 2, id="greedy-fails"),
        pytest.param([2], 3, -1, id="impossible"),
        pytest.param([1], 0, 0, id="zero-amount"),
        pytest.param([7], 7, 1, id="exactly-one-coin"),
        pytest.param([186, 419, 83, 408], 6249, 20, id="big-coins"),
        pytest.param([5, 10], 3, -1, id="all-coins-too-big"),
    ],
)
def test_min_coins(coins: list[int], amount: int, want: int) -> None:
    assert min_coins(coins, amount) == want


def test_large() -> None:
    coins = [2 * i + 3 for i in range(50)]  # 3, 5, 7, …, 101 — samé liché mince
    # 20 000 je sudé → potřebuješ sudý počet lichých mincí; 20 000 / 101 > 198,
    # takže aspoň 199, a nejbližší sudé je 200 (200 × 101 = 20 200 ≥ 20 000, jde vyskládat).
    start = time.perf_counter()
    got = min_coins(coins, 20_000)  # rekurze s lru_cache tady skončí na RecursionError
    elapsed = time.perf_counter() - start

    assert got == 200
    assert elapsed < 2.0, f"amount = 2·10^4, 50 mincí trvalo {elapsed:.1f} s"
