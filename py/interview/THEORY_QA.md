# THEORY Q&A — Python / asyncio / FastAPI backend

> Otázky, které padají na ústní části a „mezi řečí" při live codingu.
> Odpovědi jsou psané tak, **jak je říct nahlas**: nejdřív jedna věta
> (jádro), pak 2–4 body detailu, pak případně příklad. Česky s anglickými
> termíny — tak, jak se o tom mluví v týmu.
>
> Trénink: přečti otázku, **odpověz nahlas** (klidně do telefonu), pak porovnej.
> Jádro řekni celé a **zastav se** — detail přidej, až když se interviewer doptá.
> Kdo zná Go, má výhodu — u každé otázky je, jak ji využít.

---

## Q1. Co je GIL a co znamená pro backend službu? ⚠️

**Past:** říct „Python neumí vlákna" nebo „díky GIL je můj kód thread-safe".
Obojí je špatně — vlákna na I/O fungují a zámky potřebuješ dál.

**Jádro:** *„GIL je zámek interpretu CPythonu, který k Python kódu pouští vždy
jen jedno vlákno — I/O službě to nevadí, protože se při čekání na síť uvolňuje,
ale CPU práci vlákna nezrychlí a tu škáluju procesy."*

- Existuje kvůli jednoduchosti interpretu: chrání **reference counting**
  a vnitřní struktury, C rozšíření nemusí být thread-safe.
- Pouští se při **blokujícím I/O** (socket, soubor, `time.sleep`) a v C kódu,
  který ho sám uvolní (NumPy, komprese, hashování) → vlákna na I/O fungují.
- GIL **nedělá tvůj kód thread-safe**. Chrání interpret, ne tvoje invarianty:
  check-then-act nebo `counter += f()` z víc vláken ztrácí zápisy
  → `threading.Lock`, stejně jako mutex v Go.
- **Free-threaded build** (bez GIL, PEP 703): ve 3.13 experimentální, od 3.14
  oficiálně podporovaný — pořád ale **volitelný** build, ne výchozí, a knihovny
  s C kódem ho musí podporovat. Dnes v produkci počítám s GIL.

**Go most:** *„V Go mi runtime rozloží goroutiny na všechna jádra. V Pythonu
jeden proces využije pro Python kód jedno jádro — paralelismus na CPU dělám
procesy, ne vlákny. Node má na JS jedno vlákno; Python vlákna má, jen se
o interpret střídají."*

---

## Q2. Vlákna vs asyncio vs multiprocessing — kdy co?

**Jádro:** *„Rozhoduje, na co kód čeká: hodně souběžného I/O → asyncio;
blokující knihovna bez async API → vlákna; CPU práce → procesy."*

| | Paralelně na CPU? | Cena | Kdy |
|---|---|---|---|
| **asyncio** | ❌ 1 vlákno, střídání na `await` | task je malý objekt → tisíce spojení | HTTP služba, volání API a DB, websockety |
| **vlákna** (`ThreadPoolExecutor`, `asyncio.to_thread`) | ❌ kvůli GIL; I/O souběžně ano | OS vlákno → desítky, ne tisíce | sync driver nebo SDK, soubory, legacy kód |
| **procesy** (`ProcessPoolExecutor`, `multiprocessing`) | ✅ každý má vlastní interpret i GIL | start + **pickle** dat tam i zpět, žádná sdílená paměť | parsování, obrázky, výpočty |

- V jedné službě se to **kombinuje**: asyncio jako kostra, `to_thread` na
  blokující volání, process pool nebo fronta (Celery, RQ, arq) na CPU.
- Vlákna jsou **preemptivní** (přepnutí kdekoli → zámky), asyncio
  **kooperativní** (přepnutí jen na `await` → race jen přes `await`).

**Go most:** *„Goroutina spojuje všechny tři: je levná jako asyncio task,
preemptivní jako vlákno a paralelní jako proces. V Pythonu si musím vybrat
podle zátěže."*

---

## Q3. Jak funguje asyncio event loop? Korutina vs Task vs Future?

**Jádro:** *„Event loop je smyčka v jednom vlákně, která nechá task běžet do
nejbližšího `await`, na kterém opravdu čeká, a pak pustí další; korutina je
jen předpis práce, Task je korutina naplánovaná na loopu a Future je slot na
výsledek, který přijde později."*

