# DRILL 01 — paginate: generický stránkovací helper (≈ funkce nad slice s `[T any]`)
#
# Napiš:
#
#   @dataclass(frozen=True)
#   class Page[T]:
#       items: list[T]
#       total: int        # počet VŠECH položek, ne délka stránky
#       pages: int        # počet stránek
#       has_next: bool
#
#   def paginate[T](items: Sequence[T], page: int, size: int) -> Page[T]
#
#  - `page` je 1-based
#  - `page < 1` nebo `size < 1` → ValueError
#  - stránka za koncem → `items == []`, žádná chyba
#  - prázdný vstup → `total == 0`, `pages == 0`
#  - vstup nemutuj; `Page.items` je vždy nový `list` (i když přijde tuple)
#
# Sval: slice `items[start : start + size]` (za koncem vrátí prázdno, nehází),
#       strop bez floatů `-(-total // size)`, `has_next = page < pages`.
#
#   uv run pytest lessons/F6-testing-data/drills/01-paginate
