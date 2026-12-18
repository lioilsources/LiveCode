# G4 — ASP.NET Core základy: minimal API, binding, validace, DI, CRUD

> V Go si handler napíšeš celý sám: `r.PathValue("id")`, `strconv.Atoi`,
> `Decode(&req)`, `if` na každé pole, `w.WriteHeader`. V Nestu jsi totéž
> deklaroval dekorátory, ve FastAPI type hinty. **V ASP.NET Core to deklaruje
> signatura lambdy.** `app.MapGet("/books/{id:int}", (int id, BooksService s) => …)`:
> jméno a typ parametru řeknou, odkud hodnota přijde, DI kontejner dodá službu
> a návratový typ určí status. Na live codingu se po tobě chce tenhle tvar:
> DTO s validací → service se správným lifetimem → endpointy → `TypedResults` →
> test přes TestServer. Tahle lekce je ten tvar.

## Jak spouštět examples

```bash
cd cs
dotnet run lessons/G4-aspnet-basics/examples/01-routes-and-binding.cs
```

Examples nestartují server: appku postaví v souboru s `builder.WebHost.UseTestServer()`
a requesty do ní pošlou přes `app.GetTestClient()` (≈ `httptest.NewServer`, jen
bez socketu). Opravdový server je `dotnet run` nad projektem s `app.Run()`: Kestrel
poslouchá na portu z konfigurace.

---

## 1. Co je ASP.NET Core — pět kusů v jednom procesu

- **Kestrel**: HTTP server v procesu (≈ `http.Server`). Žádný uvicorn ani nginx
  nutně před ním; v produkci často stejně za reverse proxy.
- **Middleware pipeline**: řetěz `app.Use…`, každý článek zavolá `next()` (≈ Go
  `func(next http.Handler) http.Handler`). Pořadí registrace = pořadí průchodu (G5).
- **Endpoint routing**: `app.MapGet(...)` zaregistruje endpoint; routing middleware
  podle URL vybere ten nejkonkrétnější a na konci pipeline ho zavolá.
- **DI kontejner**: vestavěný `IServiceCollection` / `IServiceProvider`. Žádné moduly
  ani dekorátory, jen registrace s lifetimem (§9).
- **Configuration + hosting**: `appsettings.json`, proměnné prostředí, argumenty,
  `IHostEnvironment` (Development / Production), logging.

Celý `Program.cs` má vždycky tenhle tvar:

```csharp
var builder = WebApplication.CreateBuilder(args);   // config, logging, Kestrel, prázdný DI
builder.Services.AddValidation();                   // 1) služby do kontejneru
builder.Services.AddProblemDetails();
builder.Services.AddSingleton<BooksService>();
var app = builder.Build();                          // 2) kontejner se zamkne, vznikne appka
app.UseExceptionHandler();                          // 3) middleware pipeline
app.MapGet("/books/{id:int}", (int id, BooksService s) => s.Find(id));   // 4) endpointy
app.Run();                                          // 5) Kestrel naslouchá
```

Po `Build()` už služby nepřidáš (kontejner je hotový) a před `Build()` nemáš `app`.
Ve starším kódu (do .NET 5) uvidíš `Startup.cs` s `ConfigureServices` a `Configure`:
stejné dvě fáze, jen ve dvou metodách.

| Úkol | Go `net/http` | NestJS | FastAPI | ASP.NET Core minimal API |
|---|---|---|---|---|
| handler | `func(w, r)` | metoda s `@Get(':id')` | funkce pod `@router.get` | lambda / metoda v `app.MapGet` |
| path parametr | `r.PathValue` + `Atoi` | `@Param('id', ParseIntPipe)` | `book_id: int` | `int id` + `{id:int}` |
| tělo + validace | `Decode` + ruční `if` | DTO + `ValidationPipe` | `BaseModel` | public record + DataAnnotations + `AddValidation()` |
| chyba → status | `http.Error(w, msg, 404)` | `throw new NotFoundException()` | `raise HTTPException(404)` | `return TypedResults.NotFound()` / `Problem(...)` |
| závislosti | konstruktory v `main()` | providers + moduly | `Depends(get_x)` | `builder.Services.Add…` + parametr handleru |
| skupina rout | subrouter, prefix ručně | `@Controller('books')` | `APIRouter(prefix=)` | `app.MapGroup("/books")` |
| test | `httptest` | `createTestingModule` + supertest | `TestClient(app)` | `UseTestServer()` + `GetTestClient()` |

