# Drills — testy a datová vrstva do prstů

> Nejsou na pochopení, ale na **psaní**. Každý `drill.py` je prázdný (jen zadání
> v komentáři), píše se z prázdné stránky a má test. Cíl: napsat stránkování,
> query model, repozitář za `Protocol`em a testovatelnou appku **bez přemýšlení
> nad syntaxí**. V posledním drillu se role otočí: kód dostaneš a testy píšeš ty.

## Jak drilovat

1. Otevři `drill.py` — je prázdný. Napiš řešení **bez koukání** do LESSON.md.
2. `uv run pytest lessons/F6-testing-data/drills/0N-…` — dokud v souboru nic
   není, hlásí pytest `ImportError: cannot import name 'Page' from 'drill'`. To je záměr.
3. Zelená → další drill.
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 5 minut, třetí kolo naslepo.

```bash
uv run pytest lessons/F6-testing-data/drills/03-repository   # jeden
uv run pytest lessons/F6-testing-data/drills                 # všechny
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | `paginate` | `class Page[T]`, slice `items[start : start + size]`, strop `-(-total // size)` | generická funkce nad slice, meze hlídáš ručně |
| 02 | `query-model` | `Field(ge=1, le=100)`, `Literal[...]`, `extra="forbid"`, `Annotated[ListQuery, Query()]` | `r.URL.Query()` + `strconv.Atoi` + ruční validace |
| 03 | `repository` | `class X(Protocol)`, stav v `__init__`, `dict.get`, `sorted(key=…)` | `type UserRepo interface` + struct s `map[int]User` |
| 04 | `service-errors` | port v konstruktoru, `if user is None: raise …`, `await` před každým voláním | `NewService(repo Repo)`, sentinel chyby + `errors.Is` |
| 05 | `api-test-override` | `create_app()`, `app.state.repo`, `Depends(get_repo)`, `dependency_overrides` | handler struct s polem typu interface, test mu dá fake |
| 06 | `write-the-tests` | `assert` na každé pravidlo, okraje, `pytest.raises` na chybovou větev | table-driven test; kontrola, že test umí spadnout |

Drill 06 nemá „správný výstup", ale porotu: test pustí tvoje kontroly na dvě
správné implementace (musí projít) a na deset rozbitých (každou musíš chytit).
U každé přeživší ti řekne, které pravidlo jsi nepokryl.

## 6 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```python
# 1) stránka ze sekvence — slice za koncem nehází, strop bez floatů
start = (page - 1) * size
chunk = list(items[start : start + size])
pages = -(-total // size)

# 2) query model — meze, whitelist, žádné neznámé parametry
class ListQuery(BaseModel):
    model_config = ConfigDict(extra="forbid")

    page: int = Field(default=1, ge=1)
    size: int = Field(default=20, ge=1, le=100)
    sort: Literal["name", "-name"] = "name"

@app.get("/items")
def list_items(query: Annotated[ListQuery, Query()]) -> ListQuery:
    return query

# 3) port + in-memory implementace — stav na instanci, ne na třídě
class UserRepository(Protocol):
    def get(self, user_id: int) -> User | None: ...

class InMemoryUserRepository:
    def __init__(self) -> None:
        self._users: dict[int, User] = {}

    def get(self, user_id: int) -> User | None:
        return self._users.get(user_id)

# 4) service — None z repozitáře → doménová chyba, žádná HTTPException
async def get(self, user_id: int) -> User:
    user = await self._repo.get(user_id)
    if user is None:
        raise UserNotFoundError(f"user {user_id} not found")
    return user

# 5) repozitář jako dependency + výměna v testu
def get_repo(request: Request) -> NotesRepository:
    repo: NotesRepository = request.app.state.repo
    return repo

app.dependency_overrides[get_repo] = lambda: fake    # v testu; po něm .clear()

# 6) test — hodnota, okraj, chybová větev
assert slugify("Hello, World!") == "hello-world"
assert slugify("  padded") == "padded"
with pytest.raises(ValueError):
    slugify("!!!")
```
