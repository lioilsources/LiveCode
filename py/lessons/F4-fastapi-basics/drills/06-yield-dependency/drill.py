# DRILL 06 — `yield` dependency: setup / teardown kolem handleru
#            (≈ `defer` v Go handleru; tvar DB session)
#
# Zdroj, který hlídáš (test dodá fake):
#
#   class Connection(Protocol):
#       def execute(self, sql: str) -> None: ...
#       def commit(self) -> None: ...
#       def rollback(self) -> None: ...
#       def close(self) -> None: ...
#
# Napiš:
#
#   def create_app(connect: Callable[[], Connection]) -> FastAPI
#
#   - dependency `get_conn` jako generátor: pro KAŽDÝ request otevře spojení přes
#     `connect()`, předá ho handleru a potom
#         úspěch  → commit
#         výjimka → rollback a výjimku pošle dál
#         vždy    → close
#   - POST /items/{name} → 201 {"added": name}
#         handler zavolá `conn.execute(f"insert {name}")`
#         name == "dup" → HTTPException 409 (ještě před execute)
#
# Sval: `def get_conn() -> Iterator[Connection]:`,
#       `try: yield conn; conn.commit()` / `except Exception: conn.rollback(); raise`
#       / `finally: conn.close()`,
#       `conn: Annotated[Connection, Depends(get_conn)]`.
#
#   uv run pytest lessons/F4-fastapi-basics/drills/06-yield-dependency