> Věta na pohovor: **„ASP.NET Core je Kestrel plus middleware pipeline, na jejímž
> konci endpoint routing zavolá handler. Služby registruju do vestavěného DI
> kontejneru před `Build()`, middleware a endpointy po něm."**

## 2. Minimal API vs controllers

Interview se ptá na obojí. Nové služby a live coding: **minimal API**. Většina
existujících enterprise kódů: **controllers**. Číst musíš umět oboje, psát budeš minimal API.

```csharp
[ApiController]                      // automatická 400 při nevalidním modelu, [FromBody] odvození
[Route("api/users")]
public class UsersController(UsersService users) : ControllerBase   // DI přes konstruktor
{
    [HttpGet("{id:int}")]
    public ActionResult<User> Get(int id) => users.Find(id) is { } u ? u : NotFound();

    [HttpPost]
    public IActionResult Create(UserCreate dto) => CreatedAtAction(nameof(Get), new { id = 7 }, dto);
}
// Program.cs: builder.Services.AddControllers(); … app.MapControllers();
```

| | Minimal API | Controllers |
|---|---|---|
| handler | lambda nebo static metoda | metoda třídy `ControllerBase` |
| DI | parametr handleru | konstruktor controlleru (instance na request) |
| validace | `AddValidation()` (.NET 10) | `[ApiController]` automaticky, od jakživa |
| výsledek | `TypedResults.Ok(x)` | `Ok(x)`, `NotFound()`, `ActionResult<T>` |
| filtry | endpoint filtry (G5) | action filtry, MVC pipeline |
| výkon, AOT | lehčí, AOT-friendly | těžší, reflexe |

Controller je Nest controller bez modulů. `[ApiController]` dělá totéž co Nest
`ValidationPipe`: neplatný model vrátí 400 ProblemDetails dřív, než se metoda
zavolá (example 02, část 3). Do .NET 9 to byl hlavní argument pro controllers.

## 3. Routing a route constraints

```csharp
app.MapGet("/items/{id:int}", (int id) => …);    // {id:int}: jen čísla
app.MapGet("/items/count", () => …);              // literál
app.MapGet("/raw/{id}", (int id) => …);           // bez constraintu
```

```
GET /items/42     → 200
GET /items/abc    → 404   routa nesedí, handler se nezavolá
GET /items/count  → 200   literál vyhrál, i když je registrovaný až po {id:int}
GET /raw/abc      → 400   routa sedí, selže až binding "abc" → int
POST /items/42    → 405   cesta existuje, metoda ne
```

