# DRILL 03 — two pointers na seřazeném poli
#
# Napiš:
#
#   from typing import List, Optional, Tuple
#
#   def pair_with_sum(sorted_nums: List[int], target: int) -> Optional[Tuple[int, int]]
#
# sorted_nums je vzestupně seřazené. Vrať indexy (i, j), i < j, tak, že
# sorted_nums[i] + sorted_nums[j] == target. Když je řešení víc, vrať to
# s NEJMENŠÍM i. Když neexistuje, vrať None (v Go to bylo `ok == false`).
#
# Musí být O(n) — test to hlídá na 10^5 prvcích bez řešení, kde O(n²)
# v Pythonu běží desítky vteřin.
#
# Sval: i zleva, j zprava, `while i < j`, posun podle toho, jestli je součet
# malý nebo velký.
#
# 🧨 `target - x in sorted_nums` je taky O(n²): `in` na listu je lineární
# hledání, jen schované v C.
#
#   uv run pytest hackerrank/drills/03-two-pointers
