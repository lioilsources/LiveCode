# Drills — request pipeline do prstů

> Nejsou na pochopení, ale na **psaní**. Každý `drill.py` je prázdný (jen zadání
> v komentáři), píše se z prázdné stránky a má test. Cíl: napsat middleware,
> auth dependency, obálku a exception handler **bez přemýšlení nad syntaxí** —
> na pohovoru chceš přemýšlet o tom, *kam* co patří, ne jak se to píše.

## Jak drilovat

1. Otevři `drill.py` — je prázdný. Napiš řešení **bez koukání** do LESSON.md.
2. `uv run pytest lessons/F5-fastapi-pipeline/drills/0N-…` — dokud v souboru nic
   není, hlásí pytest `ImportError: cannot import name 'app' from 'drill'`. To je záměr.
3. Zelená → další drill.
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 5 minut, třetí kolo naslepo.

```bash
uv run pytest lessons/F5-fastapi-pipeline/drills/03-roles-current-user   # jeden
uv run pytest lessons/F5-fastapi-pipeline/drills                         # všechny
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | `middleware` | `@app.middleware("http")`, `await call_next(request)`, `request.state`, pořadí registrace | `func(next http.Handler) http.Handler`, pořadí zabalení |
| 02 | `auth-dependency` | `APIKeyHeader(auto_error=False)`, `HTTPException(401, headers=…)`, `APIRouter(dependencies=[…])` | auth middleware jen kolem subrouteru: `mux.Handle("/reports/", auth(reports))` |
| 03 | `roles-current-user` | `HTTPBearer`, `CurrentUser = Annotated[User, Depends(…)]`, továrna `require_role(role)` | `user := UserFrom(ctx)`; closure `requireRole("admin")(next)` |
| 04 | `pagination-dependency` | `Annotated[int, Query(ge=1, le=100)] = 20`, alias `PageDep` pro víc rout | `parsePage(r) (Page, error)` volané z každého handleru |
| 05 | `response-envelope` | `class Envelope[T](BaseModel)`, `response_model=Envelope[list[UserOut]]` | generický `Envelope[T any]` + výstupní DTO struct |
| 06 | `exception-handlers` | `@app.exception_handler(DomainError)`, přepsaný `RequestValidationError` | `errors.As` + `switch` v jednom `writeError(w, err)` |

## 6 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```python
# 1) middleware — POSLEDNÍ registrovaný je vnější
@app.middleware("http")
async def request_id(request: Request, call_next: RequestResponseEndpoint) -> Response:
    rid = request.headers.get("x-request-id") or uuid.uuid4().hex
    request.state.request_id = rid
    response = await call_next(request)
    response.headers["X-Request-ID"] = rid
    return response

# 2) auth dependency na celém routeru; veřejné je to, co visí jinde
api_key_header = APIKeyHeader(name="X-API-Key", auto_error=False)

def require_api_key(key: Annotated[str | None, Depends(api_key_header)]) -> None:
    if key != API_KEY:
        raise HTTPException(401, "invalid or missing API key", headers={"WWW-Authenticate": "APIKey"})

router = APIRouter(prefix="/reports", dependencies=[Depends(require_api_key)])

# 3) current user + továrna na role
CurrentUser = Annotated[User, Depends(get_current_user)]

def require_role(role: str) -> Callable[[User], User]:
    def checker(user: CurrentUser) -> User:
        if role not in user.roles:
            raise HTTPException(403, f"requires role: {role}")
        return user
    return checker

# 4) validovaná dependency sdílená routami
def pagination(
    limit: Annotated[int, Query(ge=1, le=100)] = 20,
    offset: Annotated[int, Query(ge=0)] = 0,
) -> Page:
    return Page(limit=limit, offset=offset)

PageDep = Annotated[Page, Depends(pagination)]

# 5) obálka + výstupní filtr
class Envelope[T](BaseModel):
    data: T

@app.get("/users", response_model=Envelope[list[UserOut]])
def list_users() -> dict[str, object]:
    return {"data": list(USERS.values())}   # UserRecord i s hashem; ořízne ho response_model

# 6) doménová chyba → HTTP na jednom místě
@app.exception_handler(DomainError)
async def on_domain_error(request: Request, exc: DomainError) -> JSONResponse:
    status_code = STATUS_BY_ERROR.get(type(exc), 400)
    return JSONResponse({"error": {"code": exc.code, "message": str(exc)}}, status_code=status_code)
```