- **Pořadí registrace nerozhoduje**, rozhoduje specificita: literál > parametr
  s constraintem > parametr > catch-all `{*rest}`. Past z FastAPI („statické
  cesty nahoru") tu není.
- Constraint je **routing**, ne validace. `{id:int}` → 404, ne 400. Nepoužívej
  constrainty na business pravidla (`{age:range(18,120)}`): klient pak dostane
  404 místo vysvětlující 400.
- Další constrainty: `:guid`, `:long`, `:bool`, `:alpha`, `:minlength(3)`,
  `:regex(...)`, volitelný parametr `{id?}`, default `{page=1}`.

## 4. Binding — odkud se parametr vezme

ASP.NET při startu přečte signaturu handleru a pro každý parametr rozhodne zdroj
(example 01):

| Parametr | Zdroj |
|---|---|
| jméno je v route šabloně (`{id}`) | route |
| jednoduchý typ (`int`, `string`, `Guid`, `DateOnly`, enum, pole z nich), v route není | query |
| typ registrovaný v DI kontejneru | služba |
| `HttpContext`, `HttpRequest`, `CancellationToken`, `ClaimsPrincipal` | speciální, dodá framework |
| složitý typ (record, class) | JSON tělo |
| `[FromRoute]`, `[FromQuery(Name = "q")]`, `[FromHeader(Name = "X-Request-Id")]`, `[FromBody]`, `[FromServices]` | tam, kam ukážeš |
| `[AsParameters] SearchQuery q` | každá vlastnost recordu zvlášť podle stejných pravidel |

Co se stane se špatným vstupem (ověřeno, Production):

| Vstup | Výsledek |
|---|---|
| chybí povinný query `int page` | 400, **prázdné tělo** |
| `?page=x` pro `int page` | 400, prázdné tělo |
| chybí hlavička pro `[FromHeader] string rid` (nenullovatelný) | 400 |
| `int size = 10`, `string? q`, `int? limit` | volitelné, chybí → default / `null` |
| `?Page=2` pro `page` | 200: jména query jsou case-insensitive |
| `string[] tag` bez `?tag=` | prázdné pole, ne `null` |
| rozbitý JSON, chybějící tělo | 400, prázdné tělo |
| tělo s `Content-Type: text/plain` | 415 |

- **Nullable = volitelný.** `string? q` smí chybět, `string q` je povinný. U hodnotových
  typů totéž: `int? limit` vs `int limit`. Nebo default `int limit = 20`.
- Prázdné tělo u 400 je default. Text chyby vidíš jen v logu, nebo v Development,
  kde odpověď nese `"detail": "Failed to bind parameter \"int page\" from \"x\"."`.
  Tělo ve tvaru ProblemDetails přidá `UseStatusCodePages()` (§8).
- ⚠️ **Enum z query** se parsuje case-sensitive a bere i čísla: pro `enum Sort { Asc, Desc }`
  je `?sort=Desc` 200, `?sort=desc` 400 a `?sort=5` 200 jako `(Sort)5`. Na výčet
  z query radši `string` + `[AllowedValues("asc", "desc")]`.
- 🧨 **Zapomenutá registrace služby.** Neregistrovaný typ parametru se odvodí jako
  **tělo**. U GET appka spadne při startu: `Body was inferred but the method does
  not allow inferred body parameters… Did you mean to register … as a Service`.
  U POST projde a request skončí na 400 / 415. Když tohle vidíš, chybí `AddX`.

> Věta na pohovor: **„Zdroj parametru odvodí framework z šablony, typu a DI:
> route, query, služba, jinak tělo. Neparsovatelná hodnota je 400 dřív, než se
> zavolá můj kód; nesedící route constraint je 404."**

## 5. Výsledky — `Results`, `TypedResults`, union typ

Handler vrátí cokoli: objekt → 200 JSON, string → 200 `text/plain`, `IResult` →
přesně co řekne. Pro jiný status vracíš výsledek z jedné ze dvou továren:

```csharp
Results.NotFound()          // vrací IResult: kompilátor neví, co endpoint vrací
TypedResults.NotFound()     // vrací NotFound: konkrétní typ, jde do unionu a do OpenAPI

static Results<Ok<Book>, ProblemHttpResult> Get(int id, BooksService s) =>
    s.Find(id) is { } book
        ? TypedResults.Ok(book)
        : TypedResults.Problem($"book {id} not found", statusCode: 404);
```

`Results<T1, …, T6>` je **discriminated union** návratových typů: kompilátor
nepustí, abys vrátil něco, co v seznamu není, a endpoint z typu sám vyplní metadata
pro OpenAPI (201 + `Book`, 404). `Results.X` vrací jen `IResult`, metadata nemá
(drill 05 to ověřuje). U lambdy s unionem napiš návratový typ před parametry:
`Results<Ok<Note>, NotFound> (string slug, NoteStore store) => …`.

| Chci | `TypedResults.` | Status, tělo |
|---|---|---|
| vrátit objekt | `Ok(x)` | 200 + JSON |
| vytvořeno | `Created($"/books/{id}", x)` | 201 + `Location` + JSON |
| smazáno | `NoContent()` | 204, prázdné |
| nenalezeno | `NotFound()` / `NotFound(x)` | 404, prázdné / JSON |
| konflikt | `Conflict(x)` nebo `Problem(detail, statusCode: 409)` | 409 + JSON / ProblemDetails |
| chyba podle RFC 9457 | `Problem(detail, statusCode: …)` | `application/problem+json` |
| vlastní validační chyba | `ValidationProblem(new Dictionary<string, string[]> { … })` | 400 + `errors` |

⚠️ Default je **200 i u POST** (jako FastAPI, Nest dával 201). `Created` si musíš říct.

## 6. JSON — System.Text.Json a jeho výchozí chování

Minimal API používá `JsonSerializerDefaults.Web` (example 01 a 02):

| Chování | Default | Pozor |
|---|---|---|
| jména ven | **camelCase** (`PriceCents` → `priceCents`) | Go potřebuje tagy, tady zadarmo |
| jména dovnitř | case-insensitive: `"Title"`, `"TITLE"` i `"title"` projdou | |
| enum ven | **číslo** (`"status":2`) | jméno chce `JsonStringEnumConverter` |
| číslo ve stringu dovnitř | 🧨 `"year":"1965"` → `1965` projde | dvojče Pydantic lax mode; vypni `NumberHandling.Strict` |
| `1965.5` do `int` | 400 | |
| neznámé pole | tiše ignorováno | `[JsonUnmappedMemberHandling(Disallow)]` → 400 (≈ `extra="forbid"`) |
| chybějící pole | `null` / `0`, žádná chyba | povinnost hlídá až `[Required]` |
| `null` vlastnosti ven | zapisují se (`"q":null`) | |

```csharp
builder.Services.ConfigureHttpJsonOptions(o =>
{
    o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;     // "1965" → 400
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter());  // enum jako "Shipped"
});
```

`ConfigureHttpJsonOptions` platí pro minimal API; controllers mají vlastní
`AddControllers().AddJsonOptions(...)`. Starší kód používá Newtonsoft.Json
(`[JsonProperty]`, `AddNewtonsoftJson()`); jiné atributy, jiné defaulty.

## 7. Validace v .NET 10 — `AddValidation()`

```csharp
builder.Services.AddValidation();

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record BookCreate(
    [Required, StringLength(200, MinimumLength = 1)] string Title,
    [Required, RegularExpression("^[0-9]{13}$")] string Isbn,
    [Range(1450, 2100)] int Year,
    List<string>? Tags = null);

app.MapPost("/books", (BookCreate data, BooksService s) => …);   // neplatné → handler se nezavolá
```

```
POST /books {"title":"","year":3000}
→ 400 application/problem+json
  {"type":"…#section-15.5.1","title":"One or more validation errors occurred.","status":400,
   "errors":{"Title":["The Title field is required."],"Year":["The field Year must be between 1450 and 2100."]}}
```

- Validuje tělo, `[AsParameters]` recordy i jednoduché parametry (`[Range(1, 100)] int limit`),
  vnořené objekty a kolekce (klíč `Lines[0].Sku`). Hlásí **všechny** chyby naráz.
- Klíče v `errors` jsou jména **C# vlastností** (`Title`) či parametrů (`limit`), ne JSON jména.
- Pravidlo přes víc polí: record implementuje `IValidatableObject` (≈ `@model_validator`,
  example 02 `Signup`).
- `[Required]` na `string` odmítne `null` i `""`. Na `int` nedává smysl (chybějící
  `int` je `0`); chceš-li povinné číslo, použij `int?` + `[Required]`, nebo `[Range]`.
- ⚠️ `\d` v .NET regexu bere i jiné Unicode číslice; na „13 číslic" piš `[0-9]`.
- 🧨 **Typy musí být `public`.** Validaci generuje source generator a interní
  record tiše přeskočí: žádné varování, request projde s nevalidními daty
  (example 02, `/internal` → 200). V single-file examples je `record X` bez
  modifikátoru interní.
- 🧨 `AddValidation()` volej v projektu **jednou**. Druhé volání (třeba v testu)
  shodí generator s `CS8785` a validace přestane fungovat úplně.

Jak se to dělalo před .NET 10, a co uvidíš v existujícím kódu:

| Přístup | Jak |
|---|---|
| controllers + `[ApiController]` | DataAnnotations, automatická 400 ProblemDetails (§2) |
| FluentValidation | `class BookValidator : AbstractValidator<BookCreate>` + `RuleFor(x => x.Title).NotEmpty()`; v minimal API ruční volání nebo endpoint filtr |
| ručně | `if (string.IsNullOrWhiteSpace(dto.Title)) return TypedResults.ValidationProblem(...)` |

> Věta na pohovor: **„V .NET 10 zapnu `AddValidation()`, DTO je public record
> s DataAnnotations a neplatný vstup skončí na 400 ProblemDetails se všemi chybami,
> aniž se zavolá handler. Dřív to dělal `[ApiController]` nebo FluentValidation."**

## 8. ProblemDetails — jednotný tvar chyb

ProblemDetails (RFC 9457) je JSON `{type, title, status, detail, instance}` s typem
`application/problem+json`. Tři kusy, které spolu dávají smysl (example 02):

```csharp
builder.Services.AddProblemDetails();   // služba, která ProblemDetails zapisuje (+ traceId)
app.UseExceptionHandler();              // neošetřená výjimka → 500 ProblemDetails bez detailu
app.UseStatusCodePages();               // prázdná 400/404/405 → ProblemDetails tělo
```

| Situace | Jen `AddProblemDetails` | + `UseStatusCodePages` + `UseExceptionHandler` |
|---|---|---|
| validace (`AddValidation`) | 400 ProblemDetails s `errors` | totéž |
| `TypedResults.Problem(...)` | ProblemDetails | totéž |
| rozbitý JSON, `?page=x`, 404 bez routy | **prázdné tělo** | ProblemDetails `"title":"Bad Request"` / `"Not Found"` |
| výjimka v handleru | Kestrel: holá 500; **TestServer: výjimka vyletí až v testu** | 500 ProblemDetails, text výjimky ven neuteče |

V Development appka místo toho ukáže developer exception page se stack tracem.
Mapování vlastních výjimek na status (`NotFoundException` → 404) přes
`IExceptionHandler` je G5.

## 9. DI lifetimes — šatna, recepty a 🧨 captive dependency

**Analogie:** Nest container byla šatna s hotovými kabáty (singletony). FastAPI
`Depends` byl recept vařený pro každý request. ASP.NET má obojí a **ty u každé
registrace řekneš, které**:

| Registrace | Instance | Typicky | Go obdoba |
|---|---|---|---|
| `AddSingleton<T>()` | jedna na celý kontejner (appku) | cache, konfigurace, `HttpClient` factory, **in-memory store** | proměnná v `main()` |
| `AddScoped<T>()` | jedna na request (scope) | `DbContext`, unit of work, „current user" | hodnota v `context.Context` |
| `AddTransient<T>()` | nová při každém resolve | lehké bezstavové pomocníky | `NewX()` při každém volání |

Example 03 za dva requesty, každý typ injektovaný dvakrát:

```
request 1: singleton 1/1  scoped 2/2  transient 3/4
request 2: singleton 1/1  scoped 5/5  transient 6/7
```

- 🧨 **In-memory store musí být singleton.** `AddScoped<TodoStore>()` = nový prázdný
  seznam v každém requestu: POST projde, GET vrátí `[]`. Dvojče FastAPI pasti
  `Depends(BooksService)`.
- ⚠️ **Singleton je sdílený mezi souběžnými requesty na thread poolu.** Ve FastAPI
  `async def` jeden event loop zámek nepotřeboval; tady `Dictionary` + check-then-act
  chce `lock` (nebo `ConcurrentDictionary.TryAdd`). Totéž co Go mapa v handlerech.
- 🧨 **Captive dependency**: singleton, který v konstruktoru dostane scoped službu,
  si ji „zajme" na celý život appky. `DbContext` z prvního requestu pak sdílí všechny
  další requesty a vlákna. V Production to projde potichu (example 03: cache drží
  pořád instanci 8, request má 9, 10…).
- **`ValidateScopes` + `ValidateOnBuild`** to chytí. V **Development** jsou zapnuté
  samy a `Build()` spadne: `Cannot consume scoped service 'ScopedDep' from singleton
  'ReportCache'.` Testy ale běží jako **Production** (`ASPNETCORE_ENVIRONMENT`
  nenastavené), takže si kontrolu zapni sám:

```csharp
var app = App.Build(b =>
{
    b.WebHost.UseTestServer();
    b.Host.UseDefaultServiceProvider(o => { o.ValidateScopes = true; o.ValidateOnBuild = true; });
});
```

- Scoped služba mimo request (seed dat, `BackgroundService`):
  `using var scope = app.Services.CreateScope(); scope.ServiceProvider.GetRequiredService<T>()`.
  Přímo z `app.Services` je to v Development `Cannot resolve scoped service … from root provider.`
- **Poslední registrace vyhrává** při resolve jedné služby. Proto `App.Build`
  volá `configure` **až po** svých registracích: test tam podstrčí fake
  (`b.Services.AddSingleton<ICounter>(fake)`) a ten vyhraje. `IEnumerable<T>` vrátí všechny.
- Abstrakce: `AddSingleton<ICounter, Counter>()` a handler bere `ICounter`. Žádný
  `@Inject(TOKEN)` jako v Nestu: klíčem je typ rozhraní.

> Věta na pohovor: **„Singleton žije s appkou, scoped s requestem, transient
> s každým resolve. Delší lifetime nesmí držet kratší, to je captive dependency;
> chytí ji `ValidateScopes`, který je zapnutý jen v Development. In-memory store
> je singleton a kvůli thread poolu potřebuje zámek."**

## 10. Route groups a endpoint moduly

```csharp
public static class BookEndpoints
{
    public static RouteGroupBuilder MapBooks(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/books").WithTags("books");   // prefix + společná metadata
        group.MapGet("", List);                                 // GET /books
        group.MapGet("/{id:int}", Get);                         // GET /books/42
        group.MapPost("", Create);
        return group;
    }

    static Ok<List<Book>> List(string? author, BooksService s) => TypedResults.Ok(s.FindAll(author));
    // … Get, Create jako static metody: čitelné, testovatelné, bez lambd přes půl obrazovky
}

// Program.cs / App.Build
app.MapBooks();
app.MapGroup("/api/v1").MapBooks();   // skupiny jdou vnořit
```

- `MapGroup` je Go subrouter s prefixem, Nest `@Controller('books')`, FastAPI `APIRouter`.
- Na skupinu dáš, co platí pro všechny endpointy: `.WithTags`, `.RequireAuthorization()`,
  `.AddEndpointFilter(...)` (G5).
- `group.MapGet("")` i `group.MapGet("/")` sedí na `/books` i `/books/`; žádný 307
  redirect jako ve FastAPI.
- **Endpoint modul = extension metoda** nad `IEndpointRouteBuilder`. To je celá
  „modularita" minimal API; větší appky mají složku na doménu (`Books/BookEndpoints.cs`,
  `BooksService.cs`, `Books.cs`). Na 40 minut stačí tři soubory.

