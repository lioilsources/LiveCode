# F4 — FastAPI základy: path operations, Pydantic, Depends, CRUD

> V Go si handler napíšeš celý sám: `r.PathValue("id")`, `strconv.Atoi`,
> `Decode(&req)`, `if` na každé pole, `w.WriteHeader`. V Nestu jsi totéž
> deklaroval dekorátory a o zbytek se staral container. **FastAPI to deklaruje
> type hinty.** Napíšeš obyčejnou funkci, její parametry řeknou, co má přijít,
> a framework dodá parsování, validaci, chybovou odpověď i dokumentaci.
> Na live codingu se po tobě chce tenhle tvar: model → service → router →
> `Depends` → správné stavové kódy. Tahle lekce je ten tvar.

## Jak spouštět examples

```bash
cd py
uv run python lessons/F4-fastapi-basics/examples/01-routes-params.py
```

Examples nestartují server: appku postaví v souboru a requesty do ní pošlou přes
`TestClient` (≈ `httptest.NewRecorder()`). Opravdový server je
`uv run uvicorn main:app --reload`, s továrnou `uv run uvicorn --factory main:create_app`.

---

## 1. Co je FastAPI — dvě knihovny a lepidlo

- **Starlette**: ASGI toolkit. Routing, `Request` / `Response`, middleware, `TestClient`.
- **Pydantic**: data. Parsování, validace a serializace podle type hintů.
- **FastAPI**: lepidlo. Přečte signaturu tvé funkce, podle hintů vytáhne hodnoty
  z requestu, zvaliduje je, vyřeší `Depends` a z téhož vygeneruje OpenAPI.

**ASGI** je rozhraní mezi serverem a appkou, async nástupce WSGI: appka je
`async def app(scope, receive, send)`, server je **uvicorn** (≈ `http.ListenAndServe`).
Jeden proces = jeden event loop (F3); víc jader = víc procesů (`--workers`).

Do hovoru, kam FastAPI patří:

- **Flask**: WSGI mikroframework, request = vlákno workeru. Dá ti router a nic
  víc; validaci, DI a dokumentaci si doděláš knihovnami.
- **Django**: „batteries included": ORM, migrace, admin, auth. API se píše přes
  Django REST Framework. Skvělé na monolit nad relační DB, na malou službu moc.

| Úkol | Go `net/http` | NestJS | FastAPI |
|---|---|---|---|
| skupina rout | `mux`, prefix ručně | `@Controller('books')` | `APIRouter(prefix="/books")` |
| handler | `func(w, r)` | metoda s `@Get(':id')` | **path operation function** pod `@router.get("/{book_id}")` |
| path parametr | `r.PathValue` + `strconv.Atoi` | `@Param('id', ParseIntPipe)` | `book_id: int` |
| tělo + validace | `Decode(&req)` + ruční `if` | DTO třída + `ValidationPipe` | parametr typu `BaseModel` |
| odpověď | `json.NewEncoder(w).Encode(v)` | `return v` | `return v` |
| chyba → status | `http.Error(w, msg, 404)` | `throw new NotFoundException()` | `raise HTTPException(404, ...)` |
| závislosti | konstruktory v `main()` | providers + container + moduly | `Depends(get_x)`: funkce, **per request**, žádný container |
| výměna v testu | jiný struct do konstruktoru | `overrideProvider` | `app.dependency_overrides` |
| test | `httptest` | `createTestingModule` + supertest | `TestClient(app)` |

## 2. Path operations — parametry jsou type hinty

```python
app = FastAPI()

@app.get("/items/{item_id}")
async def get_item(item_id: int, q: str | None = None) -> dict[str, object]:
    return {"id": item_id, "q": q}          # dict → JSON, status 200
```

Dekorátor říká metodu a cestu, funkce je handler. **Odkud se který parametr
vezme, pozná FastAPI z hintu:**

