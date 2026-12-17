# Python + FastAPI cheatsheet — tvary naslepo

> Večer před pohovorem: přečti, zavři, napiš sekce 5–8 z hlavy. Nic nového.
> Všechny úryvky jsou ověřené na Pythonu 3.13 a FastAPI 0.168.

## 1. Typy a data — 10 tvarů

```python
# union a narrowing (hinty interpret ignoruje, hlídá je mypy)
def length(x: str | list[str] | None) -> int:
    if x is None:                      # None testuj přes `is`, ne `==` a ne `if not x`
        return 0
    if isinstance(x, str):
        return len(x)
    return len(x)                      # tady je x zúžené na list[str]

Role = Literal["admin", "member"]      # union literálů
class Status(StrEnum):                 # enum, který je zároveň str (JSON, porovnání)
    TODO = "todo"
    DONE = "done"

# dataclass = Go struct; frozen → neměnný a hashovatelný
@dataclass(frozen=True, slots=True, kw_only=True)
class Order:
    id: str
    total_cents: int
    lines: list[str] = field(default_factory=list)   # nikdy `= []`

    def __post_init__(self) -> None:
        if self.total_cents < 0:
            raise ValueError("total_cents must be >= 0")

paid = replace(order, total_cents=200)               # kopie se změnou

# sealed interface + type switch = union + match + assert_never
type Event = Created | Paid | Refunded

def describe(e: Event) -> str:
    match e:
        case Created(id=i):           return f"created {i}"
        case Paid(amount_cents=a):    return f"paid {a}"
        case Refunded(reason=r):      return f"refunded: {r}"
        case _:                       assert_never(e)    # mypy hlídá úplnost

# Protocol = Go interface (structural, bez dědění)
class Clock(Protocol):
    def now(self) -> float: ...

# generika (3.12+); ve starším kódu T = TypeVar("T")
def first[T](xs: Sequence[T]) -> T | None:
    return xs[0] if xs else None

def group_by[T, K: Hashable](items: Iterable[T], key: Callable[[T], K]) -> dict[K, list[T]]:
    out: defaultdict[K, list[T]] = defaultdict(list)
    for item in items:
        out[key(item)].append(item)
    return dict(out)
```

**`or` vs `is None`:** `0 or 5 == 5`. Pro defaulty čísel a stringů vždy
`x if x is not None else default`.

## 2. Třídy — tvar každé služby

```python
class SessionService:
    def __init__(self, clock: Clock, ttl: float = 60.0) -> None:   # DI přes konstruktor
        self._clock = clock
        self._ttl = ttl
        self._sessions: dict[str, float] = {}       # stav v __init__, NE jako atribut třídy

    def is_valid(self, sid: str) -> bool:
        expires = self._sessions.get(sid)           # .get → None místo KeyError
        return expires is not None and self._clock.now() < expires
```

Atribut definovaný v těle třídy sdílí **všechny instance** (`items: list = []` 🧨).
Hinty za běhu nic nevalidují → vstup zvenku ověřuje Pydantic model, ne anotace.

## 3. Chyby

```python
class NotFoundError(Exception):
    def __init__(self, entity: str, id: str) -> None:
        super().__init__(f"{entity} {id} not found")
        self.entity = entity
        self.id = id

def load_port(raw: dict[str, str]) -> int:
    try:
        return int(raw["port"])
    except (KeyError, ValueError) as e:       # konkrétní typy; nikdy holé `except:`
        raise ConfigError("invalid port") from e   # ≈ fmt.Errorf("…: %w", err); e.__cause__

@contextmanager                                # with = defer
def transaction(conn: Conn) -> Iterator[Conn]:
    try:
        yield conn
    except BaseException:
        conn.rollback()
        raise
    else:
        conn.commit()
```

`except Exception` nechytí `CancelledError` ani `KeyboardInterrupt` (jsou
`BaseException`) — a to je správně.

## 4. Kolekce — pasti

