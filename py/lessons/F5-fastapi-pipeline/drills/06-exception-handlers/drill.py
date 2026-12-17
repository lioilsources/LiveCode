# DRILL 06 — doménové chyby → HTTP na jednom místě
#            (≈ Nest exception filter; Go: errors.As + switch v HTTP vrstvě)
#
# Napiš:
#
#  1. doménové chyby — obyčejné výjimky, o HTTP nic nevědí:
#       class DomainError(Exception)
#       class NotFoundError(DomainError)   NotFoundError("user", 7) → zpráva "user 7 not found"
#       class ConflictError(DomainError)   ConflictError("name taken")
#       class RuleError(DomainError)       RuleError("name is reserved")
#  2. JEDEN handler na DomainError (chytí i potomky), jednotný tvar odpovědi:
#       NotFoundError → 404 {"error": {"code": "NOT_FOUND",      "message": "..."}}
#       ConflictError → 409 {"error": {"code": "CONFLICT",       "message": "..."}}
#       RuleError     → 422 {"error": {"code": "RULE_VIOLATION", "message": "..."}}
#  3. handler na RequestValidationError → 422 ve STEJNÉM tvaru:
#       {"error": {"code": "VALIDATION", "message": "<kde>: <co>"}}
#     exc.errors() je list dictů s klíči "loc" (tuple, např. ("body", "name")) a "msg".
#  4. `app = FastAPI()`:
#     - GET  /users/{user_id}  → id 1: {"id": 1, "name": "alice"}, jinak NotFoundError("user", user_id)
#     - POST /users, tělo {"name": str} → 201 {"id": 2, "name": <name>}
#         name == "alice" → ConflictError("name taken")
#         name == "admin" → RuleError("name is reserved")
#
#  HTTPException nech být: 404 z routeru na neznámou cestu má dál {"detail": "Not Found"}.
#
# Sval: @app.exception_handler(DomainError)
#       async def on_domain_error(request: Request, exc: DomainError) -> JSONResponse:
#           return JSONResponse({"error": {...}}, status_code=...)
#       RequestValidationError je z fastapi.exceptions
#
#   uv run pytest lessons/F5-fastapi-pipeline/drills/06-exception-handlers