| Parametr funkce | Kde ho FastAPI hledá |
|---|---|
| jméno je v cestě (`{item_id}`) | path |
| skalár (`int`, `str`, `bool`, `Literal`, enum), v cestě není | query |
| Pydantic model | JSON tělo |
| `Annotated[..., Query()]` / `Header()` / `Path()` / `Body()` | tam, kam ukážeš |
| `Annotated[X, Depends(...)]` | výsledek dependency (§5) |

```
GET /items/42   → 200 {"id":42,"q":null}
GET /items/abc  → 422 {"detail":[{"type":"int_parsing","loc":["path","item_id"],
                       "msg":"Input should be a valid integer, …","input":"abc"}]}
```

Handler se u `abc` vůbec nezavolal. 🧨 Srovnej s Track D: `@Param('id') id: number`
v Nestu **nic nekonvertoval**, anotace byla jen pro kompilátor a za běhu jsi měl
`"42"`. Tady hint opravdu platí. Interpret ho pořád ignoruje (F1); čte ho FastAPI
při registraci routy a za běhu podle něj validuje Pydantic.

```python
@app.get("/items")
async def list_items(
    q: str | None = None,                                  # volitelný: má default
    limit: Annotated[int, Query(ge=1, le=100)] = 20,       # omezení v Query(...), default za =
    sort: Literal["asc", "desc"] = "asc",                  # výčet bez enum třídy
    tag: Annotated[list[str] | None, Query()] = None,      # ?tag=a&tag=b → ["a", "b"]
    x_request_id: Annotated[str | None, Header()] = None,  # hlavička X-Request-Id
) -> dict[str, object]: ...
```

- **Default = volitelný, bez defaultu = povinný.** ⚠️ `q: str | None` bez `= None`
  je povinný: typ říká „smí být None", ne „smí chybět". (V TS to dělal `q?: string`.)
- ⚠️ `tag: list[str]` bez `Query()` hledá FastAPI v **těle**; `?tag=a` tiše ignoruje.
- ⚠️ **Pořadí rout**: zkouší se shora. `/users/me` pod `/users/{user_id}` nikdy
  nevyhraje a skončí na 422 (`"me"` není `int`). Statické cesty piš první.
- `bool` z query bere `true` / `1` / `yes` / `on`.
- Default status je **200 i u POST** (Nest dával 201). Viz §4.
- Ve starším kódu: `limit: int = Query(20, ge=1)` místo `Annotated`.

> Věta na pohovor: **„Ve FastAPI hint parametru určuje, odkud hodnota přijde, na
> co se převede a jak se zvaliduje. Špatný vstup skončí na 422 dřív, než se
> zavolá můj kód."**

## 3. Pydantic v2 — DTO třída a ValidationPipe v jednom

V Nestu byly tři kusy: DTO třída, dekorátory z `class-validator` a globální
`ValidationPipe`, na který se nesmělo zapomenout. Tady je to jedna třída a žádný
přepínač: stačí, že je parametr handleru typu `BaseModel`.

```python
type Name = Annotated[str, Field(min_length=1, max_length=100)]   # omezení jednou
type PriceCents = Annotated[int, Field(gt=0)]

class ProductCreate(BaseModel):
    model_config = ConfigDict(extra="forbid", str_strip_whitespace=True)

    sku: str = Field(pattern=r"^[A-Z]{3}-\d{3}$")
    name: Name
    price_cents: PriceCents
    tags: list[str] = []          # tady mutable default nevadí: Pydantic ho kopíruje

class ProductUpdate(BaseModel):   # žádný PartialType: pole opíšeš s `| None = None`
    model_config = ConfigDict(extra="forbid", str_strip_whitespace=True)

    name: Name | None = None
    price_cents: PriceCents | None = None
    tags: list[str] | None = None

class Product(BaseModel):         # výstup
    id: int
    sku: str
    name: str
    price_cents: int
    tags: list[str]
```