| | Co to je | Běží? | Obdoba |
|---|---|---|---|
| **korutina** (`c = f()`) | objekt vzniklý zavoláním `async def` | ❌ dokud ji někdo neawaituje nebo neobalí taskem | funkce, kterou jsi ještě nezavolal |
| **Task** (`create_task(c)`) | korutina zařazená na loop; podtřída `Future` | ✅ rozběhne se, jakmile aktuální task pustí loop | `go f()`, Promise |
| **Future** | nízkoúrovňový slot, do kterého někdo zapíše výsledek | — | channel na jednu hodnotu |

- `await coro` spustí korutinu **uvnitř aktuálního tasku**, jako volání funkce
  — žádná souběžnost. Ta vzniká až přes `create_task` / `gather` / `TaskGroup`.
- Plánování je **kooperativní**: přepnout se dá jen na `await`, který opravdu
  čeká (I/O, `sleep`, cizí task). Korutina, která nikde nečeká, loop nepustí.
- Žádné microtasky a macrotasky jako v Node — jedna fronta připravených
  callbacků, časovače a čekání na I/O (`epoll` / `kqueue`). Loop startuje
  `asyncio.run(main())`; ve FastAPI ho vlastní uvicorn.

**Go most:** *„Task je goroutina bez preempce a bez paralelismu. `go f()`
startuje hned, kdežto `f()` u async funkce jen vyrobí korutinu — to je rozdíl
i proti Node, kde je Promise eager."*

Viz `GOTCHAS.md` #10 — na tohle se ptají jako „co to vypíše?".

---

## Q4. Co se stane, když v `async def` zavoláš blokující funkci? (`def` vs `async def` ve FastAPI)

**Jádro:** *„Zastaví se celý event loop — dokud volání neskončí, neběží žádný
jiný request; blokující knihovna proto patří do obyčejného `def` endpointu,
který FastAPI pustí v thread poolu, nebo do `asyncio.to_thread`."*

- **`async def` vs `def` ve FastAPI:** `async def` path operation běží **na
  event loopu**, `def` **ve vlákně z thread poolu** (AnyIO, výchozí limit
  40 vláken). Pro dependencies platí totéž.
- Blokuje `time.sleep`, `requests`, synchronní DB driver, bcrypt, velký
  `json.loads`, CPU smyčka. Změřeno: 5 souběžných requestů na `async def`
  s `time.sleep(0.2)` trvá 1 s; v `def` endpointu 0,2 s.
- Nejhorší kombinace je `async def` + sync knihovna. Sync kód v `def`
  endpointu je v pořádku — limituje ho jen velikost poolu a GIL.
- Hlídání: asyncio debug mode (hlásí krok tasku delší než 100 ms), ruff
  pravidla `ASYNC`, metrika event loop lagu.

**Go most:** *„V Go blokující volání zaparkuje jednu goroutinu a scheduler jede
dál. Pod asynciem žádný scheduler není — platí stejné pravidlo jako v Node:
neblokuj loop."*

Viz `GOTCHAS.md` #11.

---

## Q5. `gather` vs `TaskGroup` — a jak funguje zrušení a timeout?

**Jádro:** *„`gather` při chybě nechá ostatní tasky běžet, `TaskGroup` je zruší
a počká na ně; zrušení je výjimka `CancelledError` vyhozená v místě `await`
a timeout je jen zrušení s budíkem."*

| | Při chybě | Výsledek | Go obdoba |
|---|---|---|---|
| `gather(*aws)` | vyhodí první chybu, ostatní **běží dál** | list v pořadí vstupu | `errgroup` bez contextu |
| `gather(..., return_exceptions=True)` | nevyhodí nic | hodnoty a výjimky v jednom listu | `WaitGroup` + slice chyb |
| `async with TaskGroup() as tg` | **zruší ostatní** a počká na ně | `ExceptionGroup` → `except*` | `errgroup.WithContext` |

```python
async def fetch_all(ids: list[int]) -> list[User]:
    async with asyncio.timeout(2):                 # deadline — po vypršení zruší vše uvnitř
        async with asyncio.TaskGroup() as tg:      # chyba jednoho zruší ostatní
            tasks = [tg.create_task(get_user(i)) for i in ids]
    return [t.result() for t in tasks]
```

