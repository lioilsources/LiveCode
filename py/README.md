# Track F — Python + asyncio + FastAPI (týden před live codingem)

> **Instrukce pro Claude Code:** stejný režim jako Go a TS tracky. Vysvětluj česky,
> kód a identifikátory anglicky. Student je zkušený **Go** vývojář (služby, infra),
> zná **Dart/Flutter** a z Tracku D čerstvě **TypeScript + NestJS**. Python četl,
> ale backend v něm nepsal. Slabina: **„číst umím, limituje mě psaní"** a čas
> → u každého tématu drilly z prázdné stránky, ne další výklad.

## Proč tenhle track

Python je druhý nejčastější backendový jazyk na pohovorech a nejčastější jazyk
na HackerRanku. Live coding v něm skoro vždy znamená **FastAPI + Pydantic +
pytest**, k tomu otázky na `asyncio` a GIL. Cíl za týden: napsat z hlavy malou
REST službu (router → service → Pydantic modely → testy), `asyncio` pool
s limitem a nenechat se nachytat na „co to vypíše".

## Mapa Go → Python (most, po kterém půjdeš celý týden)

| Go | Python | Pozor na |
|---|---|---|
| statické typy, kompilátor | dynamické typy + **type hints** | hinty interpret **ignoruje**; hlídá je `mypy`, za běhu Pydantic |
| hodnoty se kopírují (`struct`) | jména jsou **reference na objekty** | aliasing, mutable default argument |
| implicitní interface | `typing.Protocol` (structural) / duck typing | `ABC` je nominální, jako Java |
| `type X struct` | `@dataclass` / Pydantic `BaseModel` | dataclass nevaliduje, `BaseModel` ano |
| sealed interface + type switch | union `A \| B` + `match` + `assert_never` | úplnost hlídá jen type checker |
| `error` jako hodnota | výjimky: `raise` / `try…except` | `except Exception`, nikdy holé `except:` |
| `fmt.Errorf("%w")`, `errors.Is/As` | `raise X from e`, `isinstance`, `__cause__` | |
| `defer` | `with` / `try…finally` | context manager uklízí i při výjimce |
| `nil` | `None` | `x or default` spolkne `0` a `""`; testuj `is None` |
| generika `[T any]` | `def f[T](…)`, `class Box[T]` (3.12+) | ve starším kódu `TypeVar` |
| goroutina | `asyncio.Task` (1 vlákno) / vlákno / proces | **GIL**: vlákna nezrychlí CPU práci |
| `go f()` startuje hned | `f()` jen vytvoří **korutinu**, nic neběží | běží až po `await` / `create_task` |
| `errgroup.WithContext` | `asyncio.TaskGroup` | `gather` při chybě ostatní **neruší** |
| `WaitGroup` + slice chyb | `gather(…, return_exceptions=True)` | |
| `context.Context` | zrušení tasku → `CancelledError` v místě `await` | `asyncio.timeout()` práci opravdu zruší |
| `errgroup.SetLimit` | `asyncio.Semaphore` / `Queue` + workeři | `gather` na 10k položek = 10k naráz |
| `sync.Mutex` | `asyncio.Lock` / `threading.Lock` | race i v 1 vlákně: check-then-act přes `await` |
| `http.Handler` + middleware | FastAPI path operation + `Depends` + middleware | pořadí v request pipeline |
| ruční DI v `main()` | `Depends(...)`, v testu `dependency_overrides` | |
| `encoding/json` + ruční validace | Pydantic model = parsování **i** validace | `"123"` → `123` (lax mode) |
| `go test`, table-driven, `httptest` | `pytest`, `parametrize`, `TestClient` | fixtures místo `setUp` |

## Plán týdne

Jeden den = jedna lekce ≈ 2–3 h. Každá lekce: `LESSON.md` → `examples/`
(spustitelné) → `drills/` (z prázdné stránky) → `exercise/` (zadání + testy).

| Den | Lekce | Obsah | Stav |
|---|---|---|---|
| F1 | [Python pro Go vývojáře](lessons/F1-py-basics/LESSON.md) | jména a reference, mutabilita, mutable default, pravdivost a `None`, comprehensions, funkce a closures, třídy a dunder metody, `match`, **hinty za běhu neplatí** | 🟡 |
| F2 | [Typy, dataclasses, chyby, kolekce](lessons/F2-typing-dataclasses-errors/LESSON.md) | `Protocol` vs `ABC`, generika, narrowing, `dataclass`, `Enum`, výjimky a `raise from`, context managery, `Counter`/`defaultdict`/`deque`/`heapq`, řazení, generátory | 🟡 |
| F3 | [asyncio & runtime](lessons/F3-asyncio-runtime/LESSON.md) | GIL, vlákna vs procesy vs asyncio, korutina vs task, `gather` vs `TaskGroup`, zrušení, timeout, **concurrency limit**, blokování event loopu, retry + backoff | 🟡 |
| F4 | [FastAPI základy](lessons/F4-fastapi-basics/LESSON.md) | path operations, parametry, Pydantic modely a validace, stavové kódy, **`Depends`**, `APIRouter`, `def` vs `async def`, CRUD | 🟡 |
| F5 | [FastAPI request pipeline](lessons/F5-fastapi-pipeline/LESSON.md) | middleware → dependencies → validace → handler → exception handlery; auth, role, lifespan, settings, `BackgroundTasks`, `contextvars` | 🟡 |
| F6 | [Testování & data](lessons/F6-testing-data/LESSON.md) | pytest fixtures a `parametrize`, fakes vs mocky, async testy, `TestClient`, `dependency_overrides`, repository pattern, stránkování, SQLAlchemy do hovoru | 🟡 |
| F7 | Mock interview | 2 úlohy z [`tasks/`](tasks/README.md) na čas + [`interview/THEORY_QA.md`](interview/THEORY_QA.md) + [`interview/GOTCHAS.md`](interview/GOTCHAS.md) | 🟡 |

