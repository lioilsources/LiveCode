# DRILL 02 — API klíč jako dependency na routeru + veřejná routa (≈ Nest APP_GUARD + @Public())
#
# Napiš:
#
#  1. API_KEY = "secret"
#  2. dependency `require_api_key`:
#     - čte hlavičku X-API-Key přes APIKeyHeader(name="X-API-Key", auto_error=False)
#     - chybí nebo nesedí → HTTPException 401 s detailem "invalid or missing API key"
#       a hlavičkou WWW-Authenticate: APIKey
#  3. router `reports` s prefixem /reports, chráněný CELÝ jednou dependency:
#     - GET /reports              → {"reports": []}
#     - GET /reports/{report_id}  → {"id": report_id}      (report_id: int)
#  4. `app = FastAPI()`, zapoj router a přidej VEŘEJNOU routu mimo něj:
#     - GET /health → {"ok": true}
#
#  FastAPI nemá @Public(): veřejné je to, co nevisí pod chráněným routerem.
#
# Sval: scheme = APIKeyHeader(name=..., auto_error=False)
#       def dep(key: Annotated[str | None, Depends(scheme)]) -> None:
#           raise HTTPException(status_code=401, detail=..., headers={...})
#       APIRouter(prefix=..., dependencies=[Depends(dep)]); app.include_router(router)
#
#   uv run pytest lessons/F5-fastapi-pipeline/drills/02-auth-dependency
