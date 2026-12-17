# F6 — Testování & data: pytest, fakes, TestClient, repository, stránkování

> V Go máš `go test`, table-driven testy a `httptest`, v Tracku D to byl Jest
> a supertest. V Pythonu je to **pytest** a `TestClient`: principy stejné, obřadu
> míň. Žádné matchery, jen `assert`; žádný `beforeEach`, jen funkce, o kterou si
> test řekne jménem parametru. Na live codingu interviewer skoro vždy řekne *„a jak
> bys to otestoval?"* a nejlepší odpověď je **test napsat**. Druhá půlka lekce je
> datová vrstva: repository pattern, stránkování a co říct o SQLAlchemy.

## Jak spouštět ukázky

Ukázky 01–03 jsou **testy**, čtvrtá je skript. FastAPI samo je v F4 a F5; tady
se učíš, jak ho otestovat a jak pod něj postavit data.

```bash
cd py
uv run pytest lessons/F6-testing-data/examples                             # všechny tři
uv run python lessons/F6-testing-data/examples/04-sqlite-repository.py     # skript
```

## 0. Mapa: go test → Jest → pytest

| Go | Jest (Track D) | pytest |
|---|---|---|
| `func TestX(t *testing.T)` | `it('…', () => {})` | `def test_x():` — stačí jméno, nic se neregistruje |
| `if got != want { t.Errorf }` | `expect(got).toBe(want)` | `assert got == want` |
| `reflect.DeepEqual`, `cmp.Diff` | `toEqual` | `==` (je hluboké), rozdíl vypíše pytest |
| `[]struct{…}` + `t.Run` | `test.each` | `@pytest.mark.parametrize` |
| helper + `t.Cleanup` | `beforeEach` / `afterEach` | fixture s `yield` |
| ruční fake splňující interface | `jest.fn()`, `jest.Mocked<T>` | ruční fake; `Mock`, `AsyncMock`, `create_autospec` |
| `httptest.NewRecorder()` | `supertest(app.getHttpServer())` | `TestClient(app)` |
| jiné závislosti v `main()` testu | `overrideProvider`, `overrideGuard` | `app.dependency_overrides` |

## 1. pytest v kostce

**Discovery.** pytest projde adresář, vezme soubory `test_*.py` a v nich funkce
`test_*` (a metody `test_*` ve třídách `Test*`). Nic se neregistruje ani nedědí.
Adresář testu přidá na `sys.path`, proto funguje `from drill import paginate`.

**Holý `assert` stačí.** `==` je v Pythonu hluboké porovnání (list, dict,
dataclass, Pydantic model). A pytest při importu testovacího souboru každý
`assert` **přepíše** (assertion rewriting): uloží si mezivýsledky výrazu, takže při
pádu vypíše hodnoty obou stran a u kolekcí i místo, kde se liší. Zbytek jsou
obyčejné výrazy: `is` pro identitu a `None` (≈ `toBe`), `pytest.approx(0.3)` pro
floaty, vlastní hláška za čárkou: `assert res.status_code == 201, res.text`.

- ⚠️ Přepisují se jen testovací soubory a `conftest.py`; `assert` v pomocném modulu spadne
  bez hodnot. Do produkčního kódu na validaci nepatří: `python -O` asserty vyhodí.

```python
with pytest.raises(ValueError, match="invalid age"):   # match = re.search nad str(výjimky)
    parse_age("abc")
with pytest.raises(ValueError) as excinfo:
    parse_age("200")
assert str(excinfo.value) == "age out of range: 200"   # assert až ZA blokem
```

- 🧨 Co je v bloku **za** řádkem, který vyhodí, se nikdy nespustí. Assert uvnitř
  bloku je mrtvý kód a test je zelený (v Jestu stejně zradil zapomenutý `await`).
- ⚠️ `pytest.raises(Exception)` projde i na tvůj překlep (`AttributeError`). Vždy
  konkrétní typ. `match` je regulární výraz: závorky a tečky obal `re.escape(...)`.

**`parametrize` = table-driven test:**

```python
@pytest.mark.parametrize(
    ("raw", "want"),
    [
        ("42", 42),
        ("007", 7),
        pytest.param(" 7 ", 7, id="int-ignores-whitespace"),   # pojmenovaný řádek
    ],
)
def test_parse_age_valid(raw: str, want: int) -> None:
    assert parse_age(raw) == want
```