Rychlé opáčko kdykoli: [`cheatsheet/PY_FASTAPI_CHEATSHEET.md`](cheatsheet/PY_FASTAPI_CHEATSHEET.md).
Online screening v Pythonu: [`hackerrank/`](hackerrank/README.md) +
[`cheatsheet/PY_ALGO_CHEATSHEET.md`](cheatsheet/PY_ALGO_CHEATSHEET.md) (Python verze Tracku C).

## Spouštění

```bash
cd py
uv sync                                                             # venv + závislosti

uv run python lessons/F1-py-basics/examples/01-names-and-mutability.py   # ukázka
uv run pytest lessons/F6-testing-data/examples                      # ukázky F6 jsou testy
uv run pytest lessons/F1-py-basics/drills/01-class-dunder           # jeden drill
uv run pytest lessons/F1-py-basics/drills                           # všechny drilly lekce
uv run pytest lessons/F1-py-basics/exercise                         # exercise (tvoje řešení)
uv run pytest tasks/02-map-concurrency                              # úloha (tvoje řešení)
uv run pytest tasks/02-map-concurrency/solution                     # vzorové řešení
uv run pytest --solutions                                           # všechna vzorová řešení
uv run mypy lessons/F2-typing-dataclasses-errors/drills/01-generic-fn    # typy v drillu (testy se nekontrolují)
uv run bin/typecheck tasks/06-lru-ttl-cache                         # typy tam, kde je i solution/
uv run ruff check lessons/F1-py-basics/drills                       # lint
```

`solution/` se přeskakuje, dokud na něj neukážeš cestou nebo nedáš `--solutions`.
Holé `mypy` nad adresářem se `solution/` hlásí duplicitní modul, proto `bin/typecheck`.
Každý adresář s testem je samostatný mini-projekt: test importuje kód vedle sebe
(`from drill import …`, `from main import app`) a `conftest.py` v kořeni hlídá,
aby se desítky modulů jménem `drill` navzájem nepletly.

Verze: Python 3.13, **FastAPI 0.168** (Starlette 1.x), Pydantic 2, pytest 9 +
pytest-asyncio (`asyncio_mode = auto`, async testy nepotřebují dekorátor), mypy 2.
HTTP klient je **`httpx2`**: pokračování `httpx` pod správou Pydantic se stejným
API (`Client`, `AsyncClient`, `MockTransport`, `raise_for_status`). `TestClient`
ho vyžaduje; ve starších projektech uvidíš `import httpx`.

## Konvence (pro generování dalšího obsahu)

- **Drill** = `drills/NN-name/drill.py` je **prázdný** (jen zadání v komentáři)
  + `test_drill.py`. Dokud není řešení, pytest hlásí `ImportError: cannot import
  name …` — to je záměr, obdoba hlášky kompilátoru v Go drillech.
- **Exercise** = `exercise/README.md` + kostra, která se **naimportuje** a hází
  `raise NotImplementedError("TODO")` + testy + `solution/`.
- **Task** (live coding na čas) = `tasks/NN-name/README.md` (zadání, časový
  limit, co interviewer sleduje) + kostra + testy + `solution/` (řešení a kopie
  testů, zelené). Na `solution/` se dívej až po pokusu.
- Testy leží **vedle kódu** v kořeni mini-projektu, jmenují se `test_*.py`.
  Žádné `__init__.py` ani vnořený `conftest.py` v kořeni mini-projektu. Lokální
  modul se nesmí jmenovat jako modul ze stdlib nebo závislost (`types.py`,
  `queue.py`, `token.py`, `fastapi.py`…) ani jako adresář v kořeni (`tasks.py`,
  `lessons.py`).
- Čas, náhoda a `sleep` se do kódu **injektují** (parametr / dependency), ať testy
  nečekají a jsou deterministické.
- Každý drill je ověřen referenčním řešením, které v repu není: leží
  v gitignorovaném `run/ref/<stejná cesta>/drill.py` a `bin/verify-drills` ho na
  dobu testu podloží místo prázdného souboru.
- Každá lekce končí 3 kontrolními otázkami → `PROGRESS.md` (v kořeni repa).
