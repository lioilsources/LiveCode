import time

import pytest

from task import count_islands


@pytest.mark.parametrize(
    ("grid", "want"),
    [
        pytest.param(["11000", "11000", "00100", "00011"], 3, id="sample"),
        pytest.param(["111", "111"], 1, id="one-big-island"),
        pytest.param(["000", "000"], 0, id="only-water"),
        pytest.param(["10", "01"], 2, id="diagonal-does-not-connect"),
        pytest.param([], 0, id="empty-grid"),
        pytest.param([""], 0, id="zero-columns"),
        pytest.param(["1011101"], 3, id="single-row"),
        # jeden sloupec: `[[False] * cols] * rows` sdílí řádky → druhý ostrov vypadá navštívený
        pytest.param(["1", "0", "1"], 2, id="single-column"),
        pytest.param(["111", "101", "111"], 1, id="ring"),
        # záporný index se přetočí: bez kontroly hranic by se levý a pravý sloupec „spojily"
        pytest.param(["101", "101"], 2, id="no-wraparound-between-edges"),
    ],
)
def test_count_islands(grid: list[str], want: int) -> None:
    assert count_islands(grid) == want


def test_large() -> None:
    n = 200
    # šachovnice → n*n/2 ostrovů o jedné buňce; plná mřížka → 1 ostrov o 40 000 buňkách
    board = ["".join("1" if (r + c) % 2 == 0 else "0" for c in range(n)) for r in range(n)]
    full = ["1" * n] * n

    start = time.perf_counter()
    got_board = count_islands(board)
    got_full = count_islands(full)  # rekurzivní DFS tady skončí na RecursionError
    elapsed = time.perf_counter() - start

    assert got_board == n * n // 2
    assert got_full == 1
    assert elapsed < 2.0, f"2× 200×200 trvalo {elapsed:.1f} s — navštívené v listu (`in` je O(n))?"
