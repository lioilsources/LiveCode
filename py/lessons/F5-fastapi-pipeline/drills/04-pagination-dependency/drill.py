# DRILL 04 — stránkování jako znovupoužitelná dependency
#            (≈ Nest pipe na @Query(); Go: parsePage(r) volané z každého handleru)
#
# Data natvrdo:
#
#   USERS = [f"user-{i}" for i in range(1, 46)]      # 45 položek
#   ORDERS = [f"order-{i}" for i in range(1, 8)]     # 7 položek
#
# Napiš:
#
#  1. @dataclass(frozen=True) class Page: limit: int; offset: int
#  2. def pagination(limit=20, offset=0) -> Page
#       limit:  1..100   (mimo rozsah → 422)
#       offset: >= 0     (záporný → 422)
#     Omezení patří do Annotated[int, Query(ge=..., le=...)], default za `=`.
#     Funkce pak jde zavolat i bez FastAPI: pagination() == Page(limit=20, offset=0).
#  3. PageDep = Annotated[Page, Depends(pagination)]
#  4. `app = FastAPI()`, dvě routy se STEJNOU dependency:
#     - GET /users   → {"items": [...], "total": 45, "limit": ..., "offset": ...}
#     - GET /orders  → totéž nad ORDERS
#     items = výřez [offset : offset + limit]
#
#  Hodnotu mimo rozsah neořezávej potichu (limit=1000 → 100). Klient má dostat 422
#  a tu za tebe vyrobí FastAPI z `ge` / `le`.
#
# Sval: def dep(x: Annotated[int, Query(ge=1, le=100)] = 20) -> Page
#       Alias = Annotated[Page, Depends(dep)]; def route(page: Alias) -> ...
#
#   uv run pytest lessons/F5-fastapi-pipeline/drills/04-pagination-dependency
