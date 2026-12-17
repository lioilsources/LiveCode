# F4 drills — FastAPI tvar do prstů

> Ne na pochopení, ale na **psaní**. Každý `drill.py` je prázdný (jen zadání
> v komentáři) a má test. Cíl: napsat routu, model, `Depends` a stavový kód
> **bez přemýšlení nad syntaxí**, aby na pohovoru zbyla hlava na doménu.

## Jak drilovat

1. Otevři `drill.py`. Je **prázdný** (jen zadání).
2. Napiš řešení bez koukání do LESSON.md a examples.
3. `uv run pytest lessons/F4-fastapi-basics/drills/01-route-basics`. Dokud chybí
   jména, která test importuje, hlásí pytest
   `ImportError: cannot import name 'app' from 'drill'`. To je záměr.
4. Po všech šesti obsah smaž a jeď znovu. Cíl: každý do 4 minut, třetí kolo naslepo.

```bash
cd py
uv run pytest lessons/F4-fastapi-basics/drills/02-service-di   # jeden
uv run pytest lessons/F4-fastapi-basics/drills                 # všechny
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | route-basics | `@app.get`, path parametr s hintem `int`, volitelný query, pořadí rout | `mux.HandleFunc("GET /items/{id}", h)` + `r.PathValue` + `strconv.Atoi` |
| 02 | service-di | service třída, `Depends(get_x)`, alias přes `Annotated`, `app.state`, override v testu | struct předaný handleru v `main()` |
| 03 | params-validation | `Query(ge=, le=, min_length=)`, defaulty, `Literal`, seznam z query | `r.URL.Query().Get(...)` + ruční `if` na každý parametr |
| 04 | pydantic-model | `BaseModel`, `Field`, `ConfigDict(extra="forbid", str_strip_whitespace=True)`, `response_model` | struct s `json` tagy + `DisallowUnknownFields` + ruční validace |
| 05 | status-errors | `status_code=201` / `204`, `HTTPException(404 / 409)` | `http.Error(w, msg, 404)`, `w.WriteHeader(204)` |
| 06 | yield-dependency | generátor: `try` / `yield` / `except` + `raise` / `finally` | `defer tx.Rollback()` + `tx.Commit()` |

## Proč někde `app` a jinde `create_app()`

Drilly 01, 03 a 04 nemají stav. Exportují modulové `app = FastAPI()` a test si
nad ním drží jednoho klienta.

Drilly 02, 05 a 06 stav mají (počítadlo, poznámky, spojení). Modul se za běh
pytestu importuje **jednou**, takže modulový slovník by si data nesl z testu do
testu: první test založí poznámku `hello`, druhý na ní dostane 409 a ty hledáš
chybu, která v tvém kódu není. Proto tyhle drilly exportují továrnu
`create_app()` a fixture ji volá pro každý test znovu. Stav žije v `app.state`
nebo v lokální proměnné továrny, nikdy v modulu.

Go obdoba: `newServer()` v každém testu místo globálního `var store = map[string]Note{}`.

## 6 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```python
# 1) Routa: parametry jsou type hinty
@app.get("/items/{item_id}")
async def get_item(item_id: int, q: str | None = None) -> dict[str, object]:
    return {"id": item_id, "q": q}

# 2) Service přes Depends: getter + alias + routa
def get_service(request: Request) -> XService:
    service: XService = request.app.state.xs      # app.state je netypovaný (Any)
    return service

type XServiceDep = Annotated[XService, Depends(get_service)]

@router.get("/{x_id}")
async def get_x(x_id: int, xs: XServiceDep) -> X:
    return xs.find_one(x_id)

# 3) Query s omezením, defaultem a výčtem
limit: Annotated[int, Query(ge=1, le=100)] = 20
sort: Literal["asc", "desc"] = "asc"
tag: Annotated[list[str] | None, Query()] = None

# 4) Modely: vstup (přísný) a výstup (bez tajností)
class XCreate(BaseModel):
    model_config = ConfigDict(extra="forbid", str_strip_whitespace=True)
    name: str = Field(min_length=1, max_length=100)
    qty: int | None = Field(default=None, ge=0)

@router.post("", status_code=201, response_model=XOut)

# 5) Chyba a 204
if item is None:
    raise HTTPException(status_code=404, detail=f"x {x_id} not found")

@router.delete("/{x_id}", status_code=204)
async def delete_x(x_id: int, xs: XServiceDep) -> None:
    xs.remove(x_id)

# 6) yield dependency: úspěch → commit, výjimka → rollback + raise, vždy → close
def get_conn() -> Iterator[Connection]:
    conn = connect()
    try:
        yield conn
        conn.commit()
    except Exception:
        conn.rollback()
        raise
    finally:
        conn.close()
```

Testy v drillech jsou zároveň vzor testu přes `TestClient` (fixture s čerstvou
appkou, `dependency_overrides`, fake místo mocku). V F6 je budeš psát sám.
