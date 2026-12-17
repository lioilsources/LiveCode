# F5 — FastAPI request pipeline: middleware, dependencies, exception handlery

> V Go máš jeden nástroj: `func(http.Handler) http.Handler`. Nest jich má pět
> s pevným pořadím (M → G → I → P → H → I → F). **FastAPI má dva: middleware
> a dependencies.** Guard, pipe i param decorator jsou tu dependency, interceptor
> se rozpadne na middleware a `response_model`, filter je exception handler.
> Otázka z pohovoru zůstává stejná: *„kam bys dal auth? a logování? a mapování chyb?"*

## Jak spouštět examples

```bash
cd py
uv run python lessons/F5-fastapi-pipeline/examples/01-pipeline-order.py
```

Appka se staví v souboru a žene se přes `TestClient`, bez serveru. Path operations,
Pydantic modely a základ `Depends` jsou v F4; `TestClient` a `dependency_overrides` v F6.

---

## 1. Mapa pipeline — pořadí, které musíš umět nakreslit ⚠️

```
            request  (uvicorn → ASGI)
               │
   ┌───────────▼───────────┐
   │ ServerErrorMiddleware │  vestavěný, úplně vně: nezachycená výjimka → 500
   └───────────┬───────────┘
   ┌───────────▼───────────┐
   │ 1. TVOJE MIDDLEWARE   │  cibule; POSLEDNÍ registrovaný je vnější. Routu ještě nezná.
   └───────────┬───────────┘
   ┌───────────▼───────────┐
   │ ExceptionMiddleware   │  vestavěný: tady se volají exception handlery
   └───────────┬───────────┘
   ┌───────────▼───────────┐
   │ 2. ROUTING            │  cesta neexistuje → 404, jiná metoda → 405
   └───────────┬───────────┘
   ┌───────────▼───────────┐
   │ 3. DEPENDENCIES       │  app → router → route → parametry; poddependency první
   └───────────┬───────────┘        raise HTTPException → 401 / 403
   ┌───────────▼───────────┐
   │ 4. VALIDACE REQUESTU  │  parametry routy a nakonec tělo → 422 (všechny chyby naráz)
   └───────────┬───────────┘
   ┌───────────▼───────────┐
   │ 5. PATH OPERATION     │  tvůj handler
   └───────────┬───────────┘
   ┌───────────▼───────────┐
   │ 6. response_model     │  validace + filtr výstupu (nesedí → 500)
   └───────────┬───────────┘
               │  zpět přes middleware v obráceném pořadí → odpověď odchází
               ▼
   7. BACKGROUND TASKS → 8. úklid yield dependencies        (až PO odeslání)

   ✖ výjimka ve 3–6 → úklid yield dependencies → exception handler → odpověď
     jde ven přes tvoje middleware jako každá jiná
```

Celé pořadí i s výpisem je v `examples/01-pipeline-order.py`. Tři věci, které
z obrázku plynou a na které se ptají:

- **Dependencies běží před validací routy.** Nepřihlášený s rozbitým tělem
  dostane 401, ne 422. Pořadí chyb je vždy 401 → 403 → 422.
- **404 a 405 vznikají v routingu**, takže při nich neběží žádná dependency,
  ani ta z `FastAPI(dependencies=[...])`. Middleware ano.
- **Úspěch a výjimka uklízejí jinak.** Po úspěchu se `yield` dependency zavře až
  po odeslání odpovědi a po background tascích. Při výjimce se zavře hned,
  ještě před exception handlerem, protože výjimka stoupá zevnitř ven.

### Kde vzniká která chyba

| Kód | Kde vzniká | Kdo ji vyrobí | Tělo, když nic nepřepíšeš |
|---|---|---|---|
| **404** | routing | router (`HTTPException` ze Starlette) | `{"detail": "Not Found"}` |
| **405** | routing | router, přidá hlavičku `Allow` | `{"detail": "Method Not Allowed"}` |
| **401** | dependency (autentizace) | ty, nebo security schéma s `auto_error=True` | `{"detail": "Not authenticated"}` + `WWW-Authenticate` |
| **403** | dependency (autorizace) nebo doména | ty | `{"detail": "..."}` |
| **422** | validace requestu, i nevalidní JSON | FastAPI (`RequestValidationError`) | `{"detail": [{"type", "loc", "msg", "input"}]}` |
| **500** | kdekoli: nezachycená výjimka, i výstup, který neprojde `response_model` | `ServerErrorMiddleware` | `Internal Server Error` jako `text/plain` |

