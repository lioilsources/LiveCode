# DRILL 05 — response_model jako výstupní filtr + generická obálka
#            (≈ Nest interceptor s map(); Go: vlastní DTO struct + json.Marshal)
#
# „Databáze" natvrdo — záznam nese i hash hesla:
#
#   class UserRecord(BaseModel):
#       id: int
#       name: str
#       email: str
#       password_hash: str
#
#   USERS = {
#       1: UserRecord(id=1, name="alice", email="alice@example.com", password_hash="hash-a"),
#       2: UserRecord(id=2, name="bob", email="bob@example.com", password_hash="hash-b"),
#   }
#
# Napiš:
#
#  1. class Envelope[T](BaseModel): data: T          (generický model, PEP 695)
#  2. class UserOut(BaseModel): id, name, email      (BEZ password_hash)
#  3. `app = FastAPI()`:
#     - GET /users            → {"data": [UserOut, ...]}
#     - GET /users/{user_id}  → {"data": UserOut}; neznámé id → HTTPException 404
#
#  Handler vrací UserRecord i s hashem. Ven ho ořízne response_model — žádné ruční
#  mazání klíčů, žádné skládání dictu pole po poli. Chyba (404) obálku nemá.
#
# Sval: @app.get("/users", response_model=Envelope[list[UserOut]])
#       def list_users() -> dict[str, object]: return {"data": [...]}
#
#   uv run pytest lessons/F5-fastapi-pipeline/drills/05-response-envelope
