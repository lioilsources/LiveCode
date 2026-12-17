# Task 01 — Todo CRUD ve FastAPI od nuly

**Časový limit: 40 minut** · FastAPI · vzor: router → service → Pydantic modely + validace → testy přes `TestClient`

Tohle je **nejpravděpodobnější** zadání na Python live codingu: „postav malé
REST API". Nejde o algoritmus, jde o to, jestli FastAPI máš v prstech a jestli
myslíš na stavové kódy, validaci a hraniční případy.

## Zadání

Postav resource `/todos` s in-memory úložištěm (žádná DB).

```python
class Todo(BaseModel):
    id: UUID                  # uuid4()
    title: str                # po ořezu mezer 1–200 znaků, povinný
    description: str | None   # max 1000 znaků, default None
    done: bool                # default False
    created_at: datetime      # UTC s časovou zónou
    updated_at: datetime
```

| Metoda | Cesta | Úspěch | Chyby |
|---|---|---|---|
| `POST` | `/todos` | **201** + todo | 422 nevalidní body / neznámé pole |
| `GET` | `/todos?done=true&limit=2&offset=4` | 200 + pole v pořadí vytvoření; nejdřív filtr, pak stránka | 422 nevalidní query |
| `GET` | `/todos/{todo_id}` | 200 + todo | 422 id není UUID, 404 neexistuje |
| `PATCH` | `/todos/{todo_id}` | 200 + todo, mění **jen poslaná pole** | 422, 404 |
| `DELETE` | `/todos/{todo_id}` | **204** prázdné tělo | 422, 404 |

- `limit` 1–100 (default 50), `offset` ≥ 0 (default 0), `done` volitelný filtr.
- `PATCH`: `{"description": null}` popis **smaže**; `null` u `title` nebo `done` → 422.
  Neznámé pole (i `id`, `created_at`) → 422.
- Stav patří **instanci aplikace**: `create_app()` vrací pokaždé aplikaci
  s prázdným úložištěm.

Soubory: `schemas.py`, `service.py`, `routes.py`, doplň `main.py`. Kostra dává
jen rozvržení a signatury. Test importuje jen `create_app` — vnitřní strukturu
máš volnou.

```bash
uv run pytest tasks/01-todo-crud             # tvoje řešení
uv run pytest tasks/01-todo-crud/solution    # referenční
uv run uvicorn --app-dir tasks/01-todo-crud --factory main:create_app --reload   # ručně: localhost:8000/docs
```

## Co interviewer sleduje

- Postup: **nejdřív nahlas** zopakuješ endpointy a kódy, pak kostra, pak happy path.
- Vrstvy: handler je tenký (HTTP), logika v service. Service vyhazuje doménovou
  chybu (`TodoNotFound`), na 404 ji přeloží exception handler — service o HTTP neví.
- DI přes `Depends`: service přijde jako parametr handleru, ne jako globální proměnná.
  V testu díky tomu každá aplikace začíná čistá.
- Validace na hranici: Pydantic modely (`TodoCreate`, `TodoUpdate`), ne ruční `if`
  v handleru. Type hint sám nic nevaliduje, `BaseModel` ano.
- Správné kódy: 201 vs 200, 204 bez těla, 404 vs **422** (FastAPI nevrací 400 jako Nest).
- `PATCH` přes `exclude_unset` a umíš říct, proč ne `exclude_none`.
- `async def` vs `def` handler: kdy který a co se stane s blokujícím voláním v `async def`.
- Řekneš, co bys udělal jinak v produkci (DB + repository, entita ≠ response model,
  odpověď seznamu s `total`, optimistic locking přes `updated_at`/version, striktní
  typy místo lax módu: `"yes"` dnes projde jako `done=true`).

<details>
<summary>Hint 1 — modely a validace</summary>

```python
Title = Annotated[str, StringConstraints(strip_whitespace=True, min_length=1, max_length=200)]

class TodoCreate(BaseModel):
    model_config = ConfigDict(extra="forbid")   # neznámé pole → 422; default je tiše zahodit
    title: Title
```

Ořez proběhne **před** kontrolou délky, takže `"   "` neprojde. Query parametry:
`limit: Annotated[int, Query(ge=1, le=100)] = 50`. `todo_id: UUID` v signatuře
handleru dá 422 na ne-UUID zadarmo.
</details>

<details>
<summary>Hint 2 — service jako dependency, stav per aplikace</summary>

V `create_app()` ulož `app.state.todo_service = TodoService()` a dependency ji
jen vytáhne:

```python
def get_todo_service(request: Request) -> TodoService:
    service: TodoService = request.app.state.todo_service
    return service

TodoServiceDep = Annotated[TodoService, Depends(get_todo_service)]
```

⚠️ Úložiště jako globální `todos = {}` v modulu sdílí všechny aplikace i testy.
Zakládáš-li ho v `lifespan`, proběhne v testu jen s `with TestClient(app)`.
</details>

<details>
<summary>Hint 3 — PATCH a status kódy</summary>

`patch.model_dump(exclude_unset=True)` vrátí jen pole, která klient poslal;
`todo.model_copy(update=changes)` z nich udělá nový záznam. `exclude_none` by
zahodilo i `{"description": null}` a popis by nešel smazat.

Aby `{"title": null}` neprošlo, přidej do `TodoUpdate`
`@field_validator("title", "done")`, který `None` odmítne. Validátor běží jen
pro poslaná pole, vynechaná projdou.

`status_code=status.HTTP_201_CREATED` u POST, `HTTP_204_NO_CONTENT` u DELETE
(handler vrací `None`). 404: `@app.exception_handler(TodoNotFound)` vrací
`JSONResponse(status_code=404, content={"detail": str(exc)})`.
</details>

<details>
<summary>Hint 4 — čas</summary>

`datetime.now(UTC)`, ne `datetime.utcnow()`: to druhé vrací čas **bez** zóny
(a od 3.12 je deprecated). Pydantic aware `datetime` serializuje jako ISO 8601
se `Z`.
</details>