### Nest ↔ FastAPI ↔ Go

| Fáze | Nest | FastAPI | Go |
|---|---|---|---|
| průřezové věci před routingem | middleware | middleware | `func(http.Handler) http.Handler` |
| smí / nesmí | guard | dependency, která hodí `HTTPException` | auth middleware kolem subrouteru |
| čas a log kolem handleru | interceptor | middleware | middleware s `ResponseRecorder` |
| parsování a validace vstupu | pipe + DTO | type hinty + Pydantic; dependency pro sdílené parametry | `json.Decode` + `validate()` |
| `@CurrentUser()` | param decorator | `Annotated[User, Depends(get_current_user)]` | `UserFrom(ctx)` |
| tvar odpovědi | interceptor s `map()` | `response_model` | DTO struct + `json.Marshal` |
| chyby → HTTP | exception filter | `@app.exception_handler` | `errors.As` + `writeError(w, err)` |
| start a stop | `onModuleInit` / `onApplicationShutdown` | `lifespan` | `main()` + `srv.Shutdown(ctx)` |

> Věta na pohovor: **„FastAPI má dvě vrstvy. Middleware běží před routingem
> a neví, která routa poběží; dependency běží po něm a dostane naparsované
> parametry. Proto auth dělám jako dependency, ne jako middleware."**

## 2. Middleware

Nejkratší tvar je dekorátor: co je před `call_next`, běží před handlerem, co za ním, po něm.

```python
@app.middleware("http")
async def access_log(request: Request, call_next: RequestResponseEndpoint) -> Response:
    start = time.perf_counter()
    response = await call_next(request)            # ⚠️ zapomeneš `return response` → 500
    elapsed_ms = (time.perf_counter() - start) * 1000
    response.headers["X-Process-Time"] = f"{elapsed_ms:.1f}ms"
    route = getattr(request.scope.get("route"), "path", request.url.path)   # šablona "/items/{item_id}"
    log.info("%s %s → %d (%.1f ms)", request.method, route, response.status_code, elapsed_ms)
    return response
```

`RequestResponseEndpoint` je ze `starlette.middleware.base`. Dekorátor je cukr nad
třídou `BaseHTTPMiddleware` (metoda `dispatch(self, request, call_next)`,
`app.add_middleware(Trida, arg=...)`); třídu ber, když middleware potřebuje konfiguraci.

### Čistý ASGI middleware

Třída s `__call__(scope, receive, send)`. Žádný `Request`, žádný `Response`, jen zprávy:

```python
request_id_var: ContextVar[str] = ContextVar("request_id", default="-")

class RequestIdMiddleware:
    def __init__(self, app: ASGIApp) -> None:
        self.app = app

    async def __call__(self, scope: Scope, receive: Receive, send: Send) -> None:
        if scope["type"] != "http":                       # lifespan a websocket jen propusť
            await self.app(scope, receive, send)
            return
        rid = Headers(scope=scope).get("x-request-id") or uuid.uuid4().hex
        token = request_id_var.set(rid)                   # pro logy, viz §8

        async def send_with_header(message: Message) -> None:
            if message["type"] == "http.response.start":  # první zpráva odpovědi: status + hlavičky
                MutableHeaders(scope=message)["X-Request-ID"] = rid
            await send(message)

        try:
            await self.app(scope, receive, send_with_header)
        finally:
            request_id_var.reset(token)
```

Proč ho lidi berou místo `BaseHTTPMiddleware`: ten pouští zbytek appky v **jiném
tasku** a každý kus odpovědi si přeposílá přes frontu v paměti. U streamování
je to mezivrstva navíc a `ContextVar` nastavená v handleru se po `call_next` zpátky
nepropíše (§8). Na request-id, hlavičku a log dekorátor stačí.

