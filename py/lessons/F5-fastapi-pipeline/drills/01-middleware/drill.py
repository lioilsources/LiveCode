# DRILL 01 — dva middleware a jejich pořadí (≈ Go: handler zabalený do dvou func(http.Handler) http.Handler)
#
# Napiš `app = FastAPI()` a v něm:
#
#  1. middleware `request_id`:
#     - vezme příchozí hlavičku X-Request-ID, nebo vygeneruje uuid.uuid4().hex
#     - uloží ji do request.state.request_id
#     - zavolá call_next a stejnou hodnotu nastaví do hlavičky odpovědi X-Request-ID
#  2. middleware `catch_errors`:
#     - nezachycenou výjimku z call_next převede na odpověď
#       500 {"error": "internal", "request_id": <id z request.state>}
#     - middleware vrací hotovou JSONResponse; `raise HTTPException` by tu skončilo
#       jako holá 500, exception handlery leží až POD middlewarem
#  3. routy:
#     - GET /ping    → {"pong": true}
#     - GET /whoami  → {"request_id": <request.state.request_id>}
#     - GET /boom    → raise RuntimeError("boom")
#
#  ⚠️ Pořadí: i ta 500 musí nést hlavičku X-Request-ID, takže `request_id` musí být
#     VNĚJŠÍ. Vnější je ten middleware, který zaregistruješ jako POSLEDNÍ.
#
# Sval: @app.middleware("http")
#       async def mw(request: Request, call_next: RequestResponseEndpoint) -> Response:
#           response = await call_next(request); response.headers["X-..."] = ...; return response
#       (RequestResponseEndpoint je ze starlette.middleware.base)
#
#   uv run pytest lessons/F5-fastapi-pipeline/drills/01-middleware