## 11. Sync vs async handler — žádný event loop, ale thread pool

ASP.NET nemá event loop. Každý request běží na vlákně z **thread poolu** a `await`
vlákno během čekání vrátí do poolu. Blokující volání (`Thread.Sleep`, `.Result`,
synchronní DB driver, `File.ReadAllText` na pomalém disku) vlákno drží. Example 03,
100 souběžných requestů po 200 ms:

| Handler | Celkem (8 jader, jeden běh) | Co se děje |
|---|---|---|
| `() => { Thread.Sleep(200); … }` 🐢 | ≈ 2,4 s | pool má na začátku ~1 vlákno na jádro a přidává pomalu |
| `async () => { await Task.Delay(200); … }` 🚀 | ≈ 0,2 s | vlákna se mezitím vrací do poolu |

- Rozdíl proti FastAPI: blokující kód nezastaví *všechny* requesty hned (pool má víc
  vláken a roste), ale pod zátěží vede k **thread-pool starvation**: latence roste
  skokově a nepomůže ani CPU, které se fláká.
- Pravidlo: **I/O = `async` až dolů** (`async Task<…>` handler, `await` na async API,
  `CancellationToken` parametrem). Synchronní handler je v pořádku pro práci v paměti
  (CRUD v drillech a exercise).