**Pořadí.** `add_middleware` i dekorátor vkládají na *začátek* seznamu, takže
**poslední registrovaný je vnější**:

```python
app.middleware("http")(access_log)        # první → vnitřní (totéž co dekorátor nahoře)
app.add_middleware(RequestIdMiddleware)   # poslední → vnější: jeho hlavičku nese každá odpověď
# Go: h := requestID(accessLog(mux)) — vnější je taky ten, kdo balí poslední
```

### Co middleware nevidí

- **Routu a její parametry — před `call_next`.** `request.scope.get("route")` je
  `None`, `request.path_params` je `{}`. Po `call_next` už tam routa je, ale
  parametry jako stringy (`{'item_id': '7'}`), ne jako naparsovaný `int`.
- **Validované tělo.** Pydantic model dostane až handler. Middleware si může
  přečíst syrové bajty (`await request.body()`), ale parsuje je pak podruhé.
- **Návratovou hodnotu handleru.** Dostane hotovou `Response`, tedy bajty.
- 🧨 **`raise HTTPException` v middleware skončí jako 500.** Exception handlery
  leží až pod ním. Middleware musí odpověď *vrátit*: `return JSONResponse(..., status_code=401)`.
- 🧨 **Holou 500 tvůj middleware nezabalí.** Výjimka proletí přes `call_next`
  a odpověď vyrobí `ServerErrorMiddleware` vně — bez tvé hlavičky `X-Request-ID`.

> Věta na pohovor: **„Poslední registrovaný middleware je vnější. Request-id
> proto přidávám jako poslední, aby jeho hlavičku nesla i odpověď, kterou
> vyrobí jiný middleware nebo exception handler."**

## 3. Auth jako dependency

Nest má guard a metadata (`@Public()`, `@Roles()`). FastAPI má řetěz funkcí:
**schéma** řekne, odkud se bere credential, `get_current_user` z něj udělá
uživatele nebo hodí 401, `require_role` na něm staví a hodí 403.

```python
api_key_header = APIKeyHeader(name="X-API-Key", auto_error=False)   # Bearer: HTTPBearer(auto_error=False)

def get_current_user(key: Annotated[str | None, Depends(api_key_header)]) -> User:
    user = API_KEYS.get(key) if key else None
    if user is None:                                                # 401 má říct, jak se přihlásit
        raise HTTPException(401, "invalid or missing API key", headers={"WWW-Authenticate": "APIKey"})
    return user

CurrentUser = Annotated[User, Depends(get_current_user)]            # ≈ @CurrentUser()

def require_role(role: str) -> Callable[[User], User]:              # továrna ≈ @Roles('admin') + RolesGuard
    def checker(user: CurrentUser) -> User:
        if role not in user.roles:
            raise HTTPException(status_code=403, detail=f"requires role: {role}")
        return user
    return checker

public = APIRouter()                                                # nic na něm nevisí → veřejné
private = APIRouter(dependencies=[Depends(get_current_user)])       # celý router chce přihlášení

@private.get("/me")
def me(user: CurrentUser) -> User:
    return user

@private.delete("/users/{user_id}", status_code=204, dependencies=[Depends(require_role("admin"))])
def delete_user(user_id: int) -> None: ...
```

### 401 vs 403 — na tohle se ptají

| Kód | Znamená | Kde vznikne |
|---|---|---|
| **401 Unauthorized** | „nevím, kdo jsi" (credential chybí nebo neplatí) | `get_current_user`, s hlavičkou `WWW-Authenticate` |
| **403 Forbidden** | „vím, kdo jsi, ale tohle nesmíš" | `require_role`, nebo doména (`AccessDeniedError`) |

- **`auto_error`.** Default `True`: schéma při chybějící hlavičce samo hodí
  401 `{"detail": "Not authenticated"}` (starší verze FastAPI tu vracely 403).
  S `False` vrátí `None` a zprávu máš v ruce — jednu pro „chybí" i „neplatí".
- 🧨 **`x_api_key: Annotated[str, Header()]` bez defaultu** dá při chybějící
  hlavičce **422**, ne 401. Povinný parametr je validace, ne autentizace.
