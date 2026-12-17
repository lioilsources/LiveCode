# DRILL 05 — prefix sums
#
# Napiš:
#
#   from typing import List
#
#   class Prefix:
#       def __init__(self, nums: List[int]) -> None     # O(n) předpočet
#       def sum(self, left: int, right: int) -> int     # součet nums[left..right] včetně, O(1)
#
# Indexy jsou 0-based, left <= right, oba v rozsahu. Dotazů bude 5·10^4 nad
# polem o 2·10^5 prvcích, takže sum nesmí iterovat ani dělat slice.
#
# Sval: pre má len(nums) + 1 prvků, pre[i] = součet prvních i čísel,
# sum(left, right) = pre[right + 1] - pre[left]. Ta +1 je celé kouzlo — pak
# nemusíš řešit left == 0.
#
# 🧨 Bez té +1 napíšeš pre[left - 1] a pro left == 0 sáhneš na pre[-1]. Go by
# spadlo na panic; Python vrátí POSLEDNÍ prvek a tiše spočítá nesmysl.
#
#   uv run pytest hackerrank/drills/05-prefix-sums
