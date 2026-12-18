# Task 01 — Todo CRUD v ASP.NET Core minimal API od nuly

**Časový limit: 40 minut** · ASP.NET Core 10 · vzor: endpointy → service → DTO s validací → testy na TestServeru

Tohle je **nejpravděpodobnější** zadání na C# live codingu: „postav malé REST
API". Nejde o algoritmus, jde o to, jestli máš minimal API v prstech, víš, jaký
lifetime dát službě, a myslíš na stavové kódy, validaci a hraniční případy.

## Zadání

Postav resource `/todos` s in-memory úložištěm (žádná DB).

```csharp
public sealed record Todo(Guid Id, string Title, string? Description, bool Done,
                          DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);   // hotové
```

| Metoda | Cesta | Úspěch | Chyby |
|---|---|---|---|
| `POST` | `/todos` | **201** + `Location: /todos/{id}` + todo | 400 nevalidní / nečitelné tělo, neznámé pole |
| `GET` | `/todos?done=true&limit=2&offset=4` | 200 + pole v pořadí vytvoření; nejdřív filtr, pak stránka | 400 nevalidní query |
| `GET` | `/todos/{id}` | 200 + todo | 404 neexistuje **i** id není GUID |
| `PATCH` | `/todos/{id}` | 200 + todo, mění **jen poslaná pole** | 400, 404 |
| `DELETE` | `/todos/{id}` | **204** prázdné tělo | 404 |

- `Title` povinný, ne prázdný ani jen z mezer, max 200 znaků, ukládá se oříznutý
  (`Trim()`). `Description` volitelný, max 1000. `Done` default `false`.
- Neznámé pole v těle (i `id`, `createdAt`) → 400. Špatný typ (`"done": "yes"`) → 400.
- `limit` 1–100 (default 50), `offset` ≥ 0 (default 0), `done` volitelný filtr.
- `PATCH`: pole s `null` nebo chybějící se **nemění**. Poslaný `title` platí stejná
  pravidla jako u POST. `updatedAt` se posune, `createdAt` ne.
- **Všechny** chyby (400, 404) vrací `application/problem+json`.
- Čas jen z `TimeProvider` v DI (test ho přebije `FakeTimeProvider`em). JSON ven v camelCase.
- Stav patří **instanci aplikace**: každé `App.Build()` začíná s prázdným úložištěm.
  Requesty běží souběžně — úložiště musí vydržet 100 paralelních POSTů.
- Pořadí vytvoření platí i po smazání: vytvoř a, b, c, smaž b, vytvoř d → `[a, c, d]`.

Soubory: `Todo.cs` (doplň `TodoCreate`, `TodoUpdate`), `TodoService.cs`, `App.cs`.
Test volá jen `App.Build(...)` a HTTP — vnitřní strukturu máš volnou.

```bash
dotnet test tasks/01-todo-crud                                       # tvoje řešení
dotnet test tasks/01-todo-crud/solution                              # referenční
dotnet test tasks/01-todo-crud -- --filter "FullyQualifiedName~Patch"   # jen testy s „Patch" v názvu
```

## Co interviewer sleduje

- Postup: **nejdřív nahlas** zopakuješ endpointy a kódy, pak kostra, pak happy path.
- Vrstvy: handler je tenký (binding + HTTP kód), logika v service. Service o HTTP
  neví: vrací `Todo?` / `bool`, na 404 to překládá handler. (Doménové výjimky
  + `IExceptionHandler` jsou druhá cesta — úloha 08.)
- **DI lifetime**: `AddSingleton<TodoService>()`. `AddScoped` = nová instance na
  každý request → co POST uloží, GET nevidí. Umíš říct, kdy scoped (DbContext)
  a proč singleton nesmí záviset na scoped službě (captive dependency).
- Singleton obsluhuje requesty **souběžně z thread poolu** — žádný event loop jako
  v Node/asyncio. `lock` kolem úložiště, nebo `ConcurrentDictionary`.
- 🧨 `Dictionary` **neslibuje pořadí**: po `Remove` se uvolněný slot použije
  znovu a nový záznam se ve výčtu objeví uprostřed. Pořadí vložení drží
  `OrderedDictionary<TKey, TValue>` (.NET 9) nebo `List` vedle slovníku.
