# DRILL 02 — dict / Counter jako čítač (≈ map[int]int)
#
# Napiš:
#
#   from typing import List
#
#   def most_frequent(nums: List[int]) -> int
#
# Vrať hodnotu, která se v nums vyskytuje nejčastěji. Při shodě četností
# vrať NEJMENŠÍ takovou hodnotu. nums je neprázdné.
#
# Sval: `cnt = Counter(nums)` (ručně: `cnt[x] = cnt.get(x, 0) + 1`) a výběr
# vítěze jedním `min` s klíčem-tuplem: `min(cnt, key=lambda v: (-cnt[v], v))`.
#
# 🧨 `Counter(nums).most_common(1)` ani `max(cnt, key=cnt.get)` tie-break
# NEDĚLAJÍ: při shodě vyhraje hodnota, která byla v nums dřív (dict drží
# pořadí vložení). Na rozdíl od Go mapy je to deterministické — takže to
# projde sample a spadne až na skrytém testu.
# 🧨 `nums.count(x)` v cyklu je O(n) na každé volání, dohromady O(n²).
#
#   uv run pytest hackerrank/drills/02-count-freq
