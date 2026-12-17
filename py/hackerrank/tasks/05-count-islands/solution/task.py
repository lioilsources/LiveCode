from collections import deque
from typing import Deque, List, Tuple

DIRS = ((-1, 0), (1, 0), (0, -1), (0, 1))


def count_islands(grid: List[str]) -> int:
    """Vrátí počet ostrovů ('1') v mřížce, sousedství 4směrné."""
    if not grid or not grid[0]:
        return 0
    rows, cols = len(grid), len(grid[0])
    # str je neměnný → vlastní tabulka navštívených. NE [[False] * cols] * rows (R× tentýž řádek)!
    seen = [[False] * cols for _ in range(rows)]
    count = 0
    for r in range(rows):
        for c in range(cols):
            if grid[r][c] != "1" or seen[r][c]:
                continue
            count += 1
            seen[r][c] = True  # označ při vložení do fronty, ne až při vyjmutí
            queue: Deque[Tuple[int, int]] = deque([(r, c)])
            while queue:
                cr, cc = queue.popleft()  # O(1); list.pop(0) je O(n)
                for dr, dc in DIRS:
                    nr, nc = cr + dr, cc + dc
                    # hranice PRVNÍ: grid[-1] v Pythonu nespadne, vrátí poslední řádek
                    if 0 <= nr < rows and 0 <= nc < cols and grid[nr][nc] == "1" and not seen[nr][nc]:
                        seen[nr][nc] = True
                        queue.append((nr, nc))
    return count