- **`Security(dep, scopes=[...])`** je `Depends` s OAuth2 scopes navíc pro
  OpenAPI. Bez scopes stačí `Depends`. Schéma se do OpenAPI propíše v obou případech.
- **Jedna dependency, jeden běh.** `get_current_user` je na routeru i v parametru
  handleru, v rámci requestu se ale zavolá jednou (cache). Návratová hodnota
  z `dependencies=[...]` se zahazuje; kdo ji chce, napíše si parametr.
- **Veřejná routa.** `@Public()` neexistuje. Veřejné je to, co nevisí pod
  chráněným routerem. 🧨 `FastAPI(dependencies=[...])` zamkne i `/health`
  (`/docs` a `/openapi.json` zůstanou otevřené).
- Klíče porovnávej přes `secrets.compare_digest(a, b)`, ne `==` (timing útok).

> Věta na pohovor: **„401 je nevím, kdo jsi, 403 je vím, ale nesmíš. Role
> kontroluje dependency postavená na `get_current_user`, takže nepřihlášený
> dostane vždycky 401."**

## 4. Exception handlery — doména o HTTP neví

Service hází vlastní výjimky. Na status kód je překládá **jedno místo**:

```python
class DomainError(Exception):            # errors.py — žádný import z fastapi
    code = "DOMAIN_ERROR"

class NotFoundError(DomainError):
    code = "NOT_FOUND"

class ConflictError(DomainError):
    code = "CONFLICT"

STATUS_BY_ERROR: dict[type[DomainError], int] = {NotFoundError: 404, ConflictError: 409}

def error_response(status_code: int, code: str, message: str) -> JSONResponse:
    return JSONResponse({"error": {"code": code, "message": message}}, status_code=status_code)

@app.exception_handler(DomainError)                       # chytí i potomky (hledá se po MRO)
async def on_domain_error(request: Request, exc: DomainError) -> JSONResponse:
    return error_response(STATUS_BY_ERROR.get(type(exc), 400), exc.code, str(exc))

@app.exception_handler(RequestValidationError)            # přepíše defaultní 422 {"detail": [...]}
async def on_validation_error(request: Request, exc: RequestValidationError) -> JSONResponse:
    first = exc.errors()[0]                               # dict: type, loc, msg, input
    where = ".".join(str(part) for part in first["loc"])  # ("body", "name") → "body.name"
    return error_response(422, "VALIDATION", f"{where}: {first['msg']}")
```

- **422, nebo 400?** Handler může vrátit cokoli; některé týmy chtějí 400. Hlavně stejně v celém API.
- 🧨 **`HTTPException` jsou dvě.** Ta z `fastapi` dědí z té ve
  `starlette.exceptions`. Router hází 404 a 405 tou ze Starlette, takže handler
  registrovaný na `fastapi.HTTPException` je nechytí. Chceš jeden tvar i pro
  ně? Registruj na `starlette.exceptions.HTTPException` a zachovej `exc.headers`.
- **Odpověď z handleru jde ven přes tvoje middleware** — dostane request-id i CORS.
- 🧨 **`yield` dependency s `except` musí výjimku poslat dál (`raise`).** Když ji
  spolkne, i obyčejná `HTTPException(404)` skončí jako 500.

### Nezachycená výjimka

`RuntimeError` ze service, na kterou žádný handler není:

- klient dostane `500 Internal Server Error` jako `text/plain`. Text výjimky
  ven nejde; traceback je v logu serveru.
- `@app.exception_handler(Exception)` umí odpověď přepsat na JSON, běží ale
  v `ServerErrorMiddleware`, tedy **vně** tvých middleware (žádné request-id,
  žádné CORS), a výjimka se serveru hlásí dál.
- `TestClient` ji standardně **vyhodí do testu**. Chceš vidět odpověď jako
  klient? `TestClient(app, raise_server_exceptions=False)`.

> Věta na pohovor: **„Service hází doménové chyby, které o HTTP nevědí; jeden
> exception handler je mapuje na status kódy. V Go dělám totéž: sentinel errors
> a `errors.Is` na jednom místě v HTTP vrstvě."**

## 5. Tvar odpovědi: `response_model` a `Envelope[T]`

