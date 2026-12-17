# DRILL 04 — vstupní a výstupní model (≈ DTO třída + class-validator + whitelist)
#
# Napiš:
#
#   class UserCreate(BaseModel)       — co klient posílá
#       email     str, tvar x@y.z     pattern r"^[^@\s]+@[^@\s]+\.[^@\s]+$"
#       name      str, 2–50 znaků
#       password  str, aspoň 8 znaků
#       age       int ≥ 0, volitelný (default None)
#     + neznámé pole je chyba, stringy se před validací ořežou o mezery
#
#   class UserOut(BaseModel)          — co klient dostane: id, email, name, age
#                                       ŽÁDNÉ heslo
#   app = FastAPI()
#
#   POST /users → 201 + UserOut; id je zatím natvrdo 1 (úložiště přijde v drillu 05)
#
# Sval: `model_config = ConfigDict(extra="forbid", str_strip_whitespace=True)`,
#       `name: str = Field(min_length=2, max_length=50)`,
#       `age: int | None = Field(default=None, ge=0)`,
#       `@app.post("/users", status_code=201, response_model=UserOut)`.
#
#   uv run pytest lessons/F4-fastapi-basics/drills/04-pydantic-model