```python
xs.sort()                       # řadí NA MÍSTĚ a vrací None 🧨
sorted(xs)                      # nový list; stabilní
sorted(users, key=lambda u: (-u.score, u.name))    # score desc, name asc
sorted(cnt, key=lambda w: (-cnt[w], w))[:k]         # top-k slov s tie-breakem

Counter(words).most_common(2)   # [('the', 3), ('and', 2)]
d.get(k, 0); d | {"a": 9}       # default bez KeyError; sloučení do nového dictu
deque: appendleft / popleft O(1)     list.pop(0) je O(n)
heapq.heappush(h, v); heapq.heappop(h)              # jen min-halda
OrderedDict: move_to_end(k); popitem(last=False)    # LRU

gen = (x * x for x in xs); list(gen); list(gen)     # podruhé [] — generátor je jednorázový 🧨
[[0] * 3] * 3                   # 3× TEN SAMÝ řádek 🧨 → [[0] * 3 for _ in range(3)]
for x in xs: xs.remove(x)       # přeskakuje prvky 🧨 → nový list comprehension
for k in d: d[k2] = …           # RuntimeError: dictionary changed size during iteration
```

## 5. Async — vzory

```python
# sekvenčně vs souběžně
out = [await get(i) for i in ids]                         # 🐢
out = await asyncio.gather(*(get(i) for i in ids))        # 🚀 pořadí zachováno

# „allSettled"
results = await asyncio.gather(*coros, return_exceptions=True)
ok = [r for r in results if not isinstance(r, BaseException)]

# errgroup.WithContext: první chyba zruší ostatní
try:
    async with asyncio.TaskGroup() as tg:
        tasks = [tg.create_task(get(i)) for i in ids]
except* ValueError as eg:
    raise eg.exceptions[0] from None
values = [t.result() for t in tasks]

# timeout, který práci OPRAVDU zruší
try:
    async with asyncio.timeout(2):
        data = await fetch()
except TimeoutError:
    ...

# pool — errgroup.SetLimit
async def map_with_concurrency[T, R](
    items: Sequence[T], limit: int, fn: Callable[[T], Awaitable[R]]
) -> list[R]:
    sem = asyncio.Semaphore(limit)

    async def run(item: T) -> R:
        async with sem:
            return await fn(item)

    return await asyncio.gather(*(run(i) for i in items))

# retry: exponential backoff + full jitter, sleep a random injektované
async def retry[T](fn, *, retries=3, base=0.1, cap=5.0, sleep=asyncio.sleep, rand=random.random) -> T:
    for attempt in range(retries + 1):
        try:
            return await fn()
        except Exception:                    # CancelledError tudy neprojde — správně
            if attempt == retries:
                raise
            await sleep(rand() * min(cap, base * 2**attempt))

# úklid při zrušení
try:
    await work()
except asyncio.CancelledError:
    await cleanup()
    raise                                    # VŽDY znovu vyhodit

# blokující volání pryč z event loopu
result = await asyncio.to_thread(blocking_fn, arg)

# singleflight: do cache ukládej Task, ne hodnotu
task = self._inflight.get(key)
if task is None:
    task = asyncio.create_task(self._load(key))
    self._inflight[key] = task
return await task
```

`get(1)` bez `await` nic nespustí — vznikne jen objekt korutiny.
`create_task` spustí; referenci na task si **drž**.

## 6. FastAPI — modely, service, router, app

