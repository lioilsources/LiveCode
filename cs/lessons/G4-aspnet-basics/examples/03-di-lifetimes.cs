#:package Microsoft.AspNetCore.TestHost
// DI lifetimes: singleton / scoped / transient, in-memory store ve špatném lifetimu,
// captive dependency 🧨 a ValidateScopes, na konci blokující handler a thread pool.
//   dotnet run lessons/G4-aspnet-basics/examples/03-di-lifetimes.cs
using System.Diagnostics;
using Microsoft.AspNetCore.TestHost;

WebApplicationBuilder NewBuilder(string environment = "Production")
{
    var b = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
    b.WebHost.UseTestServer();
    b.Logging.ClearProviders();
    return b;
}

// --- 1) tři lifetimes: kolik instancí vznikne za dva requesty -----------------
{
    var b = NewBuilder();
    b.Services.AddSingleton<SingletonDep>();   // jedna na celou appku (container)
    b.Services.AddScoped<ScopedDep>();         // jedna na request (scope = request)
    b.Services.AddTransient<TransientDep>();   // nová při každém resolve
    await using var app = b.Build();
    // dva parametry stejného typu: ukáže, jestli v rámci jednoho requestu dostanu tutéž instanci
    app.MapGet("/ids", (SingletonDep s1, SingletonDep s2, ScopedDep sc1, ScopedDep sc2, TransientDep t1, TransientDep t2) =>
        $"singleton {s1.Id}/{s2.Id}  scoped {sc1.Id}/{sc2.Id}  transient {t1.Id}/{t2.Id}");
    await app.StartAsync();
    var c = app.GetTestClient();
    Console.WriteLine("1) request 1: " + await c.GetStringAsync("/ids"));
    Console.WriteLine("   request 2: " + await c.GetStringAsync("/ids"));
}

// --- 2) 🧨 store jako scoped: každý request má vlastní, prázdný -----------------
foreach (var singleton in new[] { false, true })
{
    var b = NewBuilder();
    if (singleton) b.Services.AddSingleton<TodoStore>();
    else b.Services.AddScoped<TodoStore>();    // ≈ FastAPI Depends(TodoService): nový na každý request
    await using var app = b.Build();
    app.MapPost("/todos", (TodoStore store) => store.Add("buy milk"));
    app.MapGet("/todos", (TodoStore store) => store.All());
    await app.StartAsync();
    var c = app.GetTestClient();
    await c.PostAsync("/todos", null);
    Console.WriteLine($"2) {(singleton ? "AddSingleton" : "AddScoped   ")}: POST, pak GET → {await c.GetStringAsync("/todos")}");
}

// --- 3) 🧨 captive dependency: singleton drží scoped službu ---------------------
foreach (var environment in new[] { "Production", "Development" })
{
    try
    {
        var b = NewBuilder(environment);
        b.Services.AddScoped<ScopedDep>();
        b.Services.AddSingleton<ReportCache>();   // ReportCache(ScopedDep) – singleton chytil scoped
        await using var app = b.Build();          // Development: ValidateOnBuild spadne tady
        app.MapGet("/captive", (ReportCache cache, ScopedDep current) =>
            $"cache drží {cache.Dep.Id}, request má {current.Id}");
        await app.StartAsync();
        var c = app.GetTestClient();
        Console.WriteLine($"3) {environment}: {await c.GetStringAsync("/captive")}");
        Console.WriteLine($"   {environment}: {await c.GetStringAsync("/captive")}");
    }
    catch (AggregateException e)
    {
        Console.WriteLine($"3) {environment}: {e.InnerExceptions[0].Message}");
    }
}

// --- 4) totéž v Production, kontrola zapnutá ručně (tvar pro testy) ------------
try
{
    var b = NewBuilder();
    b.Host.UseDefaultServiceProvider(o =>
    {
        o.ValidateScopes = true;   // scoped z root provideru / ze singletonu → výjimka
        o.ValidateOnBuild = true;  // celý graf zkontroluje už v Build()
    });
    b.Services.AddScoped<ScopedDep>();
    b.Services.AddSingleton<ReportCache>();
    b.Build();
}
catch (AggregateException e)
{
    Console.WriteLine($"4) forced: {e.InnerExceptions[0].GetType().Name}");
}

// --- 5) scoped služba mimo request: vytvoř si scope sám ------------------------
{
    var b = NewBuilder("Development");
    b.Services.AddScoped<ScopedDep>();
    await using var app = b.Build();
    try { app.Services.GetRequiredService<ScopedDep>(); }
    catch (InvalidOperationException e) { Console.WriteLine($"5) root: {e.Message}"); }
    using var scope = app.Services.CreateScope();   // tvar pro BackgroundService, seed dat, testy
    Console.WriteLine($"   scope: {scope.ServiceProvider.GetRequiredService<ScopedDep>().GetType().Name} ok");
}

// --- 6) blokující handler: žádný event loop, ale thread pool se vyčerpá --------
foreach (var kind in new[] { "sleep", "delay" })
{
    var b = NewBuilder();
    await using var app = b.Build();
    app.MapGet("/sleep", () => { Thread.Sleep(200); return "ok"; });                  // blokuje vlákno
    app.MapGet("/delay", async () => { await Task.Delay(200); return "ok"; });        // vlákno vrátí
    await app.StartAsync();
    var c = app.GetTestClient();
    var sw = Stopwatch.StartNew();
    await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => c.GetStringAsync("/" + kind)));
    Console.WriteLine($"6) 100× /{kind} po 200 ms: {sw.ElapsedMilliseconds} ms");
}

public abstract class Dep
{
    static int _counter;
    public int Id { get; } = Interlocked.Increment(ref _counter);
}
public class SingletonDep : Dep;
public class ScopedDep : Dep;
public class TransientDep : Dep;

public class ReportCache(ScopedDep dep)
{
    public ScopedDep Dep => dep;
}

public class TodoStore
{
    readonly List<string> _items = [];
    readonly Lock _lock = new();   // singleton = sdílený mezi souběžnými requesty → zámek

    public int Add(string title)
    {
        lock (_lock) { _items.Add(title); return _items.Count; }
    }

    public string[] All()
    {
        lock (_lock) return [.. _items];
    }
}

// Výstup (část 6 je časování: jeden běh na 8 jádrech, u tebe jiná čísla):
// 1) request 1: singleton 1/1  scoped 2/2  transient 3/4
//    request 2: singleton 1/1  scoped 5/5  transient 6/7
// 2) AddScoped   : POST, pak GET → []
// 2) AddSingleton: POST, pak GET → ["buy milk"]
// 3) Production: cache drží 8, request má 9
//    Production: cache drží 8, request má 10
// 3) Development: Error while validating the service descriptor 'ServiceType: ReportCache Lifetime: Singleton ImplementationType: ReportCache': Cannot consume scoped service 'ScopedDep' from singleton 'ReportCache'.
// 4) forced: InvalidOperationException
// 5) root: Cannot resolve scoped service 'ScopedDep' from root provider.
//    scope: ScopedDep ok
// 6) 100× /sleep po 200 ms: 2432 ms
// 6) 100× /delay po 200 ms: 206 ms