Každý řádek je samostatný test s vlastním id (`test_parse_age_valid[int-ignores-whitespace]`),
přesně jako `t.Run(name, ...)` nad `[]struct`; pád jednoho řádku ostatní nezastaví.
Bez `id` složí pytest jméno z hodnot (`[42-42]`), `ids=[...]` pojmenuje všechny
naráz. Chybové případy dej do druhé tabulky, ať v těle testu není `if`.

| Příkaz | Co dělá | Go |
|---|---|---|
| `pytest cesta/`, `soubor.py::test_x` | jen adresář, soubor, jeden test | `go test ./pkg -run TestX` |
| `-k "retry and not slow"` | výběr výrazem nad jmény testů | `-run regex` |
| `-x`, `--lf` | stop po první chybě; jen testy, které minule spadly | `-failfast` |
| `-v` / `-q` / `-s` | jméno každého testu / stručně / nezachytávej výstup (`print` je vidět hned) | `-v` |

## 2. Fixtures

**Analogie:** fixture je rekvizitář. Test neříká, *jak* se rekvizita vyrobí, jen
ji jmenuje v parametrech; rekvizitář ji před scénou přinese a po scéně odnese.
V Go je to helper `newTestDB(t)` s `t.Cleanup`, v Jestu `beforeEach` a sdílená proměnná.

```python
@pytest.fixture
def conn() -> Iterator[FakeConnection]:
    connection = FakeConnection()      # setup
    yield connection                   # ← tady běží test
    connection.close()                 # teardown: proběhne, i když test spadne

def test_query(conn: FakeConnection) -> None:     # jméno parametru = jméno fixture
    conn.execute("SELECT 1")
```

| Chci | Zapíšu | Pozor |
|---|---|---|
| úklid po testu | `yield` místo `return` | kód za `yield` ≈ `t.Cleanup` |
| fixture z fixture | parametr fixture je jiná fixture | staví se podle závislostí, uklízí se **pozpátku** (jako `defer`) |
| drahou věc jen jednou | `scope="module"` / `"session"` místo defaultu `"function"` | sdílený objekt jen pro čtení 🧨: jakmile do něj test zapíše, záleží na pořadí testů |
| objekt na míru | **factory fixture**: vrátí funkci, test volá `make_user(role="admin")` | test řekne jen to, co je pro něj podstatné (example 01) |
| spustit u každého testu | `autouse=True` | neviditelná magie, šetři s ní |

| Vestavěná fixture | Dá ti | Obdoba |
|---|---|---|
| `tmp_path` | čerstvý adresář (`pathlib.Path`) pro každý test | `t.TempDir()` |
| `monkeypatch` | `setenv`, `setattr(obj, "name", value)`, `setitem`; po testu vše vrátí | `t.Setenv`, `jest.spyOn` + `mockRestore` |
| `capsys`, `caplog` | zachycený výstup (`capsys.readouterr().out`) a logy (`caplog.messages`) | |

**Kam patří `conftest.py`.** Pytest ho načte sám pro jeho adresář a vše pod ním; fixtures
v něm vidí testy **bez importu** (v projektu tam bydlí `app`, `client`, `db_session`). V tomhle
repu je jediný v kořeni `py/` (odděluje mini-projekty), takže fixtures píšeš přímo do testu.

> Věta na pohovor: **„Fixture je setup s úklidem, o který si test řekne jménem
> parametru. Default scope je funkce, širší dávám jen read-only věcem a sdílené
> fixtures bydlí v `conftest.py`."**

## 3. Test doubles: stub, fake, mock

| | Co to je | Test se ptá na | Typicky |
|---|---|---|---|
| **stub** | vrací předem dané odpovědi | výsledek | „repozitář vrátí `None`" |
| **fake** | zjednodušená, ale funkční implementace (dict místo DB) | **stav** | repozitář, mailer, fronta |
| **mock** | pamatuje si volání, ty je pak ověřuješ | **interakci** | „e-mail odešel právě jednou" |

Ručně psaný fake za `Protocol`em obvykle vyhrává (v Go bys to jinak ani nenapsal):
test ověřuje **chování**, ne „kdo koho zavolal", takže ho refaktoring service
nerozbije; fake hlídá `mypy` proti portu, kdežto mock je `Any` a zastará potichu;
a je to deset řádků obyčejného kódu, které použiješ v každém dalším testu.

