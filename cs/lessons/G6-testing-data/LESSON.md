# G6 — Testování & data: xUnit, fakes, TestServer, EF Core, stránkování

> V Go máš `go test`, table-driven testy a `httptest`, v Tracku D Jest a supertest,
> v Tracku F pytest a `TestClient`. V C# je to **xUnit** a **TestServer**: test je
> metoda s atributem, tabulka je `[Theory]`, setup je konstruktor a celá appka běží
> v procesu bez portu. Na live codingu interviewer skoro vždy řekne *„a jak bys to
> otestoval?"* a nejlepší odpověď je **test napsat**. Druhá půlka lekce je data:
> **EF Core** (tracking, N+1, unit of work), repozitář nad ním a stránkování.

## Jak spouštět ukázky

Ukázky 01–03 jsou **testovací projekty** (adresář s `.csproj`), čtvrtá je skript.
Minimal API samo je v G4 a G5; tady se učíš, jak ho otestovat a jak pod něj dát databázi.

```bash
cd cs
bin/test lessons/G6-testing-data/examples                                    # všechny testovací ukázky
dotnet test lessons/G6-testing-data/examples/01-xunit-basics                 # jedna
dotnet test lessons/G6-testing-data/examples/02-fakes-and-time --filter "FullyQualifiedName~Time"
dotnet test lessons/G6-testing-data/examples/03-api-tests-wafactory/TodoApi.Tests
dotnet run lessons/G6-testing-data/examples/04-ef-core-sqlite.cs             # skript s výstupem
```

## 0. Mapa: go test → Jest → pytest → xUnit

| Go | Jest (D) | pytest (F) | xUnit |
|---|---|---|---|
| `func TestX(t *testing.T)` | `it('…', …)` | `def test_x():` | `[Fact] public void X()` |
| `if got != want { t.Errorf }` | `expect(got).toBe(want)` | `assert got == want` | `Assert.Equal(want, got)` — **expected první** |
| `reflect.DeepEqual` | `toEqual` | `==` | `record` → `Assert.Equal`; `class` → `Assert.Equivalent` |
| `[]struct{…}` + `t.Run` | `test.each` | `parametrize` | `[Theory]` + `[InlineData]` / `[MemberData]` |
| helper + `t.Cleanup` | `beforeEach`/`afterEach` | fixture s `yield` | **konstruktor** + `Dispose` / `IAsyncLifetime` |
| sdílený setup v `TestMain` | `beforeAll` | `scope="module"` | `IClassFixture<T>`, `ICollectionFixture<T>` |
| ruční fake za interface | `jest.fn()` | ruční fake; `Mock` | ruční fake; Moq / NSubstitute (tady nejsou) |
| `httptest.NewRecorder()` | `supertest` | `TestClient(app)` | `UseTestServer()` + `GetTestClient()` |
| jiné závislosti v testu | `overrideProvider` | `dependency_overrides` | další `Add…` v `configure` / `ConfigureTestServices` |

## 1. xUnit v kostce

**Discovery.** Test je veřejná metoda s `[Fact]` nebo `[Theory]` ve veřejné třídě.
Žádná registrace, žádná báze. Test projekt je obyčejný `.csproj` s balíčky xunit
a `Microsoft.NET.Test.Sdk` (tady je dodá `Directory.Build.props`).

```csharp
[Fact]
public void Parse_PlainNumber_ReturnsIt() => Assert.Equal(42, AgeParser.Parse("42"));

[Theory]                                   // tabulka: každý řádek = samostatný test v reportu
[InlineData("0", 0)]
[InlineData(" 7 ", 7)]
[InlineData("150", 150)]
public void Parse_ValidInput_ReturnsAge(string raw, int expected) => Assert.Equal(expected, AgeParser.Parse(raw));

public static TheoryData<Line[], decimal> Totals => new()   // objekty, které nejdou do atributu
{
    { [], 0m },
    { [new Line("pen", 2, 25m)], 50m },
};

[Theory, MemberData(nameof(Totals))]
public void Summarize_SumsLineTotals(Line[] lines, decimal expected) => Assert.Equal(expected, Cart.Summarize(lines).Total);
```

