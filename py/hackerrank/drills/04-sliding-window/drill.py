# DRILL 04 — sliding window pevné šířky
#
# Napiš:
#
#   from typing import List, Optional
#
#   def max_window_sum(nums: List[int], k: int) -> Optional[int]
#
# Vrať největší součet k po sobě jdoucích prvků. Když k <= 0 nebo
# k > len(nums), vrať None (v Go to bylo `(0, false)`).
#
# Musí být O(n): první okno sečti, další okna posouvej — jeden prvek přibude,
# jeden ubude. Žádné přepočítávání okna od nuly.
#
# Sval: `cur = sum(nums[:k])`, `best = cur`, pak
# `for i in range(k, len(nums)): cur += nums[i] - nums[i - k]`.
#
# 🧨 `max(sum(nums[i : i + k]) for i in ...)` vypadá elegantně a je O(n·k):
# každý slice je kopie a každý sum nový průchod.
# 🧨 Záporné k Python nezastaví: nums[:-1] je platný slice. Ohlídej ho sám.
# 🧨 None a součet 0 jsou obojí „falsy" — volající musí psát `is None`.
#
#   uv run pytest hackerrank/drills/04-sliding-window