```python
class InMemoryUserRepository:              # fake portu UserRepository: nedědí, jen má stejné metody
    def __init__(self) -> None:
        self._rows: dict[str, User] = {}   # e-mail → User

    async def get_by_email(self, email: str) -> User | None:
        return self._rows.get(email)

    async def add(self, email: str) -> User:
        self._rows[email] = User(id=len(self._rows) + 1, email=email)
        return self._rows[email]
```

**`unittest.mock`** ber, když je výsledkem samo volání:

```python
notify = Mock(return_value=True)                          # ≈ jest.fn()
notify("eva", urgent=True)
notify.assert_called_once_with("eva", urgent=True)
fetch = AsyncMock(side_effect=[TimeoutError(), "ok"])     # 1. await hodí, 2. vrátí "ok"
repo = create_autospec(UserRepository, instance=True)     # ≈ jest.Mocked<UsersRepository>
repo.get_by_email.return_value = None                     # ≈ mockResolvedValue(undefined)
```

`Mock` přijme jakýkoli atribut i volání, `MagicMock` navíc umí `len(m)` a `with m:`,
`AsyncMock` vrací korutinu. `Mock(spec=X)` zná jen atributy `X`;
`create_autospec(X, instance=True)` navíc hlídá signatury a z `async def` metod udělá `AsyncMock`. Tři pasti 🧨:

1. **Mock bez `spec` spolkne překlep.** `Mock().get_by_emial("x")` projde a vrátí
   další mock. Vždy `spec=` nebo `create_autospec`.
2. **Zavoláno ≠ awaitováno.** U `AsyncMock` projde `assert_called_once_with`,
   i když chybí `await`. Ptej se `assert_awaited_once_with`.
3. **Výchozí návratová hodnota je další mock**: pravdivý a není `None`. Podmínka
   `if await repo.get_by_email(x) is not None` platí vždy, dokud nenastavíš `return_value = None`.

### Patchuj tam, kde se jméno HLEDÁ 🧨

```python
# rates.py
def fetch_rate(currency: str) -> float: ...        # volá cizí API

# checkout.py
from rates import fetch_rate                       # NOVÉ jméno checkout.fetch_rate
def total_in(currency: str, amount: float) -> float:
    return amount * fetch_rate(currency)           # hledá se v globals modulu checkout

# test_checkout.py
monkeypatch.setattr(rates, "fetch_rate", fake)     # ❌ checkout drží vlastní jméno → volá originál
monkeypatch.setattr(checkout, "fetch_rate", fake)  # ✅ tam, kde se jméno hledá
```

`from x import y` nekopíruje funkci, ale **referenci** do nového jména (F1). Kdyby
checkout psal `import rates` a volal `rates.fetch_rate(...)`, hledalo by se jméno
při každém volání v `rates` a patchoval bys tam. Ve starším kódu uvidíš
`@patch("checkout.fetch_rate")` z `unittest.mock`; pravidlo je stejné.

**Lepší než patch: injektuj.** Čas, náhoda, `sleep` a HTTP klient přijdou
parametrem nebo přes `Depends`, stejně jako v Go dáváš `clock` do structu:

```python
def new_session(*, now: Callable[[], datetime] = utc_now, make_token: Callable[[], str] = new_token) -> Session:
    return Session(token=make_token(), expires_at=now() + timedelta(minutes=30))   # defaulty: skutečný čas a secrets

new_session(now=lambda: datetime(2026, 1, 1, tzinfo=UTC), make_token=lambda: "t0k3n")   # test: žádný patch
```

> Věta na pohovor: **„Závislost schovám za Protocol a v testu jí dám ruční fake.
> Mock beru, jen když je výsledkem samo volání, a vždy se `spec`. Čas a náhodu
> injektuju, nepatchuju."**

## 4. Async testy

Async test je obyčejné `async def test_register() -> None:` s `await` uvnitř, bez
dekorátoru. Stará se o to plugin **pytest-asyncio** s `asyncio_mode = "auto"`
v `pyproject.toml`: každý `async def test_...` pustí ve vlastním čerstvém event
loopu a `async def` fixture stačí obyčejný `@pytest.fixture`. Ve striktním režimu
(default pluginu, potkáš ho jinde) píšeš `@pytest.mark.asyncio` a `@pytest_asyncio.fixture`.