- 🧨 `.Result` / `.Wait()` na tasku v handleru = blokování + riziko deadlocku (G3).
- CPU-náročná práce: ne `Task.Run` v handleru „aby to bylo async" (jen přesune vlákno
  v témže poolu); fronta + worker (`BackgroundService`, G5).

> Věta na pohovor: **„ASP.NET nemá event loop, requesty běží na thread poolu.
> `await` vlákno uvolní, blokující I/O ho drží a pod zátěží vyhladoví pool. Proto
> I/O async až dolů a nikdy `.Result`."**

## 12. CRUD v paměti od začátku do konce

Celý tvar je v example 04 (produkty) a v exercise (knihy). Pořadí psaní, které
funguje pod tlakem:

1. **DTO**: `XCreate` (public, DataAnnotations, `Disallow`), `XUpdate` (vše nullable),
   `X` (výstup).
2. **Service**: `Dictionary<int, X>` + `_nextId` + `Lock`; `Find` vrací `X?`,
   `Remove` vrací `bool`, konflikt hází doménovou výjimku.
3. **Endpoint modul**: `MapGroup` + static handlery s `Results<…>`.
4. **`App.Build`**: `AddValidation`, `AddProblemDetails`, `AddSingleton<XService>`,
   `configure`, `Build`, `MapXs`.