Do atributu smí jen **konstanty kompilace** (čísla, stringy, `typeof`, enumy). `decimal`,
record nebo pole objektů → `TheoryData<…>` + `[MemberData(nameof(...))]`. Chybové případy
dej do druhé tabulky, ať v těle testu není `if` (stejně jako v Go a pytestu).

| Chci ověřit | xUnit | Pozor |
|---|---|---|
| rovnost | `Assert.Equal(expected, actual)` | obrácené pořadí = matoucí hláška |
| výjimku | `var ex = Assert.Throws<FormatException>(() => …)` | **přesný** typ; podtřídu bere `ThrowsAny<T>` |
| async výjimku | `await Assert.ThrowsAsync<T>(() => …)` | 🧨 bez `await` se nic neověří (analyzer: chyba `xUnit2021`) |
| objekt třídy | `Assert.Equivalent(new { Items = 2 }, got)` | `Equal` na `class` porovná **reference** (G1) |
| kolekci po prvcích | `Assert.Collection(xs, a => …, b => …)` | počet inspectorů = počet prvků |
| jeden prvek | `Assert.Single(xs)`, `Assert.Empty(xs)` | `Assert.Equal(1, xs.Count)` hlásí analyzer jako `xUnit2013` |
| sekvenci | `Assert.Equal([1, 2], xs.Select(…))` | porovnává po prvcích, i `List` vs pole |
| null / typ | `Assert.Null`, `Assert.NotNull`, `Assert.IsType<T>` | `NotNull` zúží typ pro kompilátor |

- ⚠️ `async void` test hlásí analyzer jako `xUnit1048`; test vrací `Task`.
- ⚠️ Balíček **xunit.analyzers** jde s xunit a hlídá většinu chyb už při kompilaci. Jeho varování ber vážně.
- Spouštění: `dotnet test <projekt> --filter "FullyQualifiedName~Create"` (≈ `go test -run`),
  `--logger "console;verbosity=detailed"` vypíše jméno každého testu (≈ `-v`).

> Věta na pohovor: **„Test je metoda s `[Fact]`, tabulka je `[Theory]` s `InlineData`,
> objekty jdou přes `MemberData`. Výjimky ověřuju `Assert.Throws` s přesným typem
> a u async vždy s `await`."**

## 2. Životní cyklus: konstruktor místo `beforeEach`

**xUnit vytvoří pro každý test novou instanci třídy.** Pole třídy jsou tedy čerstvá
v každém testu, setup je **konstruktor** a úklid **`Dispose`** (≈ lokály v Go testu
+ `t.Cleanup`). Žádný `[SetUp]` jako v NUnitu, žádný `beforeEach`.

```csharp
public class SignupTests
{
    private readonly InMemoryUserRepository _repo = new();         // nová pro každý test
    private readonly FakeTimeProvider _time = new(Start);
    private readonly SignupService _service;

    public SignupTests() => _service = new SignupService(_repo, new RecordingMailer(), _time);
}
```

| Chci | V xUnit | Obdoba |
|---|---|---|
| setup / úklid | konstruktor / `IDisposable.Dispose` | helper + `t.Cleanup`; fixture s `yield` |
| async setup (start appky, DB) | `IAsyncLifetime`: `Task InitializeAsync()`, `Task DisposeAsync()` | `async` fixture |
| drahou věc jednou pro třídu | `IClassFixture<T>`, `T` přijde konstruktorem | `scope="module"`, `beforeAll` |
| jednou pro víc tříd | `[CollectionDefinition]` + `ICollectionFixture<T>` + `[Collection("…")]` | `scope="session"` |
| výpis z testu | `ITestOutputHelper` v konstruktoru (`Xunit.Abstractions`) | `t.Log`, `capsys` |

**Paralelismus.** Testy jedné třídy běží postupně; různé třídy (přesněji kolekce, každá
třída je vlastní kolekce) **paralelně**. Proto: žádný sdílený `static` mutable stav,
každá appka a DB vlastní. Co sahá na proces-globální věci (env proměnné, soubor, port),
dej do kolekce s `DisableParallelization = true` (example 01, `LifecycleTests.cs`).

