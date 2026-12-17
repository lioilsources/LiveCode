# DRILL 05 — None a defaulty: `is None`, ne `or` (≈ `??` vs `||` z Tracku D)
#
# Ve všech čtyřech funkcích jsou 0 a "" PLATNÉ hodnoty. Default patří jen za None.
#
#   def effective_limit(limit: int | None = None) -> int
#       None → 20; jinak limit, nejvýš 100                      0 → 0, 500 → 100
#
#   def search_term(q: str | None = None) -> str
#       None → "*"; jinak q beze změny                          "" → ""
#
#   def coalesce(*values: int | None) -> int | None
#       první hodnota, která není None; žádná taková → None     coalesce(None, 0, 5) → 0
#
#   def retries_from(config: dict[str, int | None]) -> int
#       klíč "retries" chybí nebo je None → 3; jinak hodnota    {"retries": 0} → 0
#
# Sval: `default if x is None else x`, `if x is not None:`, `d.get(key)`, `*args`.
#
#   uv run pytest lessons/F1-py-basics/drills/05-none-defaults