- `task.cancel()` jen **požádá**: task dostane `CancelledError` v nejbližším
  `await`. Smí uklidit (`finally`, `async with`), ale musí ji poslat dál. Je to
  `BaseException` → `except Exception` ji nechytí, holé `except:` ano (GOTCHAS #13).
- `asyncio.timeout(2)` práci po vypršení opravdu **zruší** a ven vyhodí
  `TimeoutError` — na rozdíl od `Promise.race`, kde práce běží dál.
- Zrušení se šíří dolů **samo**: zrušený task zruší i to, na co čeká
  (`gather`, `TaskGroup`, vnořené korutiny). Žádný `ctx` v parametrech.

`TaskGroup`, `asyncio.timeout` a `except*` jsou od 3.11; starší kód používá
`gather` a `asyncio.wait_for`. Limit souběžnosti neřeší nic z toho
→ `asyncio.Semaphore(n)`.

**Go most:** *„Context v Go předávám ručně a goroutina ho musí sama číst.
V asynciu je zrušení vlastnost tasku: přijde jako výjimka v `await`, takže
`finally` funguje jako `defer`. `TaskGroup` je errgroup.WithContext."*

---

## Q6. Jak škáluješ Python službu? ⚠️

**Past:** okamžitě odpovědět „Kubernetes, autoscaling". To je infra —
interviewer se ptá, jestli rozumíš **runtime**. Začni uvnitř procesu.

**Jádro:** *„Začnu uvnitř procesu — neblokovat event loop, omezit souběžnost
směrem ven a CPU práci dát do process poolu nebo fronty — a protože jeden
proces využije jedno jádro, na víc jader pouštím víc worker procesů a nad nimi
repliky."*

Ve vrstvách:

1. **Neblokovat event loop** — async HTTP klient a DB driver, blokující volání
   do `to_thread` nebo `def` endpointu, měřit event loop lag.
2. **Řízená concurrency** — `Semaphore` na odchozí volání, jeden sdílený
   `AsyncClient` (connection pool) založený v `lifespan`, správně velký pool
   k DB, timeouty všude.
3. **CPU práce mimo loop** — `ProcessPoolExecutor` přes `run_in_executor`, nebo
   asynchronně přes frontu (Celery, RQ, arq) na samostatné workery.
4. **Víc jader = víc procesů** — `uvicorn --workers N`, nebo gunicorn jako
   process manager s uvicorn workery. Každý worker má vlastní event loop, GIL
   i paměť. V Kubernetes častěji **1 proces na pod a víc replik**.
5. **Stateless** — cache, rate limit ani session v paměti procesu workery
   nesdílí → Redis nebo DB.

**WSGI vs ASGI** (padá jako doplňující otázka): WSGI (Flask, klasické Django)
je synchronní rozhraní — request drží vlákno nebo proces, dokud neskončí. ASGI
(FastAPI, Starlette) je async — `async def app(scope, receive, send)`, tisíce
spojení v jednom procesu, websockety, `lifespan`. FastAPI potřebuje ASGI
server (uvicorn); gunicorn je původem WSGI server, proto se k němu přidává
uvicorn worker (dnes balíček `uvicorn-worker`, ve starších návodech
`uvicorn.workers.UvicornWorker`).

**Go most:** *„V Go stačí jeden proces a `GOMAXPROCS`. V Pythonu je multi-core
otázka procesů — stejně jako v Node. Bounded parallelism je pořád worker pool,
jen místo goroutin nad channelem mám tasky se semaforem."*

---

## Q7. Mutable vs immutable — a jak se předávají argumenty?

**Jádro:** *„Proměnná je jen jméno navázané na objekt a přiřazení ani předání
argumentu nic nekopíruje — funkce dostane tentýž objekt, takže mutable (list,
dict, vlastní třída) může volajícímu změnit, immutable (int, str, tuple) ne."*

```python
def add(items: list[int]) -> None:
    items.append(1)      # mutace — volající ji uvidí

def replace(items: list[int]) -> None:
    items = [99]         # přiřazení — převáže jen lokální jméno, venku se nic nestane
```

- Říká se tomu *pass by object reference*: není to ani „by value" (nekopíruje
  se), ani „by reference" (přiřazením do parametru volajícímu nic nezměníš).