- 🧨 Fixture sdílená přes `IClassFixture` je pro testy **jen pro čtení**. Jakmile do ní test
  zapíše, výsledek závisí na pořadí testů.
- ⚠️ xUnit v3 (nový major) mění `IAsyncLifetime` na `ValueTask` a `ITestOutputHelper` stěhuje
  do `Xunit`; principy zůstávají. Starší kód s NUnit/MSTest má `[SetUp]` / `[TestInitialize]`.

## 3. Test doubles: stub, fake, spy, mock

| | Co to je | Test se ptá na | Typicky |
|---|---|---|---|
| **stub** | vrací předem dané odpovědi | výsledek | „repozitář vrátí existujícího uživatele" |
| **fake** | zjednodušená, ale funkční implementace (`List` místo DB) | **stav** | repozitář, fronta, úložiště |
| **spy** | skutečná třída, která si zapisuje volání | **interakci** | „odešel právě jeden mail komu" |
| **mock** | knihovnou vyrobený objekt s očekáváními (`Setup`/`Verify`) | interakci | Moq, NSubstitute |

V C# je fake **třída, která implementuje interface** portu. Na rozdíl od Go musí
implementaci deklarovat (`: IUserRepository`), jinak je to stejné: malý interface
u konzumenta, ruční implementace v testu (example 02, `SignupTests.cs`).

```csharp
public sealed class InMemoryUserRepository : IUserRepository
{
    public List<User> Rows { get; } = [];

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        Task.FromResult(Rows.SingleOrDefault(u => u.Email == email));

    public Task<User> AddAsync(string email, DateTimeOffset createdAt, CancellationToken ct = default)
    {
        var user = new User(Rows.Count + 1, email, createdAt);
        Rows.Add(user);
        return Task.FromResult(user);
    }
}
```

**Moq a NSubstitute** jsou v .NET standard a na pohovoru je poznáš. Tady nejsou
nainstalované, takže jen tvar:

```csharp
// Moq:          var repo = new Mock<IUserRepository>();
//               repo.Setup(r => r.GetByEmailAsync("eva@x.cz", It.IsAny<CancellationToken>())).ReturnsAsync(eva);
//               new SignupService(repo.Object, …);  repo.Verify(r => r.AddAsync(…), Times.Never());
// NSubstitute:  var repo = Substitute.For<IUserRepository>();
//               repo.GetByEmailAsync("eva@x.cz", Arg.Any<CancellationToken>()).Returns(eva);
//               await repo.DidNotReceive().AddAsync(Arg.Any<string>(), …);
```

Proč ruční fake často vyhraje:

1. **Testuje chování, ne volání.** Přidáš do service cache nebo druhý dotaz a mock test
   spadne, i když se chování nezměnilo. Fake test ne.
2. **Loose mock lže potichu.** Nenastavené volání vrátí `default`: `null`, `0`,
   hotový `Task`. Kód pak jde větví, kterou jsi nechtěl testovat.
3. **Kompilátor ho hlídá.** Změní se interface → fake nepřeloží; `Setup` přes výraz
   se přeloží, ale chování může zastarat.
4. **Je znovupoužitelný.** Deset řádků použiješ v unit testech i v API testech přes DI.

Mock (nebo spy) ber, když je **výsledkem samo volání**: odeslaný mail, publikovaná
zpráva, „při chybě se `AddAsync` nevolá".

> Věta na pohovor: **„Závislost schovám za malý interface a v testu jí dám ruční fake;
> ověřuju stav, ne volání. Mock knihovnu (Moq, NSubstitute) beru na interakce typu
> ‚mail odešel právě jednou'."**

## 4. Čas a čekání: `TimeProvider` a `FakeTimeProvider`

`DateTime.UtcNow` natvrdo = netestovatelná expirace. Od .NET 8 je v BCL abstraktní
**`TimeProvider`** (≈ `clock` interface v Go structu): v produkci `TimeProvider.System`
z DI, v testu `FakeTimeProvider` z balíčku `Microsoft.Extensions.TimeProvider.Testing`.