🧨 **Zapomenutý `await`**: `service.register(...)` bez `await` jen vyrobí korutinu,
nic se nespustí a test porovnává objekt korutiny. Python vypíše
`RuntimeWarning: coroutine '...' was never awaited` a `mypy` to hlásí jako `unused-coroutine`.

**Retry a timeout bez čekání.** Test, který čeká pět sekund na backoff, nikdo
nepouští. `sleep` proto není v kódu natvrdo, je to parametr s rozumným defaultem
(`sleep: Callable[[float], Awaitable[None]] = asyncio.sleep`, celé v example 02):

```python
fetch = AsyncMock(side_effect=[TimeoutError(), TimeoutError(), "ok"])
sleep = AsyncMock()
assert await retry(fetch, sleep=sleep) == "ok"
assert sleep.await_args_list == [call(0.5), call(1.0)]    # backoff ověřený za 0 ms
```

Obdoba Jest fake timers bez globální magie: prostě jiná funkce. Timeout otestuješ
závislostí, která „visí navždy" (`await asyncio.Event().wait()`), a limitem 10 ms.
Ověř i to, že dostala `CancelledError`: timeout má práci zrušit, ne jen přestat čekat (F3).

**Uniklé tasky.** Co kód spustí, to taky ukončí, a v testu to jde ověřit:

```python
before = asyncio.all_tasks()
assert await fetch_or_none(hangs, timeout_s=0.01) is None
assert asyncio.all_tasks() == before           # po návratu nic neběží na pozadí
```

Task, který si v testu spustíš sám, zruš a dočkej: `task.cancel()` a `await task` uvnitř
`pytest.raises(asyncio.CancelledError)`. Uniklý task hlásí `Task was destroyed but it is pending!`; v kódu proto `TaskGroup` (F3).

## 5. Testování FastAPI

```python
@pytest.fixture
def client() -> Iterator[TestClient]:
    with TestClient(create_app()) as test_client:   # čerstvá appka; `with` spustí lifespan
        yield test_client

def test_create_item(client: TestClient) -> None:
    res = client.post("/items", json={"name": "pen", "price_czk": 50})
    assert res.status_code == 201
    assert res.json() == {"id": 1, "name": "pen", "price_czk": 50}
    assert res.headers["location"] == "/items/1"
```

`TestClient` je **synchronní** `httpx2.Client`, který appku volá přímo v procesu:
žádný port, žádný server, test je obyčejné `def`. Ověřuj tři věci: **status, tělo,
hlavičky**. U 422 se ptej na `detail[i]["loc"]` (`["query", "page"]`,
`["body", "email"]`), ne na text hlášky; ten se mezi verzemi Pydanticu mění.

Čtyři pasti 🧨:

1. **Bez `with` lifespan neproběhne.** `TestClient(app).get(...)` funguje, ale
   startup nikdo nespustil: `'State' object has no attribute 'rates'`.
2. **`dependency_overrides` žije na objektu appky.** Je to dict *původní funkce → náhrada*,
   klíčem je funkce, ne string: `app.dependency_overrides[get_repo] = lambda: fake_repo`
   (≈ `overrideProvider`; totéž s `get_current_user` ≈ `overrideGuard`). Na sdílené appce
   zůstane i dalším testům: ukliď ho (`.clear()` za `yield`), nebo líp appku nesdílej.
3. **Modulové `app = FastAPI()` + modulový stav** (`_items: dict = {}`) je jeden
   stav pro celý proces: testy se ovlivňují a závisí na pořadí. Lék je továrna
   `create_app()` a stav v `app.state`. V Go taky netestuješ proti `http.DefaultServeMux`.
4. **Override mění dependency, ne jméno.** Funguje jen na to, co je zapojené přes
   `Depends(...)`. Sahá-li routa na modulovou proměnnou, není co vyměnit.

**Async klient.** Když test sám potřebuje `await` (souběžné requesty přes
`gather`, společný loop s async DB session), vezmi `AsyncClient` nad `ASGITransport`.
⚠️ `TestClient` uvnitř `async def test_...` nepoužívej: je synchronní a zablokuje loop.

```python
async with app.router.lifespan_context(app):               # ⚠️ ASGITransport lifespan nespouští
    async with httpx2.AsyncClient(transport=httpx2.ASGITransport(app=app), base_url="http://test") as client:
        responses = await asyncio.gather(*(client.post("/items", json=item) for item in items))
```