`response_model` je **výstupní filtr**. Handler vrátí, co má (dict, dataclass,
řádek z DB i s hashem hesla), a ven projde jen to, co je v modelu:

```python
class Envelope[T](BaseModel):            # starší kód: class Envelope(BaseModel, Generic[T]) + TypeVar
    data: T

class UserOut(BaseModel):                # bez password_hash
    id: int
    name: str

@router.get("/users", response_model=Envelope[list[UserOut]])
def list_users(repo: RepoDep) -> dict[str, object]:
    return {"data": repo.all()}          # UserRecord i s hashem; ořízne ho response_model
```

- Model se propíše do OpenAPI: **filtr a kontrakt jsou jedna věc.** Bez
  `response_model=` ho FastAPI vezme z návratové anotace (`-> Envelope[UserOut]`).
- Výstup, který modelem neprojde, je **500**, ne 422: chyba je tvoje, ne klientova.
- 🧨 Vrátíš-li přímo `JSONResponse(...)`, `response_model` se **neuplatní**.
- Chyby obálku nemají. Jdou přes exception handler a mají vlastní tvar.

**Kdy je middleware (nebo vlastní `APIRoute`) špatný nástroj.** Nest interceptor
vidí *objekt* před serializací, proto v něm `map(data => ({ data }))` funguje.
FastAPI middleware vidí až *bajty*: musel by načíst celé tělo, `json.loads`,
zabalit, znovu serializovat a opravit `Content-Length`. Rozbije streaming, obalí
i chyby a OpenAPI o obálce neví. Vlastní třída routy (`get_route_handler`) je na
tom stejně, taky dostane hotovou `Response`. Middleware je na hlavičky a bajty
(gzip, request-id, čas); tvar dat patří do `response_model`.

> Věta na pohovor: **„`response_model` je výstupní filtr i kontrakt: co v modelu
> není, z API neodejde, a OpenAPI o tom ví."**

## 6. Lifespan a `BackgroundTasks`

Resource s životností procesu (pool, HTTP klient, fronta) otevři při startu
a zavři při shutdownu. Jeden async context manager: před `yield` startup, za ním shutdown.

```python
@asynccontextmanager
async def lifespan(app: FastAPI) -> AsyncIterator[None]:
    settings = get_settings()                    # špatná konfigurace shodí START
    app.state.pool = await create_pool(settings.database_url)
    try:
        yield                                    # appka běží a bere requesty
    finally:
        await app.state.pool.close()             # po posledním requestu

app = FastAPI(lifespan=lifespan)

def get_pool(request: Request) -> Pool:
    pool: Pool = request.app.state.pool          # app.state je netypovaný pytel → anotace
    return pool
```

To je `main()` z Go: otevři, `defer close()`, `ListenAndServe`. Ve starším kódu
uvidíš `@app.on_event("startup")`; je deprecated.

- 🧨 **`TestClient(app)` bez `with` lifespan nespustí** → `'State' object has no
  attribute 'pool'`. Piš `with TestClient(app) as client:`.
- Novější zápisy téhož: `yield {"pool": pool}` z lifespan (objeví se jako
  `request.state.pool`) a v nejnovějších verzích `Depends(get_pool, scope="lifespan")`.
- **Graceful shutdown** dělá uvicorn: po SIGTERM přestane přijímat spojení, nechá doběhnout
  rozdělané requesty i s background tasky a pak spustí shutdown část lifespan. Strop dává
  `--timeout-graceful-shutdown`; v Kubernetes nad tím stojí `terminationGracePeriodSeconds`.

```python
@router.post("/orders", status_code=201)
def create_order(order: OrderIn, background: BackgroundTasks, service: ServiceDep) -> OrderOut:
    saved = service.create(order)
    background.add_task(send_confirmation, saved.id)     # poběží, až odpověď odejde
    return saved
```

| `BackgroundTasks` | co to znamená |
|---|---|
| běží **po odeslání odpovědi** | klient nečeká; chyba v tasku už status nezmění |
| **v procesu** workeru, jeden po druhém | task, který spadne, zastaví ty za ním |
| **není durable** | restart nebo deploy = task je pryč; žádný retry, žádná fronta |
| `yield` dependency v něm **ještě žije** | uklízí se až po tascích; `Depends(dep, scope="function")` ji zavře už před odesláním odpovědi (starší verze FastAPI to měly jinak) |