```csharp
public sealed class InviteService(TimeProvider time)
{
    public Invite Issue() => new(Guid.NewGuid().ToString("N"), time.GetUtcNow() + Lifetime);
    public bool IsValid(Invite invite) => time.GetUtcNow() < invite.ExpiresAt;
}

var time = new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero));
time.Advance(InviteService.Lifetime - TimeSpan.FromTicks(1));   // těsně před hranou
Assert.True(service.IsValid(invite));
time.Advance(TimeSpan.FromTicks(1));                            // přesně na hraně
Assert.False(service.IsValid(invite));
```

`FakeTimeProvider` stojí, dokud ho neposuneš. Na něm visí i **časovače**:
`Task.Delay(d, time)`, `new CancellationTokenSource(d, time)`, `task.WaitAsync(d, time)`.
`Advance` je spustí synchronně, takže timeout otestuješ bez čekání (example 02, `TimeTests.cs`):

```csharp
var task = client.GetRateAsync();          // fetch visí navždy
Assert.False(task.IsCompleted);
time.Advance(RatesClient.Timeout);         // vystřelí CancellationTokenSource(Timeout, time)
await Assert.ThrowsAsync<TimeoutException>(() => task);
```

- ⚠️ **Víc čekání za sebou** (retry s backoffem) přes `FakeTimeProvider` je křehké: po
  `Advance` se pokračování za `await` nemusí stihnout spustit dřív, než zavoláš další
  `Advance`. Čekání proto dej jako **parametr** (`Func<TimeSpan, CancellationToken, Task> delay`),
  test si zapíše seznam čekání a nečeká ani milisekundu (≈ `sleep=AsyncMock()` z F6).
- ⚠️ Prověř hranu: „platí do 30 min" je `now < expiresAt`, tedy na hraně už neplatí. Test s `Ticks(1)` to rozhodne.
- 🧨 Kód, který čte `DateTime.UtcNow` i `time.GetUtcNow()` napůl, projde ručním testem
  „teď" a spadne až s fake časem v jiném roce. Proto testy startují v roce 2030 nebo 2040.

## 5. API testy: TestServer, `App.Build` a `WebApplicationFactory`

**TestServer** nahradí Kestrel: celá pipeline (middleware, routing, binding, validace,
DI) běží v procesu a `HttpClient` z `GetTestClient()` s ní mluví přímo. V tomhle repu
má každá webová appka továrnu `App.Build(configure)` (≈ Go `newServer(deps)`, FastAPI `create_app()`):

```csharp
public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
{
    var builder = WebApplication.CreateBuilder();
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddSingleton<ITodoRepository, InMemoryTodoRepository>();
    configure?.Invoke(builder);            // AŽ po výchozích registracích: poslední vyhrává
    var app = builder.Build();
    // app.MapPost(...), app.MapGet(...)
    return app;
}

// test (IAsyncLifetime.InitializeAsync):
_app = App.Build(b =>
{
    b.WebHost.UseTestServer();
    b.Services.AddSingleton<TimeProvider>(_time);     // výměna = další registrace
});
await _app.StartAsync();
_client = _app.GetTestClient();
```

Ověřuj **status, tělo, hlavičky** (example 03):

```csharp
var res = await _client.PostAsJsonAsync("/todos", new { title = "  buy milk " });
Assert.Equal(HttpStatusCode.Created, res.StatusCode);
Assert.Equal("/todos/1", res.Headers.Location?.ToString());
Assert.Equal(new Todo(1, "buy milk", Start), await res.Content.ReadFromJsonAsync<Todo>());
```

| Situace | Co vrátí ASP.NET Core 10 (ověřeno) |
|---|---|
| validace DataAnnotations (`AddValidation`) | 400, s `AddProblemDetails()` jako `application/problem+json`, `errors` podle jména vlastnosti (`"Title"`) |
| rozbitý JSON v těle | 400 s prázdným tělem |
| `/todos/abc` na `{id:int}` | **404** (routa nesedí), ne 400 |
| `TypedResults.Problem(detail, 404)` | `application/problem+json` s `detail` |

