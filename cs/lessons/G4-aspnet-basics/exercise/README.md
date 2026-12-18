# G4 exercise — Books API (kompletní CRUD)

**Časový limit: 40 minut** · nejpravděpodobnější tvar live codingu v C#.

Kostra jsou tři ploché soubory. Zkompiluje se, ale skupina `/books` je prázdná
a service hází `NotImplementedException("TODO")`, takže testy padají na `404`
a na `TODO`.

| Soubor | Co v něm bude |
|---|---|
| `Books.cs` | recordy `BookCreate`, `BookUpdate` (doplníš validaci), `Book` (výstup, hotový) |
| `BooksService.cs` | `BooksService`: úložiště v paměti a pravidla (nenalezeno, 409, partial update) |
| `App.cs` | `App.Build` (služby) a endpoint modul `MapBooks` |

```bash
cd cs
dotnet test lessons/G4-aspnet-basics/exercise
```

## Zadání

`Book = {id, title, author, isbn, year, tags}`, ukládej do paměti.

| Endpoint | Úspěch | Chyby |
|---|---|---|
| `POST /books` | `201` + `Location: /books/{id}` + kniha, `id` od 1 (auto-increment, **nerecykluje se**), `tags` default `[]` | `400` validace, `409` ISBN už existuje |
| `GET /books?author=` | `200` seznam v pořadí vložení; `author` volitelný, porovnání **case-insensitive** (celé jméno) | |
| `GET /books/{id}` | `200` kniha | `404` id není číslo (route constraint), `404` ProblemDetails s `"detail": "book 99 not found"` |
| `PATCH /books/{id}` | `200` aktualizovaná kniha, mění **jen poslaná pole** | `400` validace nebo pole navíc (včetně `id`), `404`, `409` ISBN patří **jiné** knize |
| `DELETE /books/{id}` | `204` bez těla | `404` |

Chyby `404` a `409` vracej jako ProblemDetails (`TypedResults.Problem(detail, statusCode: …)`).

Validace `BookCreate`:

- `title`: povinný, 1–200 znaků
- `author`: povinný, 1–100 znaků
- `isbn`: povinný, přesně 13 číslic
- `year`: celé číslo 1450–2100. String `"1965"` je chyba: webový default
  System.Text.Json ho převede na číslo, takže to chce `JsonNumberHandling.Strict`.
- `tags`: volitelný seznam stringů
- neznámé pole je chyba

`BookUpdate`: stejná pravidla, všechna pole volitelná (`null` = neposláno).
Explicitní `null` (`{"title": null}`) nesmí knihu rozbít: buď ho ignoruj, nebo
odmítni (`400`). Řekni nahlas, co sis vybral a proč.

Zapojení:

- `App.Build` zaregistruje **jednu** `BooksService` na appku. Test volá `App.Build`
  pro každý test znovu a čeká prázdnou knihovnu.
- `configure?.Invoke(builder)` zůstává **za** tvými registracemi: test přes něj
  podstrčí vlastní `BooksService` a poslední registrace vyhrává.
- `BooksService` funguje i bez HTTP (`new BooksService().Create(new BookCreate(...))`).
  Nenalezeno hlásí `null` / `false`, konflikt výjimkou `IsbnConflictException`.

## Co interviewer sleduje

- Endpointy jsou tenké: parametry, služba, `TypedResults`. Pravidla (nenalezeno,
  409, partial update) jsou v **service**, protože tu otestuješ bez HTTP.
- `AddSingleton<BooksService>()`. `AddScoped` = nová prázdná knihovna v každém
  requestu (dvojče FastAPI `Depends(BooksService)`).
- Recordy jsou **public**. Interní typ `AddValidation()` tiše přeskočí a projde cokoli.
- `[JsonUnmappedMemberHandling(Disallow)]`. Bez něj pole navíc tiše zmizí
  a `PATCH {"id": 5}` projde jako prázdná změna.
- `{id:int}` v routě: `/books/abc` je 404 a handler se nezavolá.
- `Results<Ok<Book>, ProblemHttpResult>` místo `IResult`: kompilátor hlídá, co
  endpoint smí vrátit, a OpenAPI to vidí.
- **Zámek.** Requesty běží souběžně na thread poolu (žádný event loop jako ve
  FastAPI), takže `Dictionary` a kontrola ISBN + zápis potřebují `lock`.
  Testy posílají 20 stejných POSTů naráz a čekají právě jeden `201`.
- Id z počítadla, ne z `Count + 1`. Seznam řaď podle id: `Dictionary` pořadí negarantuje.
- Co bys změnil s opravdovou DB? EF Core `DbContext` jako **scoped** služba,
  unikátní index na ISBN místo smyčky, `409` z `DbUpdateException`, `async`
  handlery s `CancellationToken`. Řekni to nahlas, i když to nepíšeš.

Vzorové řešení: `solution/` (stejné testy). **Dívej se až po pokusu.**

```bash
dotnet test lessons/G4-aspnet-basics/exercise/solution
```