Hodí se na věci, o které smíš přijít (metrika, log, invalidace cache). Na to,
co se stát *musí* (e-mail, platba, webhook), patří fronta s workerem (Celery,
RQ, arq) nebo outbox tabulka. V Go je `go sendEmail()` za `w.Write` stejná past.

> Věta na pohovor: **„Co žije celý proces, otevírám v lifespan a zavírám za
> `yield`. `BackgroundTasks` beru jen na práci, o kterou smím přijít — jinak fronta."**

## 7. Konfigurace: `pydantic-settings`

```python
class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_prefix="APP_", env_file=".env")

    api_key: SecretStr                                   # povinné: bez APP_API_KEY start spadne
    database_url: str = "sqlite:///./app.db"
    page_size: int = Field(default=20, ge=1, le=100)     # "50" → 50 a ještě se zvaliduje
    debug: bool = False

@lru_cache                                               # jedna instance na proces
def get_settings() -> Settings:
    return Settings()

SettingsDep = Annotated[Settings, Depends(get_settings)]
```

- **Priorita:** argumenty konstruktoru → prostředí → `.env` → default. Chybějící `.env` nevadí.
- **Fail fast.** `Settings()` bez povinné proměnné hodí `ValidationError` (`api_key: Field required`).
  Zavolej `get_settings()` v lifespan, ať spadne start, ne první request.
- **`SecretStr`** se v `repr` i v logu vypíše jako `**********`; hodnotu dá `.get_secret_value()`.
- 🧨 **`@lru_cache` čte prostředí jednou.** Změna env za běhu se neprojeví,
  dokud nezavoláš `get_settings.cache_clear()`.
- **Test:** `app.dependency_overrides[get_settings] = lambda: Settings(api_key=SecretStr("test"))`.
  ⚠️ Override platí jen pro `Depends`. Kód, který volá `get_settings()` přímo
  (lifespan), ho nevidí — tam si settings předej parametrem: `create_app(settings)`.

Stejná pravidla jako v Go (`envconfig` v `main()`) a v Nestu (`ConfigModule`): čti prostředí
**na jednom místě**, validuj **při startu**, v testu přepiš **provider**, ne `os.environ`.

## 8. Data na jeden request: `request.state` vs `contextvars`

| | `request.state` | `ContextVar` |
|---|---|---|
| kde žije | v ASGI `scope` requestu | v kontextu běžícího tasku |
| kdo na něj dosáhne | kdo drží `Request`: middleware, dependency, handler, exception handler | kdokoli v call stacku, i service a logger bez `Request` |
| typ | `Any` | `ContextVar[str]` |
| Go obdoba | `r.Context().Value(key)` v handleru | `ctx.Value(key)` hluboko v service, jen bez předávání `ctx` |

Request-id v každém log řádku, i z vrstev, které o HTTP nevědí:

```python
class RequestIdFilter(logging.Filter):
    def filter(self, record: logging.LogRecord) -> bool:
        record.request_id = request_id_var.get()     # nastavil ho middleware z §2
        return True

handler.addFilter(RequestIdFilter())
handler.setFormatter(logging.Formatter("%(levelname)s [%(request_id)s] %(name)s: %(message)s"))
# INFO [rid-1] app: deleting user 1
```

Asyncio kopíruje kontext do každého nového tasku, proto hodnota teče **dolů**
bez předávání — i do `def` handleru, který běží ve vlákně. Nahoru už ne:

- 🧨 **`var.set()` v `def` dependency nebo `def` handleru se ztratí.** Běží ve
  vlákně nad *kopií* kontextu. Nastavuj v middleware nebo v `async def` dependency.
- 🧨 **`@app.middleware` po `call_next` nevidí, co nastavil handler** (jiný task).
  Čistý ASGI middleware to u `async def` handleru vidí. `request.state` funguje
  oběma směry vždycky, protože leží ve sdíleném `scope`.
