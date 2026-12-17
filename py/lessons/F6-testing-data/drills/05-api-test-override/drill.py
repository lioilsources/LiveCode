# DRILL 05 — testovatelná app: create_app() + repozitář jako dependency
#
# Napiš (všechno v tomhle souboru):
#
#   class Note(BaseModel)       id: int, title: str
#   class NoteIn(BaseModel)     title: 1..100 znaků
#
#   class NotesRepository(Protocol):
#       def add(self, title: str) -> Note: ...
#       def get(self, note_id: int) -> Note | None: ...
#
#   class InMemoryNotesRepository      # id od 1, stav na instanci
#
#   def get_repo(request: Request) -> NotesRepository
#       - vrátí repozitář TÉTO app: `request.app.state.repo`
#
#   def create_app() -> FastAPI        # každé volání = nová app s vlastním repozitářem
#       POST /notes              tělo NoteIn → 201 a Note
#       GET  /notes/{note_id}    → 200 a Note, neznámé id → 404
#       obě routy berou repozitář přes `Depends(get_repo)` a volají jen `add(title)` / `get(note_id)`
#
# Test si vyrobí app, přes `app.dependency_overrides[get_repo]` podstrčí vlastní fake a ověří,
# že routy sahají jen na něj (≈ Nest `overrideProvider`). Další test hlídá, že dvě app
# nesdílejí data: žádný modulový `repo = InMemoryNotesRepository()`.
#
# Sval: `app.state.repo = ...` v create_app, `repo: Annotated[NotesRepository, Depends(get_repo)]`,
#       `status_code=201`, `raise HTTPException(status_code=404, detail=...)`.
#
#   uv run pytest lessons/F6-testing-data/drills/05-api-test-override
