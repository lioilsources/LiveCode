# C# + ASP.NET Core cheatsheet — tvary naslepo

> Večer před pohovorem: přečti, zavři, napiš sekce 5, 6, 8 a 9 z hlavy. Nic nového.
> Všechny úryvky jsou ověřené na .NET 10 (C# 14, ASP.NET Core 10); stavové kódy
> v sekcích 6 a 7 pocházejí ze skutečného běhu přes TestServer.

## 1. Typy a data — 10 tvarů

```csharp
// record = class s rovností podle hodnot; record struct = hodnota (≈ Go struct)
public readonly record struct Money(decimal Amount, string Currency);
var a = new Money(100, "CZK");
var b = a with { Amount = 200 };                        // kopie se změnou ≈ Python replace()
bool same = a == new Money(100, "CZK");                 // True
public class PointC { public int X { get; init; } }
bool sameRef = new PointC { X = 1 } == new PointC { X = 1 };   // False — class = reference 🧨

public sealed class Order
{
    public required string Id { get; init; }           // required → musí být v inicializátoru
    public required long TotalCents
    {
        get;
        init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }                                                   // `field` = C# 14 auto-backing field
    public List<string> Lines { get; init; } = [];      // collection expression
    public string? Note { get; set; }                   // nullable reference type
}
var o = new Order { Id = "o1", TotalCents = 500 };

// sealed hierarchie ≈ union / Go type switch
public abstract record Event;
public sealed record Created(string Id) : Event;
public sealed record Paid(long AmountCents) : Event;
public sealed record Refunded(string Id, string Reason) : Event;

int[] nums = [1, 2, 3];
List<string> names = ["a", "b"];
int[] all = [..nums, 4];                                // spread
static (int Min, int Max) MinMax(int[] xs) => (xs.Min(), xs.Max());
var (min, max) = MinMax(nums);                          // tuple ≈ Go více návratových hodnot

string? maybe = null;
int len = maybe?.Length ?? -1;                          // -1
static int Length(string? s) => s is null ? 0 : s.Length;   // `is null`: `==` jde přetížit
```

**NRT jsou jen varování.** `string?` vs `string` hlídá kompilátor, za běhu tam `null`
klidně být může (JSON, reflexe, `null!`). Vstup na hranici se validuje, ne anotuje.
Starší kód: NRT vypnuté, všude `string` a `if (x == null)`.

## 2. Třída — tvar každé služby

```csharp
public interface IClock { DateTimeOffset Now { get; } }    // explicitní interface, ne strukturální jako v Go

public sealed class SessionService(IClock clock, TimeSpan ttl)   // primary constructor = DI přes konstruktor
{
    private readonly Dictionary<string, DateTimeOffset> _sessions = [];   // stav instance

    public void Start(string sid) => _sessions[sid] = clock.Now + ttl;
    public bool IsValid(string sid) => _sessions.TryGetValue(sid, out var exp) && clock.Now < exp;
}

public static class StringExtensions                        // extension metoda: „přilepená" na cizí typ
{
    public static string Shout(this string s) => s.Trim().ToUpperInvariant() + "!";
}
"  hello ".Shout();                                         // "HELLO!"

static string Describe(Event e) => e switch
{
    Created(var id) => $"created {id}",                     // poziční pattern
    Paid { AmountCents: > 1000 } => "big payment",          // property pattern + relační
    Paid p => $"paid {p.AmountCents}",
    Refunded(_, var reason) => $"refunded: {reason}",
    _ => throw new ArgumentOutOfRangeException(nameof(e)),  // u tříd kompilátor úplnost nedokáže
};
static string Classify(int n) => n switch { < 0 => "neg", 0 => "zero", < 100 => "small", _ => "big" };
```

Parametr primary constructoru je **zachycená proměnná**, ne `readonly` pole: jde
přepsat. Kdo chce `readonly`, napíše `private readonly IClock _clock = clock;`.

## 3. Chyby

```csharp
public sealed class NotFoundException(string entity, string id) : Exception($"{entity} {id} not found")
{
    public string Entity { get; } = entity;
}
public sealed class ConfigException(string message, Exception? inner = null) : Exception(message, inner);

static int LoadPort(Dictionary<string, string> raw)
{
    try { return int.Parse(raw["port"]); }
    catch (Exception e) when (e is KeyNotFoundException or FormatException)   // filtr `when`
    {
        throw new ConfigException("invalid port", e);       // ≈ fmt.Errorf("%w") → e.InnerException
    }
}

try { repo.Get("x"); }
catch (NotFoundException e) when (e.Entity == "Todo") { /* … */ }   // nesedí-li when, letí dál
catch (Exception) { log(); throw; }        // `throw;` zachová stack, `throw e;` ho zahodí 🧨

using (var tx = new Tx()) { /* … */ }      // Dispose() i při výjimce ≈ defer
using var conn = OpenConnection();         // using deklarace: Dispose na konci bloku
await using var stream = OpenAsync();      // IAsyncDisposable

// Result<T>: očekávaný neúspěch (validace, parsování) není výjimka
public readonly record struct Result<T>(T? Value, string? Error)
{
    public bool IsOk => Error is null;
    public static Result<T> Ok(T value) => new(value, null);
    public static Result<T> Fail(string error) => new(default, error);
}
static Result<int> ParseAge(string s) =>
    int.TryParse(s, out var n) && n >= 0 ? Result<int>.Ok(n) : Result<int>.Fail($"invalid age '{s}'");

var r = ParseAge("42");
var text = r is { IsOk: true, Value: var v } ? $"ok {v}" : $"err {r.Error}";
```

Pravidlo: **výjimka = bug nebo nedostupná infrastruktura**, `TryXxx` / `Result` =
očekávaný neúspěch. Výjimky nejsou v signatuře a jsou drahé.

## 4. Kolekce a LINQ — pasti

```csharp
var d = new Dictionary<string, int> { ["a"] = 1 };
_ = d["zzz"];                          // KeyNotFoundException 🧨 (Go vrátí nulovou hodnotu)
d.TryGetValue("zzz", out var n);       // false, n = 0
d.GetValueOrDefault("zzz", 7);         // 7
d["b"] = d.GetValueOrDefault("b") + 1; // počítadlo; zápis přes indexer klíč přidá

var src = new List<int> { 1, 2, 3 };
var q = src.Where(x => x > 1);         // NIC neproběhlo — deferred execution
src.Add(10);
q.Count();                             // 3 — dotaz běží až teď, nad aktuálním listem
var snap = src.Where(x => x > 1).ToList();   // snímek; dál se nemění
// Select se side effectem + 2× Count() → lambda proběhne 2× (5 prvků = 10 volání) 🧨

src.First(x => x > 100);               // InvalidOperationException: Sequence contains no matching element
src.FirstOrDefault(x => x > 100);      // 0 — default(int), ne null 🧨
src.Single(x => x > 1);                // InvalidOperationException: Sequence contains more than one matching element
// Single = „má být právě jeden" (id, unikátní klíč); First = „chci jen první"

record User(string Name, string Team, int Score);
users.GroupBy(u => u.Team).ToDictionary(g => g.Key, g => g.Count());   // {dev=2, ops=1}
users.OrderByDescending(u => u.Score).ThenBy(u => u.Name);              // NE dvakrát OrderBy 🧨
users.ToDictionary(u => u.Team);       // duplicitní klíč → ArgumentException 🧨
_ = users.ToLookup(u => u.Team)["nope"];   // prázdná sekvence, žádná výjimka
words.CountBy(w => w).OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Take(2);  // top-k (.NET 9+)

foreach (var x in list) if (x == 2) list.Remove(x);
// InvalidOperationException: Collection was modified; enumeration operation may not execute.
list.RemoveAll(x => x == 2);           // správně
Array.Sort(arr);                       // na místě, vrací void; LINQ OrderBy vrací nový výčet
```

EF Core dotaz je taky `IQueryable`: **každý výčet = nový SQL dotaz**. Jednou
`ToListAsync()` a dál pracuj s listem.

## 5. Async — vzory

```csharp
// sekvenčně vs souběžně (5× Task.Delay(20)): ~110 ms vs ~22 ms
foreach (var id in ids) seq.Add(await GetAsync(id, ct));                 // 🐢
int[] par = await Task.WhenAll(ids.Select(id => GetAsync(id, ct)));      // 🚀 pořadí zachováno

// await WhenAll vyhodí JEN PRVNÍ výjimku; všechny jsou v all.Exception.InnerExceptions
var all = Task.WhenAll(tasks);
try { await all; }
catch { var errors = all.Exception!.InnerExceptions; }
var ok = tasks.Where(t => t.IsCompletedSuccessfully).Select(t => t.Result).ToList();   // „allSettled"

// errgroup.WithContext: první chyba zruší ostatní
static async Task<TOut[]> AllOrNothing<TIn, TOut>(
    IEnumerable<TIn> items, Func<TIn, CancellationToken, Task<TOut>> fn, CancellationToken ct)
{
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    var tasks = items.Select(async item =>
    {
        try { return await fn(item, cts.Token); }
        catch { cts.Cancel(); throw; }            // zrušené sourozence WhenAll nehlásí jako chybu
    }).ToArray();                                 // ToArray → všechny tasky startují HNED
    return await Task.WhenAll(tasks);
}

// pool ≈ errgroup.SetLimit
static async Task<TOut[]> MapWithConcurrency<TIn, TOut>(
    IReadOnlyList<TIn> items, int limit, Func<TIn, CancellationToken, Task<TOut>> fn, CancellationToken ct = default)
{
    using var sem = new SemaphoreSlim(limit);
    var tasks = items.Select(async item =>
    {
        await sem.WaitAsync(ct);
        try
        {
            ct.ThrowIfCancellationRequested();    // slot mohl uvolnit právě zrušený worker
            return await fn(item, ct);
        }
        finally { sem.Release(); }
    });
    return await Task.WhenAll(tasks);             // výsledky v pořadí vstupu
}
await Parallel.ForEachAsync(ids, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct },
    async (id, token) => await ProcessAsync(id, token));                 // totéž bez výsledků

// timeout, který práci OPRAVDU zruší (≈ context.WithTimeout)
static async Task<T> WithTimeout<T>(Func<CancellationToken, Task<T>> fn, TimeSpan timeout, CancellationToken ct)
{
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
    cts.CancelAfter(timeout);
    try { return await fn(cts.Token); }
    catch (OperationCanceledException) when (!ct.IsCancellationRequested)   // můj timeout, ne volajícího
    { throw new TimeoutException($"timed out after {timeout}"); }
}
await SlowAsync(ct).WaitAsync(TimeSpan.FromSeconds(2));   // TimeoutException, ALE SlowAsync běží dál 🧨

// Channel worker pool (bounded = backpressure)
var channel = Channel.CreateBounded<int>(capacity: 10);
var consumers = Enumerable.Range(0, workers).Select(async _ =>
{
    await foreach (var job in channel.Reader.ReadAllAsync(ct))
        results.Add(job * job);                   // results = ConcurrentBag<int>
}).ToArray();
foreach (var job in jobs) await channel.Writer.WriteAsync(job, ct);
channel.Writer.Complete();                        // ≈ close(ch) — jinak ReadAllAsync nikdy neskončí
await Task.WhenAll(consumers);

// retry s exponenciálním backoffem; čas injektovaný → test s FakeTimeProvider nečeká
static async Task<T> RetryAsync<T>(
    Func<CancellationToken, Task<T>> fn, int retries, TimeSpan baseDelay, TimeProvider time, CancellationToken ct)
{
    for (var attempt = 0; ; attempt++)
    {
        try { return await fn(ct); }
        catch (Exception e) when (e is not OperationCanceledException && attempt < retries)
        { await Task.Delay(baseDelay * Math.Pow(2, attempt), time, ct); }
    }
}

// v `lock` nejde await → pro async kód SemaphoreSlim(1, 1)
private readonly Lock _gate = new();              // .NET 9+ typ Lock; starší kód: object
public void Inc() { lock (_gate) _value++; }
```

- `CancelAfter` → `TaskCanceledException` (potomek `OperationCanceledException`); chytej vždy `OperationCanceledException`.
- `Task` startuje **hned** (eager); `async` metoda běží synchronně do prvního `await`.
- `.Result` / `.Wait()` blokuje vlákno a balí chybu do `AggregateException`; se
  SynchronizationContextem (starý ASP.NET, UI) deadlock. `async void` jen pro event handlery.
- Polly (retry, circuit breaker) na pohovoru zmiň; kód výš je to, co dělá uvnitř.

## 6. ASP.NET Core minimal API — DTO, service, endpointy, App

```csharp
// DTO = record; AddValidation() čte DataAnnotations → 400 ProblemDetails s `errors`
public record CreateTodo(
    [property: Required, StringLength(100)] string Title,
    [property: Range(1, 5)] int Priority = 1);
public record UpdateTodo([property: Required, StringLength(100)] string Title, bool Done);
public record TodoOut(int Id, string Title, int Priority, bool Done, DateTimeOffset CreatedAt);

public interface ITodoService
{
    TodoOut Create(CreateTodo data);
    TodoOut? Get(int id);
    IReadOnlyList<TodoOut> List(int limit, int offset);
    TodoOut? Update(int id, UpdateTodo data);
    bool Delete(int id);
}

public sealed class InMemoryTodoService(TimeProvider time) : ITodoService
{
    private readonly ConcurrentDictionary<int, TodoOut> _todos = new();   // singleton → thread-safe
    private int _nextId;

    public TodoOut Create(CreateTodo data)
    {
        var todo = new TodoOut(Interlocked.Increment(ref _nextId), data.Title.Trim(),
                               data.Priority, false, time.GetUtcNow());
        return _todos[todo.Id] = todo;
    }
    public TodoOut? Get(int id) => _todos.GetValueOrDefault(id);
    public IReadOnlyList<TodoOut> List(int limit, int offset) =>
        [.. _todos.Values.OrderBy(t => t.Id).Skip(offset).Take(limit)];
    public TodoOut? Update(int id, UpdateTodo data) =>
        _todos.TryGetValue(id, out var old) ? _todos[id] = old with { Title = data.Title.Trim(), Done = data.Done } : null;
    public bool Delete(int id) => _todos.TryRemove(id, out _);
}

public static class TodoEndpoints
{
    public static RouteGroupBuilder MapTodos(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/todos").WithTags("todos");     // ≈ APIRouter(prefix=…) / Nest controller
        g.MapGet("/", (ITodoService svc, int limit = 20, int offset = 0) =>
            TypedResults.Ok(svc.List(Math.Clamp(limit, 1, 100), Math.Max(offset, 0))));
        g.MapGet("/{id:int}", Results<Ok<TodoOut>, NotFound> (int id, ITodoService svc) =>
            svc.Get(id) is { } t ? TypedResults.Ok(t) : TypedResults.NotFound());
        g.MapPost("/", (CreateTodo body, ITodoService svc) =>
        {
            var t = svc.Create(body);
            return TypedResults.Created($"/todos/{t.Id}", t);   // 201 + Location
        });
        g.MapPut("/{id:int}", Results<Ok<TodoOut>, NotFound> (int id, UpdateTodo body, ITodoService svc) =>
            svc.Update(id, body) is { } t ? TypedResults.Ok(t) : TypedResults.NotFound());
        g.MapDelete("/{id:int}", Results<NoContent, NotFound> (int id, ITodoService svc) =>
            svc.Delete(id) ? TypedResults.NoContent() : TypedResults.NotFound());
        return g;
    }
}

public static class App                                   // ≈ create_app(): čerstvý stav pro každý test
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ITodoService, InMemoryTodoService>();
        configure?.Invoke(builder);          // až PO výchozích registracích → test je přebije

        var app = builder.Build();
        app.UseExceptionHandler();           // nezachycená výjimka → 500 ProblemDetails
        app.UseStatusCodePages();            // prázdné 4xx → ProblemDetails tělo
        app.MapTodos();
        return app;
    }
}
```

`Results<A, B>` u lambdy chce explicitní návratový typ (`Results<…> (int id) => …`).
Ověřené chování (System.Text.Json s webovými defaulty):

| Request | Výsledek |
|---|---|
| `{"title":"  milk "}` | 201, `Location: /todos/1`, `title` = `"milk"`, výstup camelCase |
| `{"title":""}` / `"priority":9` | 400, `errors: {"Title": [...], "Priority": [...]}` |
| `"priority":"2"` | 201 — čísla ze stringu projdou 🧨 |
| neznámé pole `"nope":1`, klíč `"TITLE"` | 201 — ignoruje se, jména bez ohledu na velikost |
| rozbitý JSON, žádné tělo, `?limit=x` | 400 (bez `UseStatusCodePages` s prázdným tělem) |
| `/todos/abc` na `{id:int}` | 404, ne 400 |

| Lifetime | Kdy | Past |
|---|---|---|
| `AddSingleton` | stav appky, cache, klienti, `TimeProvider` | musí být thread-safe |
| `AddScoped` | jeden HTTP request: `DbContext`, unit of work | scoped v singletonu = **captive dependency** 🧨 |
| `AddTransient` | lehké bezstavové pomocníky | nová instance při každém resolve |

Captive dependency odhalí `ValidateScopes`/`ValidateOnBuild`, a ty jsou zapnuté
**jen v Development** (ověřeno: Production ji tiše vyřeší, Development spadne v
`Build()`). Mimo request si scope vyrob: `using var scope = sp.CreateScope();`.
Starší kód: `Startup.cs` + controllery (`[ApiController]`, `ActionResult<T>`),
Newtonsoft.Json, FluentValidation.

## 7. Pipeline (pořadí!) a kde vzniká který status

```
UseExceptionHandler          výjimka z čehokoli dál → IExceptionHandler (např. 404), jinak 500
  UseStatusCodePages         prázdná chybová odpověď dostane ProblemDetails tělo
    app.Use(...)             tvůj middleware: vidí VŠECHNO, i 404 a 405
      routing (implicitní)   žádná routa / `{id:int}` nesedí → 404; cesta sedí, metoda ne → 405
                             404 a 405 vyhrají nad 401: endpoint nemá auth metadata
      UseAuthentication      jen PŘEČTE identitu, sám nic neodmítá
      UseAuthorization       RequireAuthorization: anonym / špatný klíč → 401, chybí role → 403
                             401/403 vyhrají nad 400: tělo se ještě nečetlo
        endpoint
          binding            rozbitý JSON, chybí tělo, `?page=x` → 400 (filtry neběží)
          AddValidation      DataAnnotations → 400 s `errors` (moje filtry neběží)
          endpoint filtry    group → endpoint, obal kolem handleru
          handler            TypedResults.NotFound() → 404; throw → zpět do UseExceptionHandler
```

Pořadí `app.Use…` = pořadí pipeline: první registrovaný je **vnější** (ve FastAPI
naopak). Obdoby: middleware = Go `http.Handler` wrapper, `RequireAuthorization` =
Nest guard, endpoint filtr = interceptor, `IExceptionHandler` = exception filter.

## 8. Middleware, filtr, exception handler, auth, options, BackgroundService

```csharp
// middleware: request id do odpovědi (OnStarting → i na 404 a 500)
app.Use(async (ctx, next) =>
{
    var rid = ctx.Request.Headers["X-Request-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
    ctx.Response.OnStarting(() => { ctx.Response.Headers["X-Request-Id"] = rid; return Task.CompletedTask; });
    await next(ctx);
});

// endpoint filtr ≈ Nest interceptor: vidí argumenty i výsledek handleru
public sealed class TimingFilter(ILogger<TimingFilter> log) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var start = TimeProvider.System.GetTimestamp();
        var result = await next(ctx);
        log.LogInformation("{Path} took {Ms} ms", ctx.HttpContext.Request.Path,
            TimeProvider.System.GetElapsedTime(start).TotalMilliseconds);
        return result;
    }
}

// doménová výjimka → HTTP na jednom místě; false = „není moje" → 500
public sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        if (ex is not NotFoundException) return false;
        ctx.Response.StatusCode = StatusCodes.Status404NotFound;
        return await problems.TryWriteAsync(new ProblemDetailsContext { HttpContext = ctx, Exception = ex,
            ProblemDetails = new ProblemDetails { Title = "Not found", Detail = ex.Message, Status = 404 } });
    }
}

public sealed class AuthOptions                         // options pattern: typovaný config
{
    public const string Section = "Auth";
    [Required] public string AdminKey { get; set; } = "";
    [Required] public string ReaderKey { get; set; } = "";
}

// API klíč: NoResult = anonym, Fail = špatný klíč (obojí → 401 při RequireAuthorization)
public sealed class ApiKeyHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    IOptions<AuthOptions> auth)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiKey";          // ne `Scheme`: to už je property předka

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var key))
            return Task.FromResult(AuthenticateResult.NoResult());
        string? role = key.ToString() == auth.Value.AdminKey ? "admin"
                     : key.ToString() == auth.Value.ReaderKey ? "reader" : null;
        if (role is null)
            return Task.FromResult(AuthenticateResult.Fail("invalid API key"));
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, role), new Claim(ClaimTypes.Role, role)], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}

public sealed class TickWorker(TickCounter counter, TimeProvider time) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(10), time);   // TimeProvider → testovatelné
        while (await timer.WaitForNextTickAsync(stoppingToken))
            Interlocked.Increment(ref counter.Ticks);
    }
}

// registrace v App.Build
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddHostedService<TickWorker>();
builder.Services.AddOptions<AuthOptions>()
    .BindConfiguration(AuthOptions.Section)              // Auth:AdminKey, env Auth__AdminKey
    .ValidateDataAnnotations()
    .ValidateOnStart();                                  // chybí klíč → StartAsync hodí OptionsValidationException
builder.Services.AddAuthentication(ApiKeyHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, ApiKeyHandler>(ApiKeyHandler.SchemeName, null);
builder.Services.AddAuthorizationBuilder().AddPolicy("admin", p => p.RequireRole("admin"));

app.UseAuthentication();
app.UseAuthorization();
app.MapGet("/health", () => TypedResults.Ok("ok")).AllowAnonymous();
var todos = app.MapGroup("/todos").RequireAuthorization().AddEndpointFilter<TimingFilter>();
todos.MapPost("/", Create).RequireAuthorization("admin");          // reader-key → 403
```

| Potřebuju… | Použij |
|---|---|
| header / logování / request id na všechno | middleware (`app.Use`) |
| „kdo jsi?" / „smíš?" | authentication handler / `RequireAuthorization(policy)` |
| obalit handler: čas, argumenty, výsledek | endpoint filtr |
| doménová výjimka → HTTP | `IExceptionHandler` |
| config s validací při startu | `AddOptions<T>().BindConfiguration().ValidateOnStart()` |
| práce na pozadí po dobu života appky | `BackgroundService` |

`IOptions<T>` = hodnota spočtená jednou (singleton), `IOptionsSnapshot<T>` = per
request, `IOptionsMonitor<T>` = živé změny. JWT (`AddJwtBearer`) má stejný tvar
s hotovým handlerem.

## 9. Testy — xUnit, TestServer, FakeTimeProvider, EF Core

```csharp
public sealed class TodoApiTests : IAsyncLifetime          // nová instance třídy pro KAŽDÝ test
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = App.Build(b =>
        {
            b.WebHost.UseTestServer();                      // ≈ httptest.NewServer, bez sítě
            b.Logging.ClearProviders();
            b.Services.AddSingleton<TimeProvider>(_time);   // poslední registrace vyhrává
        });
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Create_ValidBody_Returns201WithLocation()
    {
        _time.Advance(TimeSpan.FromHours(1));               // čas posouvá test, nikdo nečeká
        var res = await _client.PostAsJsonAsync("/todos", new { title = "  milk " });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal("/todos/1", res.Headers.Location?.OriginalString);
        var todo = await res.Content.ReadFromJsonAsync<TodoOut>();
        Assert.NotNull(todo);
        Assert.Equal("milk", todo.Title);
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 1, 0, 0, TimeSpan.Zero), todo.CreatedAt);
    }

    [Theory]                                                // ≈ Go table-driven test
    [InlineData("""{"title":"ok"}""", HttpStatusCode.Created)]
    [InlineData("""{"title":""}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"title":"x","priority":9}""", HttpStatusCode.BadRequest)]
    [InlineData("""{"title":""", HttpStatusCode.BadRequest)]
    public async Task Create_Validates(string json, HttpStatusCode expected)
    {
        var res = await _client.PostAsync("/todos", new StringContent(json, Encoding.UTF8, "application/json"));
        Assert.Equal(expected, res.StatusCode);
    }
}

// WebApplicationFactory: appka s klasickým Program.cs (+ `public partial class Program;`)
public sealed class ProgramTests(WebApplicationFactory<Program> factory)
    : IClassFixture<WebApplicationFactory<Program>>         // jedna appka pro celou třídu
{
    [Fact]
    public async Task Hello_UsesReplacedService()
    {
        var client = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IGreeter>();                        // ≈ dependency_overrides / overrideProvider
            s.AddSingleton<IGreeter, FakeGreeter>();
        })).CreateClient();
        Assert.Equal("fake", await client.GetStringAsync("/hello"));
    }

    private sealed class FakeGreeter : IGreeter { public string Greet() => "fake"; }
}

// EF Core + SQLite in-memory: DB žije, dokud je otevřené spojení
public sealed class Item { public int Id { get; set; } public required string Name { get; set; } }
public sealed class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<Item> Items => Set<Item>();
}

public sealed class DbTests
{
    [Fact]
    public async Task SaveAndQuery_InFreshContext()
    {
        await using var conn = new SqliteConnection("DataSource=:memory:");
        await conn.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDb>().UseSqlite(conn).Options;
        await using (var db = new AppDb(options))
        {
            await db.Database.EnsureCreatedAsync();
            db.Items.Add(new Item { Name = "a" });
            await db.SaveChangesAsync();
        }
        await using var read = new AppDb(options);          // nový context = žádná tracking cache
        Assert.Equal(["a"], await read.Items.AsNoTracking().Select(i => i.Name).ToListAsync());
    }
}
```

Fake (ručně psaná třída za interface) > mock. Moq / NSubstitute a FluentAssertions
v praxi uvidíš; na pohovoru stačí říct, že je znáš. `UseInMemoryDatabase` není
relační (žádné constrainty ani transakce), SQLite in-memory je věrnější.

## 10. Věty na pohovor

- *„`class` je reference, `struct` hodnota, `record` je class s rovností podle hodnot. NRT jsou jen varování kompilátoru."*
- *„Výjimka je pro bug nebo nedostupnou infrastrukturu, `TryXxx` a `Result` pro očekávaný neúspěch. Znovu vyhazuju `throw;`, ne `throw ex;`."*
- *„LINQ je líný: dotaz běží při výčtu, takže výsledek materializuju jednou přes `ToList`."*
- *„`Task` startuje hned. `await Task.WhenAll` vyhodí první výjimku, všechny jsou v `Exception.InnerExceptions`."*
- *„`CancellationToken` je Go `context`: předávám ho všude a timeout dělám přes linked `CancellationTokenSource` s `CancelAfter`."*
- *„Souběžnost omezuju `SemaphoreSlim` nebo `Parallel.ForEachAsync`. `WhenAll` nad deseti tisíci položkami je deset tisíc requestů naráz."*
- *„Nikdy `.Result` ani `async void`. Blokování vlákna vyčerpá thread pool a ve starém ASP.NET vede k deadlocku."*
- *„Singleton je pro stav appky, scoped pro request a `DbContext`. Scoped v singletonu je captive dependency."*
- *„Pořadí `app.Use…` je pořadí pipeline: exception handler, routing, autentizace, autorizace, binding, validace, filtry, handler."*
- *„401 neví, kdo jsem. 403 to ví a nepustí mě. Nevalidní vstup je v ASP.NET Core 400 s ProblemDetails, ne 422 jako ve FastAPI."*
- *„Čas injektuju přes `TimeProvider` a v testu ho posouvám `FakeTimeProvider`em. Appku stavím přes `App.Build`, každý test má vlastní TestServer."*