5. **Jeden test** na happy path a 404 přes TestServer.

```csharp
public Product? Update(int id, ProductUpdate patch)
{
    lock (_lock)
    {
        if (!_items.TryGetValue(id, out var current)) return null;
        var updated = current with
        {
            Name = patch.Name ?? current.Name,     // null = neposláno → nech původní
            PriceCents = patch.PriceCents ?? current.PriceCents,
        };
        _items[id] = updated;
        return updated;
    }
}
```

```
POST   /products   {"sku":"MUG-001","name":"Mug","priceCents":900}   → 201 Location: /products/1 {"id":1,…,"tags":[]}
POST   /products   totéž znovu                                       → 409 ProblemDetails "sku MUG-001 already exists"
POST   /products   {"sku":"bad","name":"","priceCents":0}            → 400 errors: Sku, Name, PriceCents
PATCH  /products/1 {"priceCents":750}                                → 200 jen cena se změnila
PATCH  /products/1 {"id":5}                                          → 400 (Disallow)
DELETE /products/1                                                   → 204
GET    /products/1                                                   → 404 ProblemDetails "product 1 not found"
GET    /products/abc                                                 → 404 (route constraint)
```

- **PATCH a `null`.** Record neodliší „pole chybí" od `"name": null`; obojí je `null`.
  S `??` se explicitní `null` ignoruje, což je obhajitelné; řekni to nahlas. Rozlišit
  to jde přes `JsonElement` / `JsonPatchDocument`, na pohovoru zbytečné.