- ⚠️ **Request-id middleware musí být vnější.** Access log ve vnějším middleware
  by po jeho `reset(token)` zalogoval `-`.

> Věta na pohovor: **„`request.state` pro to, co má `Request` v ruce;
> `ContextVar` pro to, co musí vidět i logger a service. Je to `ctx.Value`
> z Go, jen se nepředává parametrem."**

## 9. Do hovoru

- **CORS:** `app.add_middleware(CORSMiddleware, allow_origins=[...], allow_methods=[...], allow_headers=[...])`.
  Preflight `OPTIONS` zodpoví middleware sám. Registruj ho jako poslední (vnější), ať hlavičky dostanou
  i chybové odpovědi; holá 500 je nedostane nikdy a prohlížeč pak hlásí CORS chybu místo pětistovky.
- **GZip:** `GZipMiddleware, minimum_size=1000`. **TrustedHost:**
  `TrustedHostMiddleware, allowed_hosts=[...]` → jinak `400 Invalid host header`.
- **Limit těla:** `FastAPI(max_body_size=...)` → 413; ve starších verzích ho hlídá reverse proxy.
- **Rate limiting:** hrubý limit per IP patří na okraj (gateway, nginx). Limit
  per uživatel nebo per API klíč je dependency za `get_current_user`, protože
  zná uživatele i routu (hotové řešení: `slowapi`). Počítadla do Redisu, ne do paměti.
- **Verzování:** `app.include_router(v1.router, prefix="/v1")` a vedle
  `prefix="/v2"`. Service je společná, liší se routery a schémata.
- **Workery:** `uvicorn main:app --workers 4`, nebo gunicorn jako správce procesů
  s uvicorn workery (balíček `uvicorn-worker`; dřív `uvicorn.workers.UvicornWorker`).
  Každý worker je **samostatný proces**: vlastní paměť, lifespan, `lru_cache`
  i `app.state`. Cache v dictu a počítadla rate limitu tedy existují N-krát
  a navzájem se nevidí. V Go sdílí goroutiny jednu paměť a stačí `sync.Map`;
  tady sdílený stav patří do Redisu nebo do DB.

## 10. Shrnutí — pravidla do kapsy

1. Pořadí: **middleware → routing → dependencies → validace → handler →
   `response_model` → middleware zpět**; pak background tasky a úklid `yield`.
2. Chyby: **404/405 routing, 401/403 dependency, 422 validace, 500 nezachycená
   výjimka.** Dependencies jdou před validací: 401 → 403 → 422.
3. **Poslední registrovaný middleware je vnější.** Request-id a CORS registruj poslední.
4. Middleware **nezná routu** a nesmí `raise HTTPException`. Vrací `Response`.
5. **Auth je dependency.** 401 s `WWW-Authenticate`, 403 až pro přihlášeného. Veřejné je, co nevisí pod chráněným routerem.
6. **Doména nezná HTTP.** `@app.exception_handler(DomainError)` je jediné místo
   mapování; `RequestValidationError` přepiš na stejný tvar.
7. **`response_model` je filtr i kontrakt.** Obálka je `Envelope[T]`, ne middleware.
8. **Lifespan** pro to, co žije celý proces. `BackgroundTasks` nejsou fronta.
9. **Settings čti jednou, validuj při startu**, podávej přes `Depends`.
10. `request.state` pro HTTP vrstvu, **`ContextVar` pro logy**. Stav v paměti je per worker.

---

## Kontrolní otázky

1. Nakresli cestu `POST /orders` od uvicornu po odpověď: middleware, routing,
   dependencies, validace, handler, `response_model`. Kde vznikne 401, 404, 422
   a 500? A kdy přesně proběhne background task a úklid `yield` dependency —
   po úspěchu a po výjimce?
2. Proč je auth dependency, a ne middleware? Co se stane, když v middleware
   napíšeš `raise HTTPException(401)`? A proč nepřihlášený na admin routě
   dostane 401, a ne 403?
3. Service hodí jednou `NotFoundError` a jindy `RuntimeError`. Co uvidí klient,
   kudy odpověď poteče a která z nich ponese `X-Request-ID` z tvého middleware?
   Co na tom změní `@app.exception_handler(Exception)`?