```python
class TodoCreate(BaseModel):
    model_config = ConfigDict(extra="forbid", str_strip_whitespace=True)
    title: str = Field(min_length=1, max_length=100)
    priority: int = Field(default=1, ge=1, le=5)

class TodoUpdate(BaseModel):
    model_config = ConfigDict(extra="forbid")
    title: str | None = Field(default=None, min_length=1)
    done: bool | None = None

class TodoOut(BaseModel):
    id: str
    title: str
    priority: int
    done: bool

class TodoService:
    def __init__(self) -> None:
        self._todos: dict[str, TodoOut] = {}

    def create(self, data: TodoCreate) -> TodoOut:
        todo = TodoOut(id=str(uuid4()), done=False, **data.model_dump())
        self._todos[todo.id] = todo
        return todo

    def get(self, todo_id: str) -> TodoOut:
        try:
            return self._todos[todo_id]
        except KeyError:
            raise TodoNotFound(todo_id) from None

    def update(self, todo_id: str, patch: TodoUpdate) -> TodoOut:
        todo = self.get(todo_id).model_copy(update=patch.model_dump(exclude_unset=True))
        self._todos[todo_id] = todo
        return todo

def get_service(request: Request) -> TodoService:
    return request.app.state.todos            # stav patří instanci appky, ne modulu

ServiceDep = Annotated[TodoService, Depends(get_service)]
router = APIRouter(prefix="/todos", tags=["todos"])

@router.post("", status_code=status.HTTP_201_CREATED)
def create_todo(body: TodoCreate, service: ServiceDep) -> TodoOut:
    return service.create(body)

@router.get("")
def list_todos(
    service: ServiceDep,
    done: bool | None = None,
    limit: Annotated[int, Query(ge=1, le=100)] = 20,
    offset: Annotated[int, Query(ge=0)] = 0,
    sort: Literal["created", "priority"] = "created",
) -> list[TodoOut]: ...

@router.get("/{todo_id}")
def get_todo(todo_id: str, service: ServiceDep) -> TodoOut:
    return service.get(todo_id)

@router.patch("/{todo_id}")
def update_todo(todo_id: str, body: TodoUpdate, service: ServiceDep) -> TodoOut:
    return service.update(todo_id, body)

@router.delete("/{todo_id}", status_code=status.HTTP_204_NO_CONTENT)
def delete_todo(todo_id: str, service: ServiceDep) -> None:
    service.delete(todo_id)

def create_app() -> FastAPI:                  # factory → čerstvý stav pro každý test
    app = FastAPI()
    app.state.todos = TodoService()
    app.include_router(router)
    return app
```

- Nevalidní tělo nebo parametr → **422** (ne 400). `"priority": "3"` projde jako `3` (lax mode).
- Návratová anotace (`-> TodoOut`) funguje jako `response_model`: co v modelu není, ven nejde.
- `def` handler běží ve thread poolu, `async def` na event loopu. Blokující volání
  v `async def` zastaví všechny requesty.

## 7. FastAPI — pipeline (pořadí!)

```
middleware (naposled registrovaný je VNĚJŠÍ)
  → routing                      404 / 405 vznikají tady, dependencies neběží
  → načtení těla                 rozbitý JSON → 422 ještě PŘED dependencies
  → dependencies: app → router → route → parametry (v pořadí signatury)
                                 401 / 403 vznikají tady
  → validace těla proti modelu   422 (až PO dependencies: chybějící klíč + nevalidní pole = 401)
  → handler
  → response_model serializace
  → middleware ven → background tasks → úklid yield dependencies
chyba z handleru: úklid yield dependencies → exception handler → middleware ven
```

```python
@app.middleware("http")
async def request_id(request: Request, call_next: Callable[[Request], Awaitable[Response]]) -> Response:
    rid = request.headers.get("x-request-id") or str(uuid4())
    response = await call_next(request)
    response.headers["x-request-id"] = rid
    return response

def require_api_key(
    settings: Annotated[Settings, Depends(get_settings)],
    x_api_key: Annotated[str | None, Header()] = None,
) -> None:
    if x_api_key is None:
        raise HTTPException(status.HTTP_401_UNAUTHORIZED, "missing API key")   # nevím, kdo jsi
    if x_api_key != settings.api_key:
        raise HTTPException(status.HTTP_403_FORBIDDEN, "invalid API key")      # vím, nesmíš

router = APIRouter(prefix="/todos", dependencies=[Depends(require_api_key)])

@app.exception_handler(TodoNotFound)          # doménová chyba → HTTP na jednom místě
async def on_not_found(request: Request, exc: TodoNotFound) -> JSONResponse:
    return JSONResponse(status_code=404, content={"error": {"code": "not_found", "message": str(exc)}})

@app.exception_handler(RequestValidationError)    # vlastní tvar 422
async def on_invalid(request: Request, exc: RequestValidationError) -> JSONResponse:
    fields = [".".join(map(str, e["loc"])) for e in exc.errors()]     # např. "body.title"
    return JSONResponse(status_code=422, content={"error": {"code": "invalid", "fields": fields}})

@asynccontextmanager                           # startup / shutdown
async def lifespan(app: FastAPI) -> AsyncIterator[None]:
    app.state.todos = TodoService()
    yield                                      # za yield: zavřít pool, klienta…

app = FastAPI(lifespan=lifespan)
```

