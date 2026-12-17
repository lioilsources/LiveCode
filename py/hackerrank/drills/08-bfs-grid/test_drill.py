import time

import pytest

from drill import shortest_path


@pytest.mark.parametrize(
    ("grid", "want"),
    [
        pytest.param(["S..E"], 3, id="straight-line"),
        pytest.param(
            [
                "S.#",
                ".##",
                "..E",
            ],
            4,
            id="around-the-wall",
        ),
        pytest.param(["S#E"], -1, id="unreachable"),  # nc = -1 by v Pythonu ukázalo rovnou na 'E'
        pytest.param(
            [
                "S.#",
                "###",
                "E.#",
            ],
            -1,
            id="unreachable-row-wraparound",  # nr = -1 je poslední řádek, ne chyba
        ),
        pytest.param(["SE"], 1, id="start-next-to-end"),
        pytest.param(
            [
                "S.#.....",
                ".##.###.",
                "....#...",
                "###.#.#E",
                ".....#..",
            ],
            14,
            id="maze",
        ),
    ],
)
def test_shortest_path(grid: list[str], want: int) -> None:
    assert shortest_path(grid) == want, "\n" + "\n".join(grid)


def test_big_open_grid() -> None:
    n = 200
    row = "." * n
    grid = [row] * n
    grid[0] = "S" + row[1:]
    grid[-1] = row[:-1] + "E"

    start = time.perf_counter()
    got = shortest_path(grid)
    elapsed = time.perf_counter() - start

    assert got == 2 * (n - 1)
    assert elapsed < 2.0, f"200×200 trvalo {elapsed:.1f} s — navštívené v listu (`in` je O(n))?"
