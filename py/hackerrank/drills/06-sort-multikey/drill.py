# DRILL 06 — řazení podle víc klíčů (≈ sort.Slice se dvěma klíči)
#
# Napiš:
#
#   from typing import List, NamedTuple
#
#   class Player(NamedTuple):
#       name: str
#       score: int
#
#   def rank(players: List[Player]) -> List[Player]
#
# Vrať NOVÝ list seřazený podle score sestupně; při stejném score podle
# name vzestupně (lexikograficky). Vstupní list zůstane nezměněný.
#
# Sval: `sorted(players, key=lambda p: (-p.score, p.name))` — klíč je tuple,
# tuply se porovnávají po složkách; sestupné číslo uděláš mínusem.
#
# 🧨 `players.sort(...)` řadí IN PLACE a vrací None — `return players.sort()`
# vrátí None. `sorted(...)` vrací nový list a vstup nechá být.
# 🧨 `reverse=True` otočí VŠECHNY složky klíče, tedy i jména.
#
#   uv run pytest hackerrank/drills/06-sort-multikey