| Chci | Volám | Pozor |
|---|---|---|
| dict → model | `Product.model_validate(data)` | chyba = `ValidationError` se **všemi** chybami naráz |
| model → dict | `p.model_dump()` | `exclude_unset=True`, `exclude_none=True`, `exclude={"password"}` |
| model → JSON | `p.model_dump_json()` | |
| kopie se změnou | `p.model_copy(update={...})` | 🧨 **nevaliduje** |
| starší kód (Pydantic v1) | `.dict()`, `.parse_obj()`, `class Config:`, `@validator` | v2 je umí jen s deprecation warningem |

| `ConfigDict(...)` | Co dělá |
|---|---|
| `extra="forbid"` | neznámé pole → chyba (Nest `forbidNonWhitelisted`) |
| default `extra="ignore"` | neznámé pole tiše zahodí (Nest `whitelist`) |
| `str_strip_whitespace=True` | ořeže stringy **před** validací: `" a "` pak neprojde `min_length=2` |
| `frozen=True` | po vytvoření nejde měnit, je hashable |
| `from_attributes=True` | `model_validate(obj)` čte atributy objektu (ORM řádek → výstupní model) |
| `strict=True` | žádné konverze typů |

Vlastní pravidla:

```python
class Signup(BaseModel):
    email: str                    # EmailStr chce balík email-validator; jinak pattern / validátor
    password: str = Field(min_length=8)
    password_again: str

    @field_validator("email")
    @classmethod
    def normalize_email(cls, value: str) -> str:
        if "@" not in value:
            raise ValueError("must contain @")       # → chyba validace
        return value.lower()                          # validátor smí hodnotu i změnit

    @model_validator(mode="after")
    def passwords_match(self) -> Self:                # pravidlo přes víc polí
        if self.password != self.password_again:
            raise ValueError("passwords do not match")
        return self
```

### Lax mode 🧨 — `"123"` je taky int

Go `encoding/json` string do `int` pole nenacpe. Pydantic ve výchozím **lax mode** ano:

| Vstup pro pole `int` | lax (default) | strict |
|---|---|---|
| `"123"`, `" 12 "`, `"1_000"` | `123`, `12`, `1000` | ❌ |
| `123.0` | `123` | ❌ |
| `True` | `1` | ❌ |
| `123.5`, `"12a"`, `None` | ❌ | ❌ |

Opačně to neplatí: `1` do pole `str` neprojde ani v lax. Lax existuje, protože
path a query parametry jsou vždycky stringy. U JSON těla, kde na typu záleží,
zapni strict: `ConfigDict(strict=True)` pro celý model, `Field(strict=True)` pro
jedno pole.

### Tři modely: vstup, update, výstup

```python
@router.post("", status_code=201, response_model=UserOut)   # nebo návratový typ -> UserOut
async def create_user(data: UserCreate, service: ServiceDep) -> Any:
    return service.create(data)       # záznam i s password_hash; ven projde jen UserOut
```

`response_model` (nebo návratový typ) odpověď **filtruje**: co ve výstupním
modelu není, klient nedostane (example 02: `/leak` vs `/safe`). Vrátíš-li dict,
který na model nesedí, je to 500: chyba je tvoje, ne klientova.

> Věta na pohovor: **„Pydantic model je DTO i validační pipe v jednom. Default je
> lax mode, takže `"123"` projde jako `int`; kde to vadí, zapnu strict. Vstup
> a výstup mají vlastní modely, aby se ven nedostalo heslo."**

## 4. Stavové kódy a chyby

```python
@router.post("", status_code=status.HTTP_201_CREATED)
async def create_product(data: ProductCreate, service: ServiceDep) -> Product:
    return service.create(data)

@router.delete("/{product_id}", status_code=status.HTTP_204_NO_CONTENT)
async def delete_product(product_id: int, service: ServiceDep) -> None:
    service.remove(product_id)

raise HTTPException(status_code=404, detail=f"product {product_id} not found")
# → 404 {"detail":"product 42 not found"}
```

