# DRILL 02 — query model: stránkování, řazení a filtr z URL jedním Pydantic modelem
#
# Napiš:
#
#   class ListQuery(BaseModel):
#       page   celé číslo >= 1, default 1
#       size   celé číslo 1..100, default 20
#       sort   jen "name" | "-name" | "price" | "-price", default "name"   (whitelist)
#       q      volitelný filtr, 1..50 znaků, default None  (prázdné `?q=` je chyba)
#       neznámý parametr je chyba
#
#   app = FastAPI()
#
#   GET /items  → 200 a přijatý dotaz zpátky jako JSON:
#                 {"page": 1, "size": 20, "sort": "name", "q": null}
#                 nevalidní dotaz → 422 (odpověď poskládá FastAPI samo)
#
# Z URL přijde vždy string; převod "2" → 2 udělá Pydantic. Tvoje práce jsou meze a whitelist.
#
# Sval: `Field(default=1, ge=1)`, `Literal[...]`, `model_config = ConfigDict(extra="forbid")`
#       a hlavně `def list_items(query: Annotated[ListQuery, Query()]) -> ListQuery`
#       (bez `Query()` by FastAPI model hledalo v těle requestu).
#
#   uv run pytest lessons/F6-testing-data/drills/02-query-model