**Odchozí HTTP.** Kód, který volá cizí službu, dostane klienta s falešným
transportem: žádná síť, žádný patch (v Go `httptest.NewServer` nebo vlastní
`http.RoundTripper`). Šev je parametr továrny `create_app(rates_transport=...)` nebo override.

```python
def rates_stub(request: httpx2.Request) -> httpx2.Response:
    if request.url.path == "/rates/EUR":
        return httpx2.Response(200, json={"czk": 25.0})
    return httpx2.Response(503)                             # nebo: raise httpx2.ReadTimeout(...)

http = httpx2.AsyncClient(transport=httpx2.MockTransport(rates_stub), base_url="https://rates.example")
```

> Věta na pohovor: **„API testuju přes `TestClient` nad čerstvou appkou z továrny.
> Repozitář a auth měním přes `dependency_overrides`, odchozí HTTP přes
> `MockTransport`. Ověřuju status, tělo i hlavičky."**

## 6. Repository pattern

V Go: service dostane interface, `main()` jí dá Postgres implementaci, test fake.
V Pythonu totéž s `Protocol`em. Tanec z Nestu (abstraktní třída jako DI token)
odpadá: FastAPI DI se neřídí typem, ale funkcí v `Depends(get_repo)`.

```python
class UserRepository(Protocol):                # port, patří ke konzumentovi (service)
    async def get(self, user_id: int) -> User | None: ...
    async def get_by_email(self, email: str) -> User | None: ...
    async def add(self, data: UserCreate) -> User: ...
    async def find_page(self, *, role: Role | None, offset: int, limit: int) -> tuple[list[User], int]: ...

class UserService:                             # neví, jestli dostala InMemory… nebo Sql…
    def __init__(self, repo: UserRepository) -> None:     # ≈ func NewUserService(repo UserRepository)
        self._repo = repo
```

- ⚠️ Stav implementace patří do `__init__`. Dict jako atribut třídy sdílí všechny instance.
- ⚠️ Metodu nepojmenuj `list`: ve třídě přestíní builtin a `-> list[User]`
  u další metody spadne na `'function' object is not subscriptable`.

| Vrstva | Dělá | Nedělá |
|---|---|---|
| routa | parsování a validace (Pydantic), status kódy, volá service | pravidla, SQL |
| service | pravidla (unikátní e-mail, `page → offset`), doménové chyby, hranice transakce | `HTTPException`, SQL |
| repository | dotazy, mapování řádek ↔ objekt, `LIMIT/OFFSET`, `COUNT` | pravidla, `commit` |

**Stránkuje repozitář**, ne service: service přepočítá `page/size → offset`,
repozitář vrátí `(items, total)`. Kdo načte celou tabulku a udělá slice, ztrácí
body. **Normalizaci** (trim, malá písmena) dej na jedno místo: do Pydantic modelu
na hranici, nebo do service, když bere syrové stringy.

**Transakce a unit of work.** Jádro jednou větou: **repozitář necommituje;
commituje ten, kdo zná celou operaci.** Unit of work je objekt, který drží jednu
transakci a repozitáře na ni navázané: doběhne blok → `commit`, vyletí výjimka →
`rollback`. Ve stdlib (celé i s výstupem v `examples/04-sqlite-repository.py`):

```python
with conn:                                 # sqlite3: commit při úspěchu, rollback při výjimce
    repo.add("frank@x.cz", "Frank")
    repo.add("eva@x.cz", "Eva podruhé")    # UNIQUE → DuplicateEmailError → zmizí i Frank
```

⚠️ `with conn:` spojení nezavírá, jen ukončí transakci. **Unikátnost hlídá
databáze:** kontrola `get_by_email` → `add` má mezi dvěma requesty race
(check-then-act přes `await`, F3). Unique index a překlad `IntegrityError` →
`EmailTakenError`; kontrola v kódu je jen hezčí hláška.

> Věta na pohovor: **„Service závisí na Protocolu, ne na implementaci: v testu
> in-memory fake, v produkci SQL. Repozitář necommituje, hranici transakce drží
> service nebo request."**

## 7. Stránkování a dotazy