| Situace | Status | Tělo |
|---|---|---|
| handler vrátil hodnotu | 200, **i u POST** | hodnota jako JSON |
| `status_code=201` | 201 | hodnota jako JSON |
| `status_code=204` + `-> None` | 204 | prázdné |
| vstup neprošel validací | **422** | `{"detail":[{"type","loc","msg","input"}, …]}` |
| rozbitý JSON, chybějící tělo | 422 | `type` je `json_invalid` / `missing` |
| `HTTPException(409, "…")` | 409 | `{"detail":"…"}` (`detail` smí být i dict) |
| neznámá cesta / metoda | 404 / 405 | `{"detail":"Not Found"}` / `{"detail":"Method Not Allowed"}` |
| jiná výjimka (`KeyError`, i `ValidationError` z tvého kódu) | **500** | `Internal Server Error`, text bez detailu |

- **422, ne 400.** Nest s `class-validator` vracel 400, FastAPI vrací 422. `loc` říká
  kde (`["body","price_cents"]`, `["query","limit"]`), `type` je strojově čitelný kód.
  Chce-li zadání 400, přepíšeš handler pro `RequestValidationError` (F5).
- **204** s jiným návratovým typem než `None` spadne už při registraci routy:
  `AssertionError: Status code 204 must not have a response body`.
- Hlavička nebo status podle situace: parametr `response: Response` a v něm
  `response.headers["X-Total-Count"] = ...`; návratová hodnota se serializuje dál sama.
  Plná kontrola: `return JSONResponse(content=..., status_code=...)`, obejde ale `response_model`.
- Kde házet `HTTPException`? Pragmaticky rovnou ze service (na pohovoru OK).
  Čistě: service hází doménovou výjimku a exception handler ji přeloží na 404 (F5).

> Věta na pohovor: **„Validační chyba je ve FastAPI 422 se seznamem chyb
> v `detail`. Očekávané stavy hlásím `HTTPException`, cokoli neošetřeného je 500
> bez detailu."**

## 5. Dependency injection — `Depends`

**Analogie:** Nest container byla šatna, kde visí hotové kabáty (singletony) a ty
ukážeš lísteček. FastAPI šatnu nemá. `Depends(get_x)` je **recept**: při každém
requestu ho FastAPI uvaří (zavolá funkci), výsledek podá handleru a po requestu
ho zahodí. Co má vydržet déle, musíš pověsit sám.

```python
def get_service(request: Request) -> ProductService:
    service: ProductService = request.app.state.products     # app.state je netypovaný
    return service

type ServiceDep = Annotated[ProductService, Depends(get_service)]   # alias: píšeš jednou

@router.get("/{product_id}")
async def get_product(product_id: int, service: ServiceDep) -> Product:
    return service.find_one(product_id)
```

Ve starším kódu bez `Annotated`: `service: ProductService = Depends(get_service)`. Pravidla:

1. **Dependency je cokoli volatelného.** Funkce, nebo třída: `Annotated[Pagination, Depends()]`
   přečte signaturu `__init__` a pro každý request udělá novou instanci.
2. **Dependency si bere parametry stejně jako handler**: query, hlavičky, tělo
   i další `Depends`. Tím vzniká graf **sub-dependencies**, který FastAPI vyřeší sám.
3. **Cache na jeden request.** Potřebují-li tutéž dependency dva uzly grafu, zavolá
   se jednou. Další request ji volá znovu (example 03).
4. **Žádný container, moduly ani tokeny.** Klíčem je sama funkce. Abstrakce bez
   `@Inject(TOKEN)`: parametr otypuj `Protocol`em a getter vrátí, kterou implementaci chce.
5. 🧨 `Depends(ProductService)` = **nová instance na každý request**, tedy pokaždé
   prázdný dict. V Nestu byl singleton default, tady si ho musíš říct:

| Singleton | Životnost | Poznámka |
|---|---|---|
| `@lru_cache` na getteru `def get_settings()` | proces | v testu `cache_clear()` nebo override. ⚠️ jen na `def`: u `async def` zacachuje korutinu a druhý request je 500 |
| `app.state.x = X()` v `create_app()` + getter čte `request.app.state.x` | appka | nová appka = čistý stav; tvar pro drilly a exercise |
| lifespan, `Depends(get_pool, scope="lifespan")` | start → shutdown | pooly s úklidem (F5) |

