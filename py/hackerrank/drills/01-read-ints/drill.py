# DRILL 01 — čtení vstupu ve formátu HackerRanku (≈ bufio.Scanner + ScanWords)
#
# Napiš:
#
#   from typing import List, TextIO
#
#   def read_ints(stream: TextIO) -> List[int]
#
# Vstup: první token je n, následuje n celých čísel oddělených libovolným
# whitespace (mezery, \n, \r\n — nezáleží na tom, jak jsou rozložená do řádků).
# Vrať přesně těch n čísel; co je ve vstupu za nimi, tě nezajímá.
# Pro n = 0 vrať prázdný list.
# Chyba = ValueError: prázdný vstup, méně než n čísel, nebo token není číslo.
#
# Sval: `tokens = stream.read().split()` (celý vstup naráz; split() bez
# argumentu řeže na libovolném whitespace a nevrací prázdné tokeny)
# + `list(map(int, tokens[1 : n + 1]))`. int("x") hodí ValueError sám,
# prázdný vstup a krátký vstup musíš ohlídat ty.
#
# 🧨 Žádné `tokens.pop(0)` jako náhrada za Go `next()`: je O(n) na každý
# token, dohromady O(n²) — test má 5·10^5 čísel a nedoběhne. Chceš-li
# `next()`, tak `it = iter(tokens)` a `int(next(it))`.
#
#   uv run pytest hackerrank/drills/01-read-ints