- Immutable: `int`, `float`, `bool`, `str`, `bytes`, `tuple`, `frozenset`.
  Mutable: `list`, `dict`, `set`, instance tříd. Klíč dictu musí být hashable
  → v praxi immutable. `tuple` je immutable jen navrchu — list uvnitř měnit jde.
- **Mutable default argument:** default se vyhodnotí jednou při `def` a sdílí
  ho všechna volání → default `None` a nový objekt uvnitř (GOTCHAS #1).
- Kopie je vždy explicitní a **mělká** (`list(xs)`, `xs.copy()`, `{**d}`),
  hluboká `copy.deepcopy`. Vstupy nemutuju — vracím nový objekt.

**Go most:** *„V Go se struct při přiřazení kopíruje a sdílení si řeknu
pointerem. V Pythonu je pointer všechno — chová se to jako slice nebo mapa
v Go: předám ji funkci a ta mi ji změní."*

---

## Q8. Type hints za běhu nic nedělají — odkud se bere validace?

**Jádro:** *„Type hints interpret ignoruje, hlídá je jen mypy nebo pyright před
spuštěním — data zvenku proto za běhu ověří až Pydantic model na hranici
systému; uvnitř mi stačí dataclass."*

- `def f(x: int)` zavolané se stringem projde; `user: User = json.loads(body)`
  nic neověří — obdoba `as` v TS.
- Hinty za běhu ale **existují jako metadata** (`__annotations__`) a knihovny je
  čtou: Pydantic z nich staví validátor, FastAPI parsování parametrů, DI
  a OpenAPI, `@dataclass` seznam polí.
- Pydantic je ve výchozím stavu **lax**: `"123"` → `123`. Přísně `strict=True`.

**`dataclass` vs `BaseModel` vs `TypedDict` vs `NamedTuple`:**

| | Validuje za běhu? | Co to je | Kam patří |
|---|---|---|---|
| `@dataclass` | ❌ | třída s vygenerovaným `__init__`, `__eq__`, `__repr__`; `frozen=True`, `slots=True` | vnitřní doménové objekty (≈ Go struct) |
| Pydantic `BaseModel` | ✅ parsuje, validuje, serializuje | `model_validate`, `model_dump`, JSON schema | hranice: request / response, config, zprávy z fronty |
| `TypedDict` | ❌ | jen typ pro obyčejný `dict` | tvar JSONu, který nepřevádíš na objekty |
| `NamedTuple` | ❌ | immutable tuple se jmény polí | malá návratová hodnota |

**Klíčová věta:** *„Pydantic na hranici, dataclass uvnitř — validace stojí čas,
platím ji tam, kde přicházejí cizí data."*

**Go most:** *„V Go typy vynutí kompilátor a `json.Unmarshal` aspoň hlídá typy
polí. V Pythonu je type checker krok v CI a za běhu nic — Pydantic model je
`Unmarshal` a validace v jednom. Stejná situace jako v TS: DTO
s class-validatorem nebo zod."*

---

## Q9. `Protocol` vs `ABC` — a co je duck typing?

**Jádro:** *„`Protocol` je structural jako interface v Go — třída ho splní tím,
že má správné metody, a hlídá to type checker; `ABC` je nominální — musím z ní
dědit a bez implementace abstraktních metod nevznikne instance."*

- **Duck typing** = za běhu rozhoduje, jestli objekt metodu má, ne jakého je
  typu. `Protocol` je jeho statická kontrola: kontrakt si definuje **konzument**
  (`class UserRepo(Protocol): ...`), fake v testu z ničeho nedědí.
- `ABC` + `@abstractmethod`: chyba už při vytvoření instance
  (`TypeError: Can't instantiate abstract class…`). Hodí se, když chci sdílet
  implementaci v předkovi nebo vynutit dědičnost u pluginů.
- `isinstance(x, MyProtocol)` jde jen s `@runtime_checkable` a kontroluje jen
  **existenci** metod, ne signatury.
- Pro DI ve FastAPI je to jedno — závislost je funkce (`Depends(get_repo)`),
  ne typ; `Protocol` je jen anotace. (V Nestu interface nemohl být DI token.)

**Go most:** *„Protocol je Go interface: implicitní, malý, definovaný u toho,
kdo ho používá. ABC je `implements` z Javy. Rozdíl proti Go: splnění protokolu
hlídá mypy, ne kompilátor — bez type checkeru v CI zbyde jen duck typing."*

---

## Q10. Jak Python spravuje paměť? A co s daty, která se do ní nevejdou?

**Jádro:** *„CPython počítá reference a objekt uvolní hned, jak na něj přestane
vést poslední odkaz, cykly dočišťuje garbage collector — a velká data proto
neskládám do listu, ale proudím generátorem, takže v paměti je vždy jen jeden
kus."*

- Refcount = uvolnění **okamžitě a deterministicky**. Na zavření souboru nebo
  spojení se na něj přesto nespoléhá — zdroje patří do `with`.
- Cyklický GC (modul `gc`) běží občas a řeší jen objekty v cyklu (rodič ↔ dítě,
  closure). Leaky v praxi nebývají cykly, ale **živé reference**: globální dict
  nebo cache bez limitu, seznam hotových tasků, closure držící velký objekt.
- **Generátor** (`yield`, `(x for x in xs)`) je líný iterátor: další prvek
  spočítá, až si o něj řekneš. `for line in file`, `itertools.islice`
  a `batched`, čtení z DB po dávkách, `StreamingResponse` ve FastAPI. Async
  varianta: `async def` s `yield` → `async for`.
- Past: generátor jde projít **jen jednou** (GOTCHAS #7).

**Go most:** *„Go má tracing GC a hodnoty na stacku. V Pythonu je všechno objekt
na haldě a refcount se mění při každém přiřazení — to je mimochodem důvod,
proč existuje GIL. Generátor je jako `for v := range ch`: producent počítá,
až když konzument bere."*

---

## Q11. Dekorátory a context managery — co jsou uvnitř?

**Jádro:** *„Dekorátor je funkce, která vezme funkci a vrátí jinou — `@d` nad
`def f` je jen zkratka za `f = d(f)`; context manager je objekt s `__enter__`
a `__exit__`, u kterého `with` zaručí úklid i při výjimce."*

```python
def timed[**P, R](fn: Callable[P, R]) -> Callable[P, R]:
    @functools.wraps(fn)                       # zachová __name__ a docstring
    def wrapper(*args: P.args, **kwargs: P.kwargs) -> R:
        start = time.perf_counter()
        try:
            return fn(*args, **kwargs)
        finally:
            log.info("%s took %.3fs", fn.__name__, time.perf_counter() - start)
    return wrapper
```

- Dekorátor s parametry (`@retry(attempts=3)`) je funkce, která dekorátor
  **vrací** — tři úrovně `def`. Pro `async def` musí být i wrapper `async def`
  s `await fn(...)`.
- Použití: retry, měření, cache (`functools.lru_cache`), registrace —
  `@app.get("/users")` handler jen zapíše do routeru.
- Context manager: třída s `__enter__` / `__exit__`, nebo kratší
  `@contextmanager` nad generátorem (před `yield` setup, po něm úklid).
  Async: `async with`, `@asynccontextmanager`.
- Použití: soubory, zámky, transakce (commit nebo rollback podle výjimky),
  `asyncio.timeout`, `TaskGroup`, FastAPI `lifespan` a dependency s `yield`.

**Go most:** *„Dekorátor je middleware — `func(next Handler) Handler` se
syntaxí `@`. Context manager je `defer` svázaný s blokem místo s funkcí;
navíc vidí výjimku, takže umí rozhodnout commit vs rollback."*

---

## Q12. Jak funguje dependency injection ve FastAPI? ⚠️

**Past:** popsat Nest nebo Spring — kontejner, providery, singletony. FastAPI
nic z toho nemá a interviewer pozná, že framework znáš jen z analogie.

**Jádro:** *„FastAPI nemá kontejner: závislost je obyčejná funkce uvedená
v signatuře handleru přes `Depends`, kterou framework při každém requestu
zavolá — i s jejími vlastními závislostmi — a výsledek předá jako argument."*

```python
async def get_session() -> AsyncIterator[AsyncSession]:
    async with session_factory() as session:
        yield session                            # kód po yield = úklid

def get_user_service(session: Annotated[AsyncSession, Depends(get_session)]) -> UserService:
    return UserService(UserRepo(session))

ServiceDep = Annotated[UserService, Depends(get_user_service)]

@router.get("/users/{user_id}")
async def get_user(user_id: int, service: ServiceDep) -> UserOut: ...
```

- **Per request:** všechno se vytváří pro každý request znovu; v rámci jednoho
  requestu se výsledek **cachuje** — `get_session` na třech místech stromu je
  jedna session.
- **`yield` dependency** = setup + teardown. Úklid proběhne vždy; při chybě
  dostane dependency výjimku v místě `yield` (umí rollback), jinak běží
  v aktuálních verzích až po odeslání odpovědi.
- **Singleton** si dělám sám: objekt založený v `lifespan` (pool, HTTP klient)
  v `app.state`, nebo `@lru_cache` nad `get_settings()`.
- **Testy:** `app.dependency_overrides[get_repo] = lambda: FakeRepo()` —
  vymění se uzel stromu, nic se nepatchuje.

**Go most:** *„V Go skládám závislosti ručně v `main()`, jednou při startu.
FastAPI používá stejně ruční factory funkce, jen je volá při každém requestu.
Proti Nestu: žádné `@Injectable`, moduly ani tokeny — klíčem je sama funkce,
a proto ji jde v testu přepsat."*

---

## Q13. Popiš cestu requestu ve FastAPI. Kde vzniká 401, 403 a 422?

**Jádro (pořadí zpaměti):**

```
request
  → ASGI server            (uvicorn)
  → middleware             (naposledy přidaný je nejvíc venku: request ID, logování, CORS)
  → router                 (najde path operation; jinak 404 / 405)
  → dependencies           (Depends: auth → 401 / 403, session, service)
  → validace vstupu        (path, query, headers, body proti hintům → 422)
  → handler                (path operation → service)
  → response model         (výstup se zvaliduje a ořízne podle response_model)
  → exception handlery     (HTTPException, RequestValidationError, doménové chyby → odpověď)
  → middleware             (cesta zpět)
response
  → úklid dependencies po yield, background tasks
```

| Kód | Kde vzniká |
|---|---|
| **422** | validace vstupu (Pydantic) — **bez tvého kódu**, handler se vůbec nezavolá |
| **401** | auth dependency: chybí nebo neplatí identita (`HTTPBearer`, vlastní `get_current_user`) |
| **403** | dependency na roli nebo vlastnictví: identita je známá, ale nemá právo |
| **404** | router (neznámá cesta), nebo doménová chyba „nenalezeno" ze service |
| **500** | neošetřená výjimka, nebo **výstup** neodpovídá `response_model` |

- Auth je **dependency, ne middleware** — potřebuje vědět, který handler se
  volá, a umí mu rovnou předat uživatele.
- ⚠️ Dependencies běží dřív, než se vyhodí chyba validace: request bez tokenu
  **a** s nevalidním tělem dostane 401, ne 422. Jen nerozparsovatelný JSON
  spadne na 422 ještě před nimi.
- Middleware dostane 401 i 422 jako **hotovou odpověď**; neošetřená výjimka jím
  proletí jako výjimka a 500 z ní udělá až vnější vrstva.

**Go most:** *„Middleware je stejné `func(next) Handler` jako v Go. Co v Go
píšu ručně na začátku handleru — dekódování JSONu, validaci, auth — tady
deklaruju typy a `Depends` a framework to udělá před handlerem. Proti Nestu:
guard je dependency, pipe je Pydantic validace, exception filter je exception
handler."*

---

## Q14. Jaká je tvoje strategie error handlingu?

**Jádro:** *„Service vyhazuje doménové výjimky a o HTTP neví, na status kódy je
překládá jeden exception handler — a co neumím ošetřit, nechytám: skončí to
jako 500 se stack trace v logu a bez detailu pro klienta."*

- Vlastní hierarchie: `class DomainError(Exception)`, pod ní `NotFoundError`,
  `ConflictError` → `@app.exception_handler(DomainError)` vrací jednotný JSON.
  `HTTPException` házím jen v HTTP vrstvě (router, dependencies).
- Chytám **konkrétní** typ. Nikdy holé `except:` ani `except Exception: pass`
  — spolkne bug, a `BaseException` navíc i zrušení tasku.
- Překlad chyby s kontextem: `raise UserNotFound(user_id) from e` — původní
  výjimka zůstane v `__cause__` a v tracebacku.
- Úklid přes `with` / `try…finally`, ne přes `except`. Chyby z `TaskGroup`
  chodí jako `ExceptionGroup` → `except*`. Retry jen na **přechodné** chyby
  (timeout, 503), ne na 4xx.

**Go most:** *„V Go je chyba hodnota a každé volání ji viditelně vrací.
V Pythonu ze signatury nepoznám, co funkce vyhodí — o to důležitější jsou
pravidla: úzké `except`, doménové typy, jeden handler na hranici.
`errors.Is` / `errors.As` je `except SpecificError`, `%w` je `raise … from`."*

---

## Q15. Jak testuješ FastAPI službu?

**Jádro:** *„Ve třech vrstvách: service jako obyčejné funkce s fake
repozitářem, HTTP vrstvu přes `TestClient` se závislostmi vyměněnými přes
`dependency_overrides` a integračně proti skutečné DB v CI."*

- **Fixtures** místo `setUp`: funkce s `@pytest.fixture`, test si o ni řekne
  jménem parametru; `yield` = teardown, `scope` řídí životnost. `parametrize`
  = table-driven test.
- **Fake místo mocku:** in-memory implementace protokolu repozitáře — testuje
  chování, ne to, které metody se volaly. `Mock` / `AsyncMock` jen na hranici
  (cizí SDK); odchozí HTTP přes `MockTransport` klienta.
- **`app.dependency_overrides`** nastavuju ve fixture a po testu `clear()`;
  moduly nepatchuju. `TestClient` je synchronní a `lifespan` spustí jen jako
  `with TestClient(app) as client`.
- Async kód: `async def test_…` (pytest-asyncio); čas a `sleep` injektuju, ať
  test nečeká. Testuju chybové větve (401, 404, 409, 422) a že se vedlejší
  efekt **nestal**.

**Go most:** *„Table-driven testy přenáším do `parametrize`, `httptest` je
`TestClient` a fake repozitář píšu jako v Go — malá struktura splňující
interface. Fixture s `yield` je helper s `t.Cleanup`."*

Detail: `lessons/F6-testing-data/LESSON.md`.

---

## Q16. SQLAlchemy: session, transakce a N+1?

**Jádro:** *„Session je unit of work — sbírá změny objektů a při commitu je
pošle do DB v jedné transakci, držím jednu na request; N+1 vzniká, když se
relace k načtenému seznamu dotahují lazy po jedné, a řeším ho eager loadingem
(`selectinload`, `joinedload`)."*

- **Jedna session na request:** dependency s `yield` — commit na konci,
  rollback při výjimce. Session ≠ connection (spojení si půjčuje z poolu) a není
  bezpečná pro souběžné použití → nesdílet mezi tasky v `gather`. Transakce
  krátké, žádné HTTP volání uvnitř.
- **Async:** `AsyncSession` + async driver. Lazy loading tam nejde — sáhnutí
  na nenačtenou relaci skončí chybou (`MissingGreenlet`), relace načítám
  explicitně. Se sync session patří endpoint do `def`, ne `async def` (Q4).
- Unikátnost hlídá **unique index** (`IntegrityError` → 409), ne `SELECT`
  + `INSERT`. Souběžné úpravy: optimistic locking (sloupec `version`) nebo
  `SELECT … FOR UPDATE`.
- Schéma přes migrace (**Alembic**), ne `create_all` v produkci.

**Go most:** *„Stejné jako `db.BeginTx` a předávání `tx` místo `db` — session
je ten `tx`, jen si navíc pamatuje načtené objekty. Dotaz v cyklu v Go vidím
v kódu; v ORM se schová za přístup k atributu, proto si v testech zapínám
logování SQL."*

---

## Věty na pohovor

Jednovětá shrnutí, která signalizují senioritu. Řekni je **mezi řečí** při
live codingu, ne jako přednášku.

- *„GIL pouští k Python kódu jedno vlákno — vlákna jsou na I/O, na CPU procesy."*
- *„Zavolání async funkce nic nespustí; běží až s `await` nebo `create_task`."*
- *„Každý task musí mít vlastníka, který na něj počká a vyzvedne chybu — fire-and-forget task se ztratí i s výjimkou."*
- *„`gather` je fail-fast, ale ne cancel-fast; errgroup sémantiku má `TaskGroup`."*
- *„Zrušení v asynciu je výjimka v místě `await` — `CancelledError` nepolykám, stojí na ní i timeouty."*
- *„Jedno blokující volání v `async def` zastaví všechny requesty; sync knihovna patří do `def` endpointu nebo `to_thread`."*
- *„`await` ve smyčce je sekvenční, `gather` bez limitu je DDoS na vlastní downstream — chci semafor."*
- *„V asynciu nemám data races, ale check-then-act přes `await` atomický není."*
- *„Type hints za běhu nic nevynutí — na hranici validuje Pydantic, uvnitř hlídá mypy."*
- *„Service vyhazuje doménové výjimky, na HTTP je překládá jeden exception handler."*
- *„Závislosti jdou do handleru přes `Depends`, takže je v testu vyměním přes `dependency_overrides` a nic nepatchuju."*
- *„Defaulty testuju přes `is None`, ne `or` — nula je validní hodnota."*
- *„Python škáluju procesy: N workerů je N event loopů, takže stav nesmí žít v paměti procesu."*
- *„Unikátnost hlídá DB unique index, kontrola v kódu je jen hezčí hláška."*

---

## Go zkušenost jako výhoda — jak to prodat

Nemáš za sebou roky Python backendu. **Nezakrývej to — přerámuj to.**
Interviewer hledá člověka, který rozumí backendu; jazyk je nástroj.

**Úvodní věta, když se zeptají na zkušenost s Pythonem:**

> *„Backend dělám hlavně v Go — služby, infrastruktura, concurrency. Async model
> s jedním vláknem znám z Dartu a z TypeScriptu, takže asyncio pro mě není nový
> koncept, jen jiná syntaxe. Na FastAPI se mi líbí, že deklarativně dělá to, co
> v Go píšu ručně: parsování a validaci na hranici, DI, middleware řetězec.
> Takže mapuju koncepty, které už znám, na jiný jazyk."*

**Kde Go zkušenost reálně pomáhá — a řekni to:**

| Téma | Co říct |
|---|---|
| Concurrency | „Bounded parallelism znám z worker poolů v Go — v asynciu je to semafor nebo fronta s workery." |
| Cancellation | „Na context jsem zvyklý; v asynciu je zrušení vlastnost tasku a přijde jako výjimka — hlídám, abych ji nespolkl." |
| Chyby | „Z Go mám návyk každou chybu vědomě řešit, proto úzké `except`, doménové typy a žádný task bez vlastníka." |
| Rozhraní | „`Protocol` je implicitní interface z Go — malý a definovaný u konzumenta." |
| Typy | „Jsem zvyklý na kompilátor, takže mypy ve strict módu beru jako součást buildu." |
| Testy | „Table-driven testy přenáším do `parametrize`, fake místo mocku píšu jako v Go." |
| Distribuované systémy | „Retry, idempotence, outbox jsou jazykově nezávislé — to jsem stavěl." |
| Výkon | „Vím, kde je Python slabší (CPU, GIL) a kdy bych sáhl po procesech, frontě nebo Go službě." |

**Co nedělat:**

- ❌ Neomlouvat se („v Pythonu nejsem moc dobrý"). → ✅ „Tohle API si ověřím v dokumentaci — v Go bych to udělal takhle, ve FastAPI je ekvivalent…"
- ❌ Nekritizovat Python („v Go by to bylo rychlejší"). → ✅ Srovnávat věcně, s trade-offy.
- ❌ Nepsat Go v Pythonu (vracení `(value, err)`, gettery a settery, smyčka přes index). → ✅ Použít idiomy jazyka: výjimky + handler, comprehension, `with`, dataclass.
- ❌ Neutíkat k infrastruktuře, když se ptají na runtime (Q6).
- ❌ Neříkat všechno, co víš. → ✅ Jádro jednou větou a zastavit se: „Mám jít do detailu?"

**Když nevíš syntaxi:** řekni nahlas, co chceš udělat, a napiš to nejlíp, jak
umíš. *„Chci tady validovat, že limit je do 100 — v Pydanticu je na to
`Field(le=100)`, pokud si dobře pamatuju."* Interviewera zajímá, jestli víš
**co** a **proč**; syntaxi ti klidně napoví.
