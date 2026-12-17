# DRILL 08 — BFS na mřížce
#
# Napiš:
#
#   from typing import List
#
#   def shortest_path(grid: List[str]) -> int
#
# grid je obdélníková mřížka znaků: '.' volno, '#' zeď, 'S' start, 'E' cíl
# (každý právě jednou). Pohyb o 1 políčko ve 4 směrech. Vrať počet kroků
# nejkratší cesty S → E, nebo -1, když cesta neexistuje.
#
# Sval: `queue = deque([start])` + `queue.popleft()`, tabulka dist plná -1
# (slouží i jako visited) přes `[[-1] * cols for _ in range(rows)]`, směry
# jako čtyři dvojice (dr, dc), kontrola hranic PŘED přístupem do gridu.
# Žádná rekurze — limit je 1000 zanoření a mřížka 200×200 má 40 000 buněk.
#
# 🧨 Záporný index v Pythonu nespadne: grid[-1] je poslední řádek. Bez
# `0 <= nr < rows and 0 <= nc < cols` ti BFS proteče přes okraj na druhou
# stranu. (`try/except IndexError` chytí jen přetečení nahoru.)
# 🧨 `[[-1] * cols] * rows` je rows× TENTÝŽ řádek.
# 🧨 `list.pop(0)` je O(n); navštívené v listu + `(r, c) in visited` taky.
#
#   uv run pytest hackerrank/drills/08-bfs-grid