- 🧨 **Validace běží jen nad `public` typy.** Interní `record CreateTodo` projde bez jediné
  kontroly a test „400 pro prázdný title" dostane 201. U `Required` jsou samé mezery „chybí".
- 🧨 **`configure` volané hned po `CreateBuilder`** → výchozí registrace přijdou po fake
  a přebijí ho. Test pak potichu jede proti skutečné implementaci.
- ⚠️ Ptej se na **klíč** v `errors`, ne na text hlášky (ten je lokalizovaný a mění se).
- ⚠️ `static` slovník v repozitáři = jeden stav pro celý proces; testy běží paralelně
  a ovlivňují se. Stav patří do instance registrované v DI (test `TwoApps_DoNotShareData`).

**`WebApplicationFactory<Program>`** je cesta „skutečných" projektů, kde `Program.cs`
s top-level statements nemá žádnou továrnu (example `03-api-tests-wafactory/`: projekt
`TodoApi` + testovací projekt `TodoApi.Tests` s `ProjectReference` a balíčkem
`Microsoft.AspNetCore.Mvc.Testing`). Factory spustí `Program`, v `builder.Build()`
host odchytí a místo Kestrelu dá TestServer:

```csharp
public class TodoApiOverrideTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Get_UsesTheOverriddenStore()
    {
        using var custom = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
            services.AddSingleton<ITodoStore, StubStore>()));          // běží PO Program.cs

        var todo = await custom.CreateClient().GetFromJsonAsync<TodoItem>("/todos/7");
        Assert.Equal(new TodoItem(7, "from the stub"), todo);
    }
}
```

- `public partial class Program;` na konci `Program.cs` zviditelní generovanou třídu pro
  testy. Od .NET 10 ji ASP.NET Core zveřejní samo source generátorem (ověřeno), ale ten
  řádek uvidíš ve všech starších projektech.
- Společné nastavení patří do vlastní `class ApiFactory : WebApplicationFactory<Program>`
  s `ConfigureWebHost` (`UseEnvironment("Testing")`, fake služby, testovací DB).
- Na výměny ber `ConfigureTestServices`: běží zaručeně **po** registracích z `Program.cs`, takže
  tvoje registrace je poslední a vyhraje (stejné pravidlo jako `configure` v `App.Build`).

> Věta na pohovor: **„API testuju na TestServeru: buď přes továrnu appky, nebo přes
> `WebApplicationFactory<Program>`. Závislosti měním v `ConfigureTestServices`, protože
> běží po registracích z Programu. Ověřuju status, tělo i hlavičky, u validace klíč v `errors`."**

## 6. EF Core: co musíš umět říct i napsat

`DbContext` je **unit of work + identity map** nad jedním spojením: pamatuje si načtené
entity (change tracker) a `SaveChanges` pošle všechny změny **v jedné transakci**.
`DbSet<T>` je dotazovatelná tabulka (`IQueryable<T>`, LINQ se překládá na SQL).

```csharp
public class ShopDb(DbContextOptions<ShopDb> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    protected override void OnModelCreating(ModelBuilder model) =>
        model.Entity<Customer>().HasIndex(c => c.Email).IsUnique();
}

builder.Services.AddDbContext<ShopDb>(o => o.UseSqlite(connectionString));   // registruje jako SCOPED
```

| Pojem | Jednou větou | Obdoba |
|---|---|---|
| `DbContext` | unit of work, **scoped** (jeden na request), **není thread-safe** | `*sql.Tx` + identity map; SQLAlchemy `Session` |
| change tracking | načtená entita se sleduje; změna property → `UPDATE` při `SaveChanges` | |
| `AsNoTracking()` | čtení bez sledování: rychlejší, nic se omylem neuloží | |
| `SaveChanges(Async)` | všechny změny jednou transakcí; chyba → nic se nezapíše | `tx.Commit()` |
| `Include(c => c.Orders)` | načte navigaci jedním dotazem (JOIN) | `selectinload`, `joinedload` |
| projekce `Select(c => new { … })` | jen potřebné sloupce, bez trackingu | sqlc dotaz na míru |
| `ExecuteUpdateAsync` / `ExecuteDeleteAsync` | hromadný `UPDATE`/`DELETE` bez načtení entit (EF 7+) | `db.Exec` |
| migrace | `dotnet ef migrations add Init`, `dotnet ef database update` | goose, Alembic |

