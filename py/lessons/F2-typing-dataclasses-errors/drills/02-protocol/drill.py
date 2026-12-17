# DRILL 02 — Protocol: Go interface v Pythonu
#
# Napiš:
#
#   class HasId(Protocol)                  — id jen pro čtení: `@property def id(self) -> str`
#
#   def index_by_id[T: HasId](items: Iterable[T]) -> dict[str, T]
#     - {id: prvek}; při stejném id vyhrává poslední
#
#   @runtime_checkable
#   class Closer(Protocol)                 — jediná metoda: close(self) -> None
#
#   def close_all(resources: Iterable[object]) -> int
#     - zavolá close() na všem, co splňuje Closer; ostatní přeskočí
#     - vrátí počet zavřených
#
# Test ti podstrčí třídy, které z HasId ani Closer NEDĚDÍ: stačí jim tvar.
#
# Sval: `class X(Protocol):` + tělo `...`, protokol jako bound `[T: HasId]`
# (≈ Go `[T interface{ GetID() string }]`), `@runtime_checkable` + `isinstance`
# (≈ Go `c, ok := x.(io.Closer)`).
#
#   uv run pytest lessons/F2-typing-dataclasses-errors/drills/02-protocol
#   uv run mypy lessons/F2-typing-dataclasses-errors/drills/02-protocol