```python
class ListQuery(BaseModel):
    model_config = ConfigDict(extra="forbid")                # ?foo=bar → 422
    page: int = Field(default=1, ge=1)
    size: int = Field(default=20, ge=1, le=100)              # horní mez
    sort: Literal["name", "-name", "created_at"] = "name"    # whitelist
    q: str | None = Field(default=None, min_length=1, max_length=50)

@router.get("")
def list_items(query: Annotated[ListQuery, Query()], service: ServiceDep) -> Page[Item]:
    return service.list_items(query)
```

Proti Nestu žádné `@Type(() => Number)` ani `transform: true`: převod `"2"` → `2`
dělá Pydantic podle typu. ⚠️ Bez `Query()` by FastAPI model hledalo v těle requestu.

| Bez čeho | Co se pokazí |
|---|---|
| `le=100` | `?size=1000000` je DoS na vlastní databázi |
| whitelist u `sort` | jméno sloupce nejde poslat jako parametr `?`, takže f-string = SQL injection; nebo řazení podle `password_hash` |
| `extra="forbid"` | překlep `?pgae=2` potichu vrátí první stránku |
| tie-breaker (`ORDER BY name, id`) | shodné hodnoty se mezi dotazy přehazují → položka na dvou stránkách, jiná na žádné |
| `COUNT(*)` se stejným `WHERE` | `total` nesedí k filtru |

Tvar odpovědi: `{items, total, page, size}`. Stránka za koncem je `200`
s `items: []`, ne `404`: kolekce existuje, jen je na té stránce prázdná.
🧨 `ORDER BY ?` nespadne. Seřadí podle konstanty, tedy nijak (example 04).