Co ukazuje `examples/04-ef-core-sqlite.cs` (skutečný výstup, zkrácený):

```
2) change tracking:  stav po změně: Modified → SaveChanges: 1 řádek → Unchanged
                     AsNoTracking: SaveChanges zapsal 0 řádků
3) SaveChanges:      DbUpdateException → SQLite Error 19: 'UNIQUE constraint failed: Customers.Email'.
                     Frank v DB: False (rollback vzal i jeho)
4) N+1:              bez Include: objednávek 0, dotazů 1   🧨 prázdné kolekce, žádná chyba
                     smyčka s Load: objednávek 8, dotazů navíc 5 (jeden na zákazníka)   🐢 1 + N
                     Include: objednávek 8, dotazů 1   🚀 JOIN
6) dvě vlákna:       InvalidOperationException: A second operation was started on this context
                     instance before a previous operation completed.
```

- 🧨 **N+1 má v EF Core dvě tváře.** Bez lazy loadingu (výchozí stav) je navigace bez
  `Include` **prázdná**: žádná výjimka, jen špatný výsledek. „Opravíš" ji smyčkou s `Load()`
  nebo dotazem na zákazníka a máš 1 + N dotazů. S lazy loadingem (balíček Proxies,
  `virtual` navigace) dělá N+1 sám, potichu. Lék: `Include`, nebo projekce `Select`.
  U víc kolekcí najednou `AsSplitQuery()` proti kartézské explozi JOINu.
- 🧨 **`DbContext` mezi vlákny.** `Task.WhenAll` dvou dotazů na **jednom** kontextu
  spadne (výše). Paralelní práce = kontext na úlohu (`IDbContextFactory<T>`). Singleton
  služba, která si vezme scoped `DbContext`, je captive dependency (G4).
- ⚠️ Po neúspěšném `SaveChanges` zůstávají entity v trackeru jako `Added`; další
  `SaveChanges` je zkusí znovu. Entitu odpoj (`Entry(e).State = Detached`) nebo kontext zahoď.
- ⚠️ `EnsureCreated()` **není migrace**: vytvoří schéma do prázdné DB. V produkci migrace
  (SQL skript nebo bundle v deploy pipeline, ne `Migrate()` naslepo při startu víc instancí).
- **Testovací DB.** SQLite `DataSource=:memory:` je skutečný SQL engine: unique index, FK,
  transakce. Žije, dokud je otevřené spojení, takže ho otevřeš sám a předáš do `UseSqlite(connection)`.
  **EF InMemory provider** (`UseInMemoryDatabase`) je jen slovník: nezná constrainty ani
  transakce a LINQ nepřekládá na SQL. Test duplicitního e-mailu na něm projde i bez indexu.
  Microsoft ho na testy sám nedoporučuje. Nejvěrnější je stejný engine jako produkce (Testcontainers).

> Věta na pohovor: **„`DbContext` je scoped unit of work: jeden na request, není
> thread-safe, `SaveChanges` je jedna transakce. Čtení s `AsNoTracking`, relace přes
> `Include` nebo projekci, ať nemám N+1. Testy repozitáře pouštím na SQLite nebo
> Testcontainers, ne na InMemory provideru."**

## 7. Repozitář nad EF Core: debata v jedné kapitole

Klasická otázka: *„Proč repozitář, když `DbContext` už je repository + unit of work?"*

