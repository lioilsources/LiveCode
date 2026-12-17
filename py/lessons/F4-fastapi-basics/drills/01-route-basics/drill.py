# DRILL 01 — path operations z prázdné stránky (≈ mux.HandleFunc + PathValue + Atoi)
#
# Napiš `app = FastAPI()` a tři routy:
#
#   GET /health           → 200 {"status": "ok"}
#   GET /items/count      → 200 {"count": 0}
#   GET /items/{item_id}  → 200 {"id": 21, "double": 42, "q": null}
#        - item_id je int: "abc" → 422 (zařídí FastAPI, ty nepíšeš nic)
#        - q je volitelný query parametr: ?q=dune → "q": "dune"
#
# ⚠️ Routy se zkouší shora: /items/count patří NAD /items/{item_id}.
#
# Sval: `@app.get("/items/{item_id}")`,
#       `async def get_item(item_id: int, q: str | None = None) -> dict[str, object]`,
#       vrácený dict → JSON.
#
#   uv run pytest lessons/F4-fastapi-basics/drills/01-route-basics