| | Offset (`page`, `size`) | Cursor (`after=<id>`, `size`) |
|---|---|---|
| SQL | `ORDER BY id LIMIT :n OFFSET :o` | `WHERE id > :after ORDER BY id LIMIT :n` |
| skok na stránku 7, `total` | ✅ | ❌ (jen „další") |
| hluboké stránky | 🐢 DB přeskakuje řádky | 🚀 index seek |
| insert během listování | položky se posunou nebo zdvojí | stabilní |

Na live coding stačí offset. Řekni, že pro feed nebo velkou tabulku bys šel do
cursoru nad `(created_at, id)` a klientovi ho dal jako neprůhledný token.

## 8. Databáze do hovoru: SQLAlchemy a Alembic

Otázka *„a s databází?"* přijde. SQLAlchemy tu **není nainstalovaná**: snippet je ilustrace, nespustíš ho.

```python
# ilustrace: SQLAlchemy 2.0, tady nespustitelné
class User(Base):
    __tablename__ = "users"
    id: Mapped[int] = mapped_column(primary_key=True)
    email: Mapped[str] = mapped_column(unique=True)
    orders: Mapped[list["Order"]] = relationship(back_populates="user")

with Session(engine) as session:
    user = session.scalars(select(User).where(User.email == email)).one_or_none()
    session.add(User(email="eva@x.cz"))
    session.commit()                       # bez commitu se při zavření session vše vrátí
```

| Pojem | Jednou větou | Obdoba |
|---|---|---|
| `Engine` | connection pool + dialekt, jeden na proces | `*sql.DB` |
| `Session` | **unit of work**: pamatuje si načtené a změněné objekty a pošle je v jedné transakci | `*sql.Tx` + identity map; Prisma `$transaction` |
| `select()` | styl 2.0; `session.query()` je starý zápis 1.x | query builder |
| `flush` vs `commit` | `flush` pošle SQL (dostaneš `id`), `commit` ukončí transakci | |
| `async_sessionmaker` | továrna na `AsyncSession` (asyncpg): `await session.scalars(...)` | |
| Alembic | migrace: `alembic revision --autogenerate -m "…"`, `alembic upgrade head` | goose, `prisma migrate` |
| SQLModel | Pydantic + SQLAlchemy v jedné třídě od autora FastAPI; na malé věci | |

**Kde transakce v requestu začíná a končí:** session žije jeden request jako
`yield` dependency (`async with session_factory() as session: yield session`, F4).
`commit` volá service na konci operace, zavření session vrátí všechno necommitnuté.
V testu `get_session` přepíšeš na session v transakci, která se po testu vrátí.

- 🧨 **N+1:** `for u in users: u.orders` je lazy load, tedy 1 + N dotazů. Lék:
  `select(User).options(selectinload(User.orders))` (druhý dotaz s `IN (...)`),
  pro many-to-one `joinedload`. V async lazy load skončí chybou `MissingGreenlet`.
- **Pool:** default `pool_size=5`, `max_overflow=10`. Request drží spojení po celou
  dobu session, tak ji nedrž přes pomalé HTTP volání. Sync session v `async def`
  blokuje event loop (F3). ⚠️ `Base.metadata.create_all()` není migrace.

> Věta na pohovor: **„`Session` je unit of work nad jednou transakcí, jedna na
> request přes `yield` dependency. Relace načítám `selectinload`, schéma mění Alembic."**

## 9. Co říct na pohovoru o testech

| Vrstva | Co testuje | Čím | Kolik |
|---|---|---|---|
| unit | service a čisté funkce: pravidla, chybové větve | fake repozitář, žádné HTTP | nejvíc, běží v ms |
| API | validace, status kódy, zapojení `Depends` | `TestClient` nad `create_app()` | happy path + chyby na endpoint |
| integrační | SQL repozitáře | skutečná DB (Testcontainers, služba v CI) | pár, jsou pomalé |

> *„Service testuju unit testy s fake repozitářem: jsou rychlé a pokryju chybové
> větve. Routy unit testem netestuju, jsou tenké; ověří je API test přes
> `TestClient`. Repozitář pouštím proti skutečné databázi v CI."*

**Zbývá pět minut. Co otestuju jako první:**

1. jednu happy path přes API (`POST` → 201 → `GET` vrátí totéž): důkaz, že drží zapojení,
2. chybovou větev, která nese doménové pravidlo (409 duplicitní e-mail, 404),
3. jeden `parametrize` na hranice validace (`size=0`, `size=101`, neznámý parametr).

A nahlas řekni, co bys přidal, kdyby byl čas. **Co nemockuju:** testovaný kód a čisté funkce;
Pydantic a FastAPI (testuju skrz ně `TestClient`em); databázi v testu repozitáře (mock nad
`execute` ověří jen to, že umím psát mock); cizí typy (zabalím je do vlastního portu a fakuju ten).

## 10. Shrnutí — pravidla do kapsy

1. Test je `def test_x()` a holý `assert`. `==` je hluboké, rozdíl vypíše pytest.
2. `pytest.raises(KonkrétníChyba, match=...)`; asserty až **za** blokem.
3. Tabulka = `parametrize`, řádky pojmenuj přes `id`.
4. Fixture = setup + `yield` + úklid. Default scope funkce; širší jen pro čtení.
5. Fake za `Protocol`em > mock. Mock vždy se `spec`, u async `assert_awaited_*`.
6. **Patchuj tam, kde se jméno hledá.** Ještě líp: čas, náhodu a `sleep` injektuj.
7. `async def test_...` bez dekorátoru; žádné skutečné čekání; co spustíš, to ukončíš.
8. `create_app()` na každý test, `with TestClient(app)`, výměny přes `dependency_overrides`.
9. Odchozí HTTP přes `MockTransport`. Ověřuj status, tělo, hlavičky.
10. Service zná port, ne implementaci. Repozitář stránkuje a necommituje.
11. Query model: horní mez `size`, whitelist `sort`, `extra="forbid"`, stabilní `ORDER BY`.
12. Unikátnost hlídá unique index; kontrola v kódu je jen hezčí hláška.

Dál: [`drills/`](drills/README.md) (6 drillů z prázdné stránky, v posledním píšeš testy ty)
a [`exercise/`](exercise/README.md) (Users API s repozitářem, service, stránkováním a testy, 40 min).

---

## Kontrolní otázky

1. Test zavolá `monkeypatch.setattr(rates, "fetch_rate", fake)`, ale funkce
   v `checkout.py` dál volá skutečné API. Proč? Jak to opravíš v testu a jak
   návrhem kódu, aby patch nebyl potřeba vůbec?
2. Dva testy sdílejí modulové `app = FastAPI()`. První nastaví
   `app.dependency_overrides[get_current_user]` a přes `POST` vytvoří položku.
   Co všechno z toho uvidí druhý test a proč? Jak to opravíš natrvalo?
3. Přijde `GET /users?page=3&size=500&sort=password`. Popiš krok po kroku, co se
   stane a jakou odpověď klient dostane. Kdo by u validního dotazu spočítal offset
   a kdo provedl stránkování? Proč má `size` horní mez a `sort` whitelist?
