# DRILL 01 — generické funkce (PEP 695): first a group_by
#
# Napiš:
#
#   def first[T](xs: Iterable[T], pred: Callable[[T], bool] | None = None) -> T | None
#
#  - první prvek, pro který `pred(x)` platí; bez `pred` prostě první prvek
#  - prázdný vstup / nic nevyhovuje → None
#  - 0 a "" jsou normální prvky: first([0, 1]) == 0
#  - líně: vstup nečti dál než k prvnímu nálezu (musí fungovat i na generátoru)
#
#   def group_by[T, K: Hashable](items: Iterable[T], key: Callable[[T], K]) -> dict[K, list[T]]
#
#  - klíče v pořadí prvního výskytu, prvky ve skupině v pořadí vstupu
#
# Sval: `def f[T](...)`, bound `[K: Hashable]` (≈ Go `K comparable`), `Iterable[T]`
# na vstupu, `Callable[[T], K]`, `for x in xs: ... return x`, `out.setdefault(k, []).append(x)`.
#
#   uv run pytest lessons/F2-typing-dataclasses-errors/drills/01-generic-fn
#   uv run mypy lessons/F2-typing-dataclasses-errors/drills/01-generic-fn