- Validace na hranici: `builder.Services.AddValidation()` (.NET 10) + DataAnnotations
  (`[Required]`, `[StringLength]`, `[Range]` i na query parametrech) → 400
  ProblemDetails s `errors` podle pole. `[Required]` na stringu odmítne i `""` a `"   "`.
  Pravidlo, které atribut neumí → `IValidatableObject`.
- 🧨 Validační source generator vidí jen **public** typy. `internal record TodoCreate`
  se zkompiluje, ale nevaliduje se nic a projde i prázdný title.
- 🧨 System.Text.Json neznámá pole **tiše zahodí** →
  `[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]`. Nečitelný JSON
  a špatný typ = 400 s **prázdným** tělem; v ProblemDetails ho zabalí až
  `app.UseStatusCodePages()` (+ `AddProblemDetails()`).
- 400 vs 404 vs 422: ASP.NET dává na validaci **400** (FastAPI 422, Nest 400).
  Route constraint `{id:guid}` → ne-GUID je 404 (route nesedí); bez constraintu
  s parametrem `Guid id` by to byla 400.
- `TypedResults` + `Results<Ok<Todo>, NotFound>`: typově bezpečné, testovatelné,
  OpenAPI z nich ví všechny kódy. `Results.Ok(...)` (bez `Typed`) vrací jen `IResult`.
- 🧨 PATCH a `null`: s `record TodoUpdate(string? Title, ...)` nerozlišíš „pole
  chybí" od `"description": null`, takže popis přes PATCH smazat nejde. Proto
  zadání říká „null = neměnit". Umíš říct řešení: `JsonElement`/`JsonObject`
  a ruční merge, nebo JSON Merge Patch (RFC 7396) / JSON Patch.
- Řekneš, co bys udělal jinak v produkci (EF Core + repository, entita ≠ response
  DTO, `total` u seznamu, optimistic concurrency přes `ETag`/rowversion, controllers
  ve větším týmu). Starší kód: `Startup.cs`, controllers, `[ApiController]` vrací
  400 sám, FluentValidation.

> Věta na pohovor: **„Handler jen binduje a mapuje na HTTP kódy, logika je v singleton service se zámkem, validaci dělá `AddValidation` z DataAnnotations na public DTO a chyby jdou ven jako ProblemDetails."**

<details>
<summary>Hint 1 — App.Build</summary>

```csharp
var builder = WebApplication.CreateBuilder();
builder.Services.AddValidation();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TodoService>();
configure?.Invoke(builder);          // až po výchozích registracích → test je přebije

var app = builder.Build();
app.UseStatusCodePages();            // prázdné 400/404 → ProblemDetails

var todos = app.MapGroup("/todos");
todos.MapPost("/", Create);
todos.MapGet("/{id:guid}", GetById);
// …
return app;
```

Handlery jako `static` metody s explicitním návratovým typem; service přijde
parametrem z DI (≈ FastAPI `Depends`, Nest konstruktor).
</details>

<details>
<summary>Hint 2 — DTO s validací</summary>

```csharp
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TodoCreate(
    [Required, StringLength(200)] string Title,
    [StringLength(1000)] string? Description,
    bool Done = false);
```

U `TodoUpdate` všechna pole nullable a `IValidatableObject.Validate`, který vrátí
`ValidationResult` pro poslaný, ale prázdný `Title`. Query:
`[Range(1, 100)] int limit = 50` přímo v parametrech handleru.
</details>

<details>
<summary>Hint 3 — service</summary>

```csharp
public sealed class TodoService(TimeProvider time)
{
    readonly OrderedDictionary<Guid, Todo> _todos = [];
    readonly Lock _lock = new();
```

`List`: `Where` → `Skip(offset)` → `Take(limit)` → **`ToList()` uvnitř `lock`**
(LINQ je líný; bez materializace by se kolekce četla až při serializaci, mimo zámek).
`Update`: `current with { Title = patch.Title?.Trim() ?? current.Title, ... }`.
</details>

<details>
<summary>Hint 4 — výsledky</summary>

```csharp
static Created<Todo> Create(TodoCreate body, TodoService service)
{
    var todo = service.Create(body);
    return TypedResults.Created($"/todos/{todo.Id}", todo);
}

static Results<Ok<Todo>, NotFound> GetById(Guid id, TodoService service) =>
    service.Get(id) is { } todo ? TypedResults.Ok(todo) : TypedResults.NotFound();
```
</details>