| Pro vlastní repozitář | Proti |
|---|---|
| service závisí na malém interface → unit test s fakem, bez DB | `DbSet` už je kolekce s dotazy; další vrstva často jen přeposílá |
| jedno místo pro překlad chyb DB (`DbUpdateException` → `EmailTakenException`) | generický `IRepository<T>` s `GetAll()` zabije `IQueryable` (filtr v paměti) |
| dotazy (stránkování, filtry) pojmenované a testované na jednom místě | vrácení `IQueryable` z repozitáře = abstrakce, která teče |
| výměna úložiště (EF → Dapper pro horké dotazy) | v CRUD službě je to obřad navíc |

Rozumná pozice na pohovor: **úzký repozitář podle use casu** (`FindPageAsync`,
`GetByEmailAsync`, `AddAsync`), ne generický `IRepository<T>`. Vrací materializovaná data
(`List<T>`), ne `IQueryable`. V malé službě klidně `DbContext` přímo v handleru
a integrační testy nad SQLite. Obě varianty obhájíš, když řekneš proč.

Kdo commituje: v jednoduché operaci (jeden insert) repozitář zavolá `SaveChangesAsync`.
Když operace sahá na víc repozitářů, sdílí **jeden scoped `DbContext`** a `SaveChangesAsync`
zavolá service na konci (to je ten unit of work). V Go je to `tx` předaný do repozitářů.

## 8. Stránkování

```csharp
var query = db.Users.AsNoTracking();
if (role is not null) query = query.Where(u => u.Role == role);   // filtr PŘED Count i Skip/Take

var total = await query.CountAsync(ct);                            // COUNT se stejným WHERE
var items = await query
    .OrderBy(u => u.Name).ThenBy(u => u.Id)                        // stabilní pořadí + tie-breaker
    .Skip((page - 1) * size)
    .Take(size)                                                    // → LIMIT @p OFFSET @p
    .ToListAsync(ct);
```

| Bez čeho | Co se pokazí |
|---|---|
| `OrderBy` před `Skip/Take` | SQL bez `ORDER BY` nemá definované pořadí: stránky se překrývají. EF zaloguje varování `RowLimitingOperationWithoutOrderByWarning` (example 04) |
| tie-breaker `ThenBy(Id)` | shodná jména se mezi dotazy přehazují → položka na dvou stránkách, jiná na žádné |
| strop `[Range(1, 100)]` na `size` | `?size=1000000` je DoS na vlastní databázi |
| whitelist řazení | `sort` je klíč (`"name"`, `"-name"`) přeložený `switch` výrazem na `OrderBy`; nikdy jméno sloupce z URL (řazení podle `PasswordHash`, SQL injection u raw SQL) |
| `CountAsync` se stejným filtrem | `total` nesedí k filtru |
| `AsNoTracking` | každá stránka plní change tracker; u dlouhého kontextu roste paměť |

Tvar odpovědi `{items, total, page, size}`. Stránka za koncem je `200` s `items: []`,
ne `404`. Validaci query udělá `[AsParameters] ListUsersQuery` s `[Range]` a `[AllowedValues]`
(public record, exercise). Offset vs cursor: offset umí skok na stránku a `total`, ale
hluboké stránky jsou 🐢 (DB přeskakuje řádky) a insert během listování posune položky.
Cursor (`WHERE (CreatedAt, Id) > (@c, @id) ORDER BY CreatedAt, Id LIMIT @n`) je 🚀 a stabilní,
ale jen „další". Na live coding stačí offset; řekni, že pro feed bys šel do cursoru
s neprůhledným tokenem.

**Dapper** v jednom odstavci: micro-ORM od Stack Overflow, extension metody nad
`IDbConnection` (`await conn.QueryAsync<User>("select * from users where role = @role", new { role })`).
Ty píšeš SQL, Dapper jen mapuje řádky na objekty: žádný tracking, žádné migrace, žádné
`Include`. Obdoba `sqlx`/`sqlc` v Go. Typicky vedle EF pro horké read dotazy a reporty;
parametry vždy přes `@param`, nikdy string interpolací.

## 9. Co říct na pohovoru o testech