- `with` výraz dělá kopii recordu se změnou (≈ Pydantic `model_copy(update=…)`),
  a stejně jako ona **nevaliduje**. Validace proběhla už na `ProductUpdate`.
- `_nextId++`, ne `Count + 1`: po smazání by se id vrátilo. Seznam řaď `OrderBy(Id)`,
  `Dictionary` pořadí vložení negarantuje.
- S opravdovou DB: EF Core `DbContext` (**scoped**), unikátní index místo smyčky,
  409 z `DbUpdateException`, async handlery (G6).

## 13. OpenAPI

Od .NET 9 generuje OpenAPI balíček `Microsoft.AspNetCore.OpenApi`: `builder.Services.AddOpenApi()`
+ `app.MapOpenApi()` vystaví `/openapi/v1.json`. Swagger UI už v šabloně není (dřív Swashbuckle
`AddSwaggerGen`); prohlížeč (Scalar, Swagger UI) se přidává zvlášť. Dokument bere z metadat
endpointů, proto `TypedResults` a `Results<…>`: z nich ví, že POST vrací 201 s `Book` a 404.

## 14. Shrnutí — pravidla do kapsy

1. `CreateBuilder` → `Services.Add…` → `Build` → `Use…` → `Map…`. Po `Build()` žádné služby.
2. Parametr handleru: route podle jména, jednoduchý typ z query, registrovaná služba
   z DI, zbytek z těla. Nullable nebo default = volitelný.