## 8. FastAPI — DI vzory

```python
def get_db() -> Iterator[Connection]:          # yield dependency = defer
    conn = connect()
    try:
        yield conn
    finally:
        conn.close()

class Settings(BaseSettings):                  # čte env: API_KEY, PAGE_SIZE; validuje při startu
    api_key: str = "dev"
    page_size: int = 20

@lru_cache                                     # singleton
def get_settings() -> Settings:
    return Settings()

class Pagination:                              # třída jako dependency: Depends() bez argumentu
    def __init__(self, limit: Annotated[int, Query(ge=1, le=100)] = 20,
                 offset: Annotated[int, Query(ge=0)] = 0) -> None:
        self.limit, self.offset = limit, offset

PaginationDep = Annotated[Pagination, Depends()]

def require_role(role: str) -> Callable[..., User]:      # factory = parametrizovaná dependency
    def checker(user: Annotated[User, Depends(get_current_user)]) -> User:
        if role not in user.roles:
            raise HTTPException(403, "forbidden")
        return user
    return checker
```

Dependency se v rámci jednoho requestu vyhodnotí **jednou**, i když ji chce víc míst.

## 9. Testy

```python
@pytest.fixture
def client() -> Iterator[TestClient]:
    app = create_app()                                    # čerstvý stav
    app.dependency_overrides[get_settings] = lambda: Settings(api_key="test-key")
    with TestClient(app) as c:                            # with → proběhne lifespan
        yield c
    app.dependency_overrides.clear()

def test_create_strips_title(client: TestClient) -> None:
    r = client.post("/todos", json={"title": "  milk  "}, headers={"x-api-key": "test-key"})
    assert r.status_code == 201
    assert r.json()["title"] == "milk"

@pytest.mark.parametrize(                                 # ≈ Go table-driven test
    ("body", "code"),
    [({"title": ""}, 422), ({"title": "x", "nope": 1}, 422), ({"title": "ok"}, 201)],
)
def test_create_validation(client: TestClient, body: dict[str, object], code: int) -> None:
    assert client.post("/todos", json=body, headers={"x-api-key": "test-key"}).status_code == code

def test_not_found() -> None:
    with pytest.raises(TodoNotFound, match="nope"):
        TodoService().get("nope")

async def test_retry_backs_off() -> None:                 # async test, žádné reálné čekání
    delays: list[float] = []
    async def fake_sleep(s: float) -> None:
        delays.append(s)
    ...
    assert delays == [0.1, 0.2]

def handler(request: httpx2.Request) -> httpx2.Response:  # odchozí HTTP bez sítě
    return httpx2.Response(200, json={"page": 1, "total_pages": 1, "data": []})

client = httpx2.AsyncClient(transport=httpx2.MockTransport(handler), base_url="https://api.test")
```

Fake (ručně psaná třída za `Protocol`) > mock. Když už `patch`, tak tam, kde se
jméno **používá**, ne kde je definované.

## 10. Věty na pohovor

- *„Hinty interpret ignoruje. Statiku hlídá mypy, vstup na hranici validuje Pydantic."*
- *„Jména jsou reference. Proto nikdy mutable default a proto vracím nový objekt, místo abych měnil vstup."*
- *„Kvůli GILu vlákna nezrychlí CPU práci. I/O řeším asynciem, CPU posílám do procesů."*
- *„Korutina je líná: běží až po `await` nebo `create_task`. Promise v JS startuje hned."*
- *„`gather` při chybě ostatní neruší, `TaskGroup` ano. Timeout v asynciu práci opravdu zruší."*
- *„`CancelledError` nikdy nepolykám: uklidím ve `finally` a pošlu ho dál."*
- *„Blokující volání v `async def` zastaví celý server. Buď `def` handler, nebo `to_thread`."*
- *„Auth a parsování jsou dependencies, průřezové věci middleware, překlad doménových chyb exception handler."*
- *„401 neví, kdo jsem. 403 to ví a nepustí mě. 422 je nevalidní vstup, 409 konflikt stavu."*
- *„Stav držím v instanci aplikace a appku stavím přes `create_app()`, aby se testy neovlivňovaly."*
