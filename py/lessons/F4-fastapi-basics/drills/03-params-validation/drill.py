# DRILL 03 — query parametry: omezení, defaulty, Literal
#            (≈ ParseIntPipe + DefaultValuePipe + ParseEnumPipe, jen deklarací)
#
# Napiš `app = FastAPI()` s jednou routou:
#
#   GET /search?q=&limit=&offset=&sort=&tag=
#
#     q       povinný, 2–50 znaků
#     limit   int 1–100, default 20
#     offset  int ≥ 0, default 0
#     sort    "asc" nebo "desc", default "asc"
#     tag     opakovatelný (?tag=a&tag=b), volitelný
#
#   → 200 {"q": "dune", "limit": 20, "offset": 0, "sort": "asc", "tags": []}
#
# Všechno ostatní je 422 a ty kvůli tomu nenapíšeš ani jeden `if`.
#
# Sval: `q: Annotated[str, Query(min_length=2, max_length=50)]`,
#       `limit: Annotated[int, Query(ge=1, le=100)] = 20`,
#       `sort: Literal["asc", "desc"] = "asc"`,
#       `tag: Annotated[list[str] | None, Query()] = None`
#       (seznam bez `Query()` by FastAPI hledal v těle requestu).
#
#   uv run pytest lessons/F4-fastapi-basics/drills/03-params-validation