### `yield` dependency — setup a teardown (≈ `defer`)

```python
def get_session() -> Iterator[Session]:
    session = SessionLocal()
    try:
        yield session          # ← tady běží handler
        session.commit()
    except Exception:
        session.rollback()
        raise                  # vždy pošli dál
    finally:
        session.close()
```

Go: `tx, _ := db.Begin(); defer tx.Rollback(); …; tx.Commit()`. Výjimka z handleru
(i `HTTPException`) přiletí do místa `yield`.

- ⚠️ Bez `try / finally` se úklid při chybě v handleru **nespustí**.
- ⚠️ Chybí `raise` v `except`? Ze 409 je 500.
- Víc `yield` dependencies se uklízí v opačném pořadí, jako `defer` (example 03).
- 🧨 Úklid běží ve výchozím stavu až **po odeslání odpovědi**. Když tam `commit()`
  selže, klient už má 201. Chceš úklid před odpovědí: `Depends(get_session, scope="function")`,
  nebo commituj explicitně v service.

### `dependency_overrides`

```python
app.dependency_overrides[get_service] = lambda: fake_service
```

Slovník *původní funkce → náhrada*. FastAPI se do něj dívá při každém requestu,
takže vyměníš libovolný uzel grafu bez mockování importů; po testu `.clear()`.
Drilly ho používají, do hloubky ho probere F6.

> Věta na pohovor: **„`Depends` je DI bez containeru: závislost je funkce, kterou
> FastAPI zavolá pro každý request. Singleton si dělám sám přes `app.state` nebo
> `lru_cache` a v testu uzel vyměním přes `dependency_overrides`."**

## 6. Struktura — router, továrna, vrstvy

```python
router = APIRouter(prefix="/products", tags=["products"])    # ≈ @Controller; tags = skupina v /docs
# @router.get("") → GET /products        @router.get("/{product_id}") → GET /products/42

def create_app() -> FastAPI:
    app = FastAPI(title="Products")
    app.state.products = ProductService()
    app.include_router(router)   # jde i include_router(router, prefix="/api/v1")
    return app
```

- ⚠️ `@router.get("/")` pod prefixem `/products` je cesta `/products/`. Na `/products`
  pak server odpoví 307 redirectem. Piš `""`.
- **Proč továrna:** každý test dostane čerstvou appku s čistým stavem. Modulové
  `app = FastAPI()` stačí, dokud appka žádný stav nemá.
- **Vrstvy:** route (HTTP: parametry, status, `Depends`) → service (pravidla, žádný
  `Request`) → repository (data, F6). V Go: handler → service → store.
- **Na 40 minut ploché soubory:** `schemas.py`, `service.py`, `main.py`. Větší projekt
  má balík na doménu (`products/router.py`, `service.py`, `schemas.py`), obdobu
  složky Nest modulu. To řekni, nestav to.

Pořadí psaní, které funguje pod tlakem: **modely** → **service** s dictem a chybami
→ getter + alias + **tenké routy** → `create_app()` → jeden test na happy path a 404.

## 7. `def` vs `async def` 🧨

`async def` handler běží **přímo na event loopu**, tedy na jednom vlákně společném
pro všechny requesty. `def` handler pustí FastAPI do **thread poolu** (40 vláken)
a loop zůstává volný. Example 04, pět souběžných requestů, každý 0,2 s práce:

| Handler | Celkem | Co se děje |
|---|---|---|
| `async def` + `time.sleep(0.2)` 🧨 | 1,03 s | loop stojí, requesty jdou za sebou; i cizí `/ping` čeká 1 s |
| `def` + `time.sleep(0.2)` | 0,2 s | pět vláken spí zároveň |
| `async def` + `await asyncio.sleep(0.2)` | 0,2 s | loop mezitím obsluhuje ostatní |
| `async def` + `await asyncio.to_thread(time.sleep, 0.2)` | 0,2 s | blokující kód odsunutý do vlákna |