3. Neparsovatelná hodnota → 400 s prázdným tělem; nesedící `{id:int}` → 404. Rozhoduje specificita, ne pořadí.
4. `TypedResults` + `Results<Ok<T>, ProblemHttpResult>`, ne `Results.X`. POST → `Created`, DELETE → `NoContent`.
5. JSON: camelCase ven, case-insensitive dovnitř, enum jako číslo, `"1965"` projde jako číslo, neznámá pole tiše zmizí.
6. `AddValidation()` jednou + **public** record s DataAnnotations → 400 ProblemDetails, klíče = C# vlastnosti.
7. `AddProblemDetails` + `UseExceptionHandler` + `UseStatusCodePages` = každá chyba má tělo.
8. In-memory store = **singleton** + zámek. `DbContext` = scoped. Singleton nikdy nedrží scoped.
9. V testech zapni `ValidateScopes` + `ValidateOnBuild`; `configure` až po registracích.
10. Endpoint modul = extension metoda s `MapGroup`. Handlery jako static metody.
11. I/O async až dolů, žádné `.Result`; blokování vyhladoví thread pool.

## Kontrolní otázky

1. Máš `app.MapGet("/books/{id:int}", (int id) => …)` a `app.MapGet("/raw/{id}", (int id) => …)`.
   Co vrátí `GET /books/abc` a co `GET /raw/abc`, proč se liší a jaké bude tělo
   odpovědi bez `UseStatusCodePages()`?
2. `BooksService` je zaregistrovaná přes `AddScoped` a `GET /books` vrací prázdný
   seznam i hned po úspěšném `POST /books`. Proč? Jak to opravíš a co pak musíš
   v service navíc ohlídat, co ve FastAPI s `async def` řešit nemusíš?
3. Singleton `ReportCache` dostává v konstruktoru `AppDbContext` (scoped). Co se
   stane v Production, co v Development a jak to chytíš v testu přes TestServer?
