# DRILL 05 — stavové kódy a HTTPException
#            (≈ NotFoundException / ConflictException / @HttpCode(204))
#
# Napiš:
#
#   class Note(BaseModel): slug: str, text: str
#
#   def create_app() -> FastAPI
#       — stav (dict slug → Note) vytvoř UVNITŘ továrny a routy definuj taky
#         uvnitř (closure), ať má každá appka vlastní poznámky
#
#   POST   /notes         → 201 + poznámka
#                           409 {"detail": "note <slug> already exists"}
#   GET    /notes/{slug}  → 200 + poznámka
#                           404 {"detail": "note <slug> not found"}
#   DELETE /notes/{slug}  → 204 bez těla
#                           404 stejně jako GET
#
# Sval: `@app.post("/notes", status_code=201)`,
#       `@app.delete("/notes/{slug}", status_code=204)` + návratový typ `None`,
#       `raise HTTPException(status_code=404, detail=f"note {slug} not found")`.
#
#   uv run pytest lessons/F4-fastapi-basics/drills/05-status-errors