| Vrstva | Co testuje | Čím | Kolik |
|---|---|---|---|
| unit | service a čisté funkce: pravidla, chybové větve | ruční fake repozitáře, `FakeTimeProvider` | nejvíc, běží v ms |
| integrační | repozitář a SQL (indexy, stránkování, překlad chyb) | SQLite `:memory:`, Testcontainers v CI | pár na repozitář |
| API | validace, status kódy, zapojení DI | TestServer: `App.Build` nebo `WebApplicationFactory` | happy path + chyby na endpoint |

**Zbývá pět minut. Co otestuju jako první:**

1. jednu happy path přes API (`POST` → 201 + `Location` → `GET` vrátí totéž): důkaz, že drží zapojení,
2. chybovou větev s doménovým pravidlem (409 duplicitní e-mail, 404 s doménovou hláškou),
3. jeden `[Theory]` na hranice validace (`size=0`, `size=101`, neznámá role).

A nahlas řekni, co bys přidal. **Co nemockuju:** testovaný kód, `DbContext` (mock nad
`DbSet` ověří jen to, že umím psát mock; radši SQLite), framework (testuju skrz něj
TestServerem), cizí typy (zabalím je do vlastního portu a fakuju ten).

## 10. Shrnutí — pravidla do kapsy

1. `[Fact]` = test, `[Theory]` + `InlineData`/`MemberData` = tabulka. `Assert.Equal(expected, actual)`.
2. `Assert.Throws<PřesnýTyp>`; u async vždy `await Assert.ThrowsAsync`.
3. `record` porovnáš `Equal`, `class` `Equivalent`; kolekce `Collection`/`Single`/`Empty`.
4. Nová instance třídy na test: setup v konstruktoru, úklid `Dispose`/`IAsyncLifetime`.
5. `IClassFixture` jen pro drahé a read-only věci. Třídy běží paralelně → žádný `static` stav.
6. Ruční fake za interface > mock. Mock jen na interakce.
7. Čas přes `TimeProvider`, v testu `FakeTimeProvider.Advance`; víc čekání injektuj jako parametr.
8. Appka z továrny na každý test, `configure` až po výchozích registracích; nebo
   `WebApplicationFactory<Program>` + `ConfigureTestServices`.
9. Validované DTO musí být `public`. Ověřuj status, tělo, hlavičky a klíč v `errors`.
10. `DbContext` je scoped, ne thread-safe; `SaveChanges` = jedna transakce; čtení `AsNoTracking`.
11. N+1: bez `Include` prázdná kolekce, se smyčkou 1 + N dotazů. Lék `Include` nebo `Select`.
12. Stránkování: filtr → `CountAsync` → `OrderBy` + tie-breaker → `Skip/Take`; strop size, whitelist sort.
13. Testovací DB: SQLite `:memory:` (otevřené spojení), ne InMemory provider. Unikátnost hlídá index.

Dál: [`drills/`](drills/README.md) (6 drillů z prázdné stránky, v prvním a posledním píšeš testy ty)
a [`exercise/`](exercise/README.md) (Users API nad EF Core se stránkováním a testy všech vrstev, 45 min).

---

## Kontrolní otázky

1. Test API registruje v `configure` fake repozitář, ale endpoint dál vrací data
   z in-memory implementace. Navíc test „prázdný title → 400" dostává 201. Jaké dvě
   chyby jsou v `App.Build` a v DTO a jak je opravíš? Jak bys totéž vyměnil
   ve `WebApplicationFactory<Program>` a proč právě v `ConfigureTestServices`?
2. Endpoint vrací zákazníky s počtem objednávek. Bez `Include` vrací všude 0, s opravou
   ve smyčce trvá stránka sekundy. Vysvětli obojí, kolik SQL dotazů každá varianta
   pošle a jak to napíšeš správně. Co by se změnilo se zapnutým lazy loadingem?
3. Přijde `GET /users?page=3&size=500&sort=passwordHash`. Popiš, co se má stát, a kde
   v kódu: validace, whitelist řazení, `OrderBy` před `Skip/Take`, `total`. Proč by test
   tohoto repozitáře nad EF InMemory providerem mohl projít, i když produkce na unique
   indexu nebo řazení selže?