| Handler dělá | Piš | Proč |
|---|---|---|
| jen paměť, výpočet v mikrosekundách | `async def` | nic neblokuje; jedno vlákno, žádný zámek |
| volá async knihovnu (`httpx2.AsyncClient`, async DB driver) | `async def` + `await` | čekání loop neblokuje |
| volá blokující knihovnu (sync DB driver, soubory, `time.sleep`) | `def` | thread pool, loop je volný |
| jedno blokující volání v jinak async handleru | `await asyncio.to_thread(fn, ...)` | do vlákna jde jen ten kousek |
| počítá na CPU desítky ms a víc | ani jedno | GIL: vlákna nepomůžou → procesy, fronta (F3) |

- Totéž platí pro dependencies: `def` dependency jde taky do thread poolu.
- `def` handlery běží **souběžně ve vláknech**, jako goroutiny handlerů v Go:
  sdílený dict potřebuje `threading.Lock` na každé check-then-act. V `async def`
  bez `await` mezi kontrolou a zápisem ti nikdo do stavu nevleze (F3).
- Thread pool má 40 vláken: 80 blokujících requestů jde ve dvou vlnách (0,43 s).
- Zapomenutý `await` (`return fetch()`) vrátí korutinu a skončí na 500. mypy to
  chytí, když má handler návratový typ.
- `time.sleep` v `async def` hlídá ruff (`ASYNC251`).

> Věta na pohovor: **„`async def` běží na event loopu, takže v něm nesmí být nic
> blokujícího. `def` FastAPI pustí do thread poolu. Blokující knihovna → `def`,
> async knihovna → `async def` s `await`."**

## 8. CRUD v paměti od začátku do konce

Modely jsou v §3, getter a alias v §5, továrna v §6. Zbývá service a routy.

```python
class ProductService:
    def __init__(self) -> None:
        self._items: dict[int, Product] = {}      # dict drží pořadí vložení
        self._next_id = 1

    def find_all(self, max_price_cents: int | None = None) -> list[Product]:
        items = list(self._items.values())
        if max_price_cents is None:               # ne `if not ...`: 0 je platný filtr
            return items
        return [p for p in items if p.price_cents <= max_price_cents]

    def find_one(self, product_id: int) -> Product:
        product = self._items.get(product_id)
        if product is None:
            raise HTTPException(status.HTTP_404_NOT_FOUND, f"product {product_id} not found")
        return product

    def create(self, data: ProductCreate) -> Product:
        if any(p.sku == data.sku for p in self._items.values()):
            raise HTTPException(status.HTTP_409_CONFLICT, f"sku {data.sku} already exists")
        product = Product(id=self._next_id, **data.model_dump())
        self._next_id += 1                        # ne len(...) + 1: po smazání by se id vrátilo
        self._items[product.id] = product
        return product

    def update(self, product_id: int, patch: ProductUpdate) -> Product:
        current = self.find_one(product_id)
        changes = patch.model_dump(exclude_unset=True)    # jen to, co klient poslal
        updated = current.model_copy(update=changes)
        self._items[product_id] = updated
        return updated

    def remove(self, product_id: int) -> None:
        self.find_one(product_id)                 # 404, když není
        del self._items[product_id]


type MaxPrice = Annotated[int | None, Query(ge=0)]

@router.get("")
async def list_products(service: ServiceDep, max_price_cents: MaxPrice = None) -> list[Product]:
    return service.find_all(max_price_cents)

@router.patch("/{product_id}")
async def update_product(product_id: int, patch: ProductUpdate, service: ServiceDep) -> Product:
    return service.update(product_id, patch)
```

Routy pro POST a DELETE jsou v §4, `GET /products/{product_id}` v §5. Co to vrací:

```
POST   /products    {"sku":"MUG-001","name":"Mug","price_cents":900}   → 201 {"id":1,"sku":"MUG-001","name":"Mug","price_cents":900,"tags":[]}
POST   /products    totéž znovu                                        → 409 {"detail":"sku MUG-001 already exists"}
POST   /products    {"sku":"PEN-002","name":"Pen","price_cents":"250"} → 201 … "price_cents":250   (lax mode)
GET    /products?max_price_cents=500                                   → 200 [{"id":2,"sku":"PEN-002", …}]
PATCH  /products/1  {"price_cents":750}                                → 200 {"id":1,"sku":"MUG-001","name":"Mug","price_cents":750,"tags":[]}
PATCH  /products/1  {"id":5}                                           → 422 extra_forbidden, loc ["body","id"]
DELETE /products/1                                                     → 204
GET    /products/1                                                     → 404 {"detail":"product 1 not found"}
GET    /products/abc                                                   → 422 int_parsing, loc ["path","product_id"]
```

- **PATCH stojí na `exclude_unset=True`.** Holé `model_dump()` vrátí i neposlaná
  pole jako `None` a přepíšeš jimi celý záznam.
- 🧨 `PATCH {"name": null}` s tímhle kódem projde: 200 a v úložišti je `name=None`.
  `exclude_unset` poslaný `null` nechá a `model_copy` nevaliduje. Rozhodni se
  a řekni to nahlas: `@model_validator`, který poslaný `null` odmítne (422),
  nebo `exclude_none=True`, který ho ignoruje.
- S opravdovou DB: unikátní index místo smyčky přes všechny záznamy, 409 z chyby
  constraintu, session z `yield` dependency.

## 9. `/docs` a OpenAPI zadarmo

Z hintů, modelů a `status_code` vygeneruje FastAPI OpenAPI 3.1: `/openapi.json`,
Swagger UI na **`/docs`**, ReDoc na `/redoc`. Na pohovoru spusť uvicorn a ukaž `/docs`:
interviewer vidí modely i chybové kódy a endpointy proklikáš místo psaní `curl`.

## 10. Shrnutí — pravidla do kapsy

1. Hint parametru = odkud hodnota přijde, převod a validace. Špatný vstup → **422**, handler se nezavolá.
2. Default = volitelný. `str | None` bez `= None` je povinný. Seznam z query chce `Query()`.
3. Statické cesty nad parametrické; pod prefixem `@router.get("")`, ne `"/"`.
4. Pydantic je lax: `"123"` → `123`. Na vstupní model `extra="forbid"`, kde záleží na typu, `strict`.
5. Tři modely: Create, Update (`| None = None`), Out. Ven jen přes `response_model` / návratový typ.
6. POST → `status_code=201`, DELETE → `204` + `-> None`. Očekávaná chyba = `HTTPException`, zbytek je 500.
7. `Depends` volá funkci **pro každý request**. Singleton = `app.state` nebo `lru_cache`.
8. `yield` dependency: `try` / `yield` / `except` + `raise` / `finally`. Úklid běží až po odeslání odpovědi.
9. Blokuje to? → `def`. Jinak `async def`. Nikdy blokující volání v `async def`.
10. PATCH = `model_dump(exclude_unset=True)`; `model_copy(update=…)` nevaliduje.
11. Stav do `create_app()`, ne do modulu: test dostane čistou appku.

## Kontrolní otázky

1. Routa je `async def get_item(item_id: int)` a přijde `GET /items/abc`. Jaký
   status a jaké tělo dostane klient a kdo to zařídil? Čím se to liší od
   `@Param('id') id: number` v Nestu?
2. Routa má `service: Annotated[BooksService, Depends(BooksService)]` a `GET /books`
   vrací prázdný seznam i hned po úspěšném `POST /books`. Proč? Uveď dvě opravy
   a řekni, kterou z nich snáz otestuješ.
3. V `async def` handleru voláš synchronní DB driver, dotaz trvá 200 ms. Co se
   stane při deseti souběžných requestech a proč? Jaké máš tři možnosti opravy?
