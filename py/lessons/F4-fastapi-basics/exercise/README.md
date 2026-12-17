# F4 exercise — Books API (kompletní CRUD)

**Časový limit: 40 minut** · nejpravděpodobnější tvar live codingu v Pythonu.

Kostra jsou tři ploché soubory. Naimportuje se, ale routy chybí a service hází
`NotImplementedError("TODO")`, takže testy padají na `404` a na `TODO`.

| Soubor | Co v něm bude |
|---|---|
| `schemas.py` | Pydantic modely: `BookCreate`, `BookUpdate`, `Book` (výstup, hotový) |
| `service.py` | `BooksService`: úložiště v paměti a pravidla (404, 409, partial update) |
| `main.py` | `router` s path operations, `get_service`, `create_app()` |

```bash
cd py
uv run pytest lessons/F4-fastapi-basics/exercise
```

## Zadání

`Book = {id, title, author, isbn, year, tags}`, ukládej do paměti.

| Endpoint | Úspěch | Chyby |
|---|---|---|
| `POST /books` | `201` + kniha, `id` od 1 (auto-increment, **nerecykluje se**), `tags` default `[]` | `422` validace, `409` ISBN už existuje |
| `GET /books?author=` | `200` seznam v pořadí vložení; `author` volitelný, porovnání **case-insensitive** (celé jméno) | |
| `GET /books/{book_id}` | `200` kniha | `422` id není číslo, `404` `{"detail": "book 99 not found"}` |
| `PATCH /books/{book_id}` | `200` aktualizovaná kniha, mění **jen poslaná pole** | `422` validace nebo pole navíc (včetně `id`), `404`, `409` ISBN patří **jiné** knize |
| `DELETE /books/{book_id}` | `204` bez těla | `404` |

Validace `BookCreate`:

- `title`: 1–200 znaků
- `author`: 1–100 znaků
- `isbn`: přesně 13 číslic (`^\d{13}$`)
- `year`: celé číslo 1450–2100. String `"1965"` je chyba: lax mode by ho
  převedl, takže tohle pole potřebuje `strict`.
- `tags`: volitelný seznam stringů
- neznámé pole je chyba

`BookUpdate`: stejná pravidla, všechna pole volitelná. Explicitní `null`
(`{"title": null}`) nesmí knihu rozbít. Buď ho odmítni (`422`), nebo ignoruj;
řekni nahlas, co sis vybral a proč.

Zapojení:

- `create_app()` vytvoří **jednu** `BooksService` na appku a uloží ji do
  `app.state`. Test volá `create_app()` pro každý test znovu a čeká prázdnou knihovnu.
- Routy dostanou service přes `Depends(get_service)`. Test si `get_service`
  přepíše přes `app.dependency_overrides`.
- `BooksService` musí fungovat i bez HTTP (`BooksService().create(BookCreate(...))`).
  Chybu 404 hlásí výjimkou se zprávou `book <id> not found`: buď rovnou
  `HTTPException`, nebo vlastní doménovou výjimkou, kterou routa přeloží.

## Co interviewer sleduje

- Routy jsou tenké: parametry, `Depends`, stavový kód. Pravidla (404, 409,
  partial update) jsou v **service**, protože tu otestuješ bez HTTP.
- Tři modely: vstup, update, výstup. Pydantic nemá `PartialType`; omezení si
  pojmenuj (`type Title = Annotated[str, Field(...)]`) a použij v obou.
- `extra="forbid"`. Bez něj pole navíc tiše zmizí a `PATCH {"id": 5}` projde
  jako prázdná změna.
- `model_dump(exclude_unset=True)` v PATCH. Bez něj přepíšeš neposlaná pole na `None`.
- `status_code=201` u POST (default je 200) a `204` u DELETE s návratovým typem `None`.
- `book_id: int` v signatuře stačí: žádný `ParseIntPipe`, žádné `strconv.Atoi`.
- PATCH s vlastním ISBN není konflikt (`except_id`).
- Id z počítadla, ne z `len(...) + 1`.
- Co bys změnil s opravdovou DB? Unikátní index místo smyčky, `409` z chyby
  constraintu, session přes `yield` dependency, `def` handlery pro sync driver
  nebo async driver s `await`. Řekni to nahlas, i když to nepíšeš.
- Je to thread-safe? `async def` handlery běží na jednom vlákně a mezi kontrolou
  ISBN a zápisem není žádný `await`, takže ano. S `def` handlery (thread pool)
  bys potřeboval `threading.Lock`.

Vzorové řešení: `solution/` (stejné testy, zelené). **Dívej se až po pokusu.**

```bash
uv run pytest lessons/F4-fastapi-basics/exercise/solution
```
