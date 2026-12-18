#:package Microsoft.AspNetCore.TestHost
// Example 03 — chyby (IExceptionHandler + ProblemDetails), options a konfigurace,
// BackgroundService s frontou, scoped služba v singletonu, Items vs AsyncLocal.
//
//   cd cs && dotnet run lessons/G5-aspnet-pipeline/examples/03-errors-options-hosted.cs
//
// Pět krátkých scén, každá staví vlastní appku na TestServeru.
using System.ComponentModel.DataAnnotations;
using System.Threading.Channels;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Options;

await ErrorsScene();
await OptionsScene();
await HostedServiceScene();
CaptiveDependencyScene();
await RequestDataScene();

// ── 1. doménové výjimky → ProblemDetails na jednom místě ──────────────────
static async Task ErrorsScene()
{
    Console.WriteLine("── 1. chyby ──");
    var builder = WebApplication.CreateBuilder();
    builder.WebHost.UseTestServer();
    builder.Logging.ClearProviders();
    builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
    {
        // běží pro KAŽDÝ ProblemDetails: výjimky, validace, status code pages
        ctx.ProblemDetails.Extensions["requestId"] = ctx.HttpContext.Items["RequestId"];
        ctx.ProblemDetails.Extensions.Remove("traceId");
    });
    builder.Services.AddExceptionHandler<DomainExceptionHandler>();   // víc handlerů = řetěz v pořadí registrace

    var app = builder.Build();
    app.Use(async (ctx, next) =>                                     // request id: vnější middleware
    {
        var rid = ctx.Request.Headers["X-Request-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
        ctx.Items["RequestId"] = rid;
        ctx.Response.Headers["X-Direct"] = rid;                       // 🧨 UseExceptionHandler ji smaže
        ctx.Response.OnStarting(() =>                                 // ✅ přidá se těsně před odesláním
        {
            ctx.Response.Headers["X-Request-Id"] = rid;
            return Task.CompletedTask;
        });
        await next(ctx);
    });
    app.UseExceptionHandler();
    app.UseStatusCodePages();

    app.MapGet("/projects/{id}", string (string id) => id == "p1" ? "Apollo" : throw new NotFoundException($"project {id} not found"));
    app.MapPost("/projects/{id}", string (string id) => throw new ConflictException($"project {id} already exists"));
    app.MapGet("/boom", string () => throw new InvalidOperationException("password=hunter2"));
    app.MapGet("/stream", async (HttpContext ctx) =>
    {
        await ctx.Response.WriteAsync("first chunk...");
        await ctx.Response.Body.FlushAsync();                         // hlavičky i status 200 už odešly
        throw new InvalidOperationException("too late");
    });

    await app.StartAsync();
    var client = app.GetTestClient();
    var n = 0;
    foreach (var (method, url) in new[] { ("GET", "/projects/p1"), ("GET", "/projects/p9"), ("POST", "/projects/p1"), ("GET", "/boom"), ("GET", "/nope"), ("GET", "/stream") })
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        request.Headers.Add("X-Request-Id", $"rid-{++n}");
        try
        {
            var response = await client.SendAsync(request);
            var direct = response.Headers.TryGetValues("X-Direct", out var d) ? d.First() : "(smazaná)";
            Console.WriteLine($"{method,-4} {url,-12} → {(int)response.StatusCode} X-Request-Id={response.Headers.GetValues("X-Request-Id").First()} X-Direct={direct}");
            Console.WriteLine($"   {await response.Content.ReadAsStringAsync()}");
        }
        catch (HttpRequestException e)
        {
            Console.WriteLine($"{method,-4} {url,-12} → klient: {e.GetType().Name}: {e.Message}");
        }
    }
    await app.StopAsync();
}

// ── 2. options: zdroje konfigurace a validace při startu ──────────────────
static async Task OptionsScene()
{
    Console.WriteLine("\n── 2. options ──");
    var dir = Directory.CreateTempSubdirectory("g5-options").FullName;
    File.WriteAllText(Path.Combine(dir, "appsettings.json"), """{ "Paging": { "DefaultPageSize": 10, "MaxPageSize": 50, "Label": "json" } }""");
    Environment.SetEnvironmentVariable("Paging__MaxPageSize", "80");     // dvě podtržítka = ':'
    Environment.SetEnvironmentVariable("Paging__Label", "env");

    // appsettings.json → appsettings.{Env}.json → user secrets (Dev) → env → command line; poslední vyhrává
    var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = dir, Args = ["--Paging:Label=cli"] });
    builder.Services.AddOptions<PagingOptions>()
        .BindConfiguration(PagingOptions.Section)
        .ValidateDataAnnotations()
        .Validate(o => o.DefaultPageSize <= o.MaxPageSize, "DefaultPageSize must be <= MaxPageSize")
        .ValidateOnStart();
    var app = builder.Build();
    var paging = app.Services.GetRequiredService<IOptions<PagingOptions>>().Value;
    Console.WriteLine($"DefaultPageSize={paging.DefaultPageSize} (json)  MaxPageSize={paging.MaxPageSize} (env)  Label={paging.Label} (cli)");

    Environment.SetEnvironmentVariable("Paging__MaxPageSize", "5");
    var bad = WebApplication.CreateBuilder(new WebApplicationOptions { ContentRootPath = dir });
    bad.WebHost.UseTestServer();
    bad.Logging.ClearProviders();
    bad.Services.AddOptions<PagingOptions>().BindConfiguration(PagingOptions.Section)
        .ValidateDataAnnotations()
        .Validate(o => o.DefaultPageSize <= o.MaxPageSize, "DefaultPageSize must be <= MaxPageSize")
        .ValidateOnStart();
    var badApp = bad.Build();                                         // Build ještě projde
    try { await badApp.StartAsync(); }
    catch (OptionsValidationException e) { Console.WriteLine($"StartAsync: {e.Message}"); }
    Environment.SetEnvironmentVariable("Paging__MaxPageSize", null);
    Environment.SetEnvironmentVariable("Paging__Label", null);
}

// ── 3. BackgroundService + Channel: endpoint jen zařadí, worker zpracuje ──
static async Task HostedServiceScene()
{
    Console.WriteLine("\n── 3. BackgroundService + Channel ──");
    var builder = WebApplication.CreateBuilder();
    builder.WebHost.UseTestServer();
    builder.Logging.ClearProviders();
    builder.Services.AddSingleton(Channel.CreateBounded<string>(new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.Wait }));
    builder.Services.AddScoped<UnitOfWork>();                          // jako DbContext: scoped
    builder.Services.AddHostedService<EmailWorker>();
    var app = builder.Build();
    app.MapPost("/emails/{to}", async (string to, Channel<string> queue, CancellationToken ct) =>
    {
        await queue.Writer.WriteAsync(to, ct);                         // plná fronta = backpressure
        return TypedResults.Accepted($"/emails/{to}");
    });
    await app.StartAsync();
    var client = app.GetTestClient();
    foreach (var to in new[] { "a", "b", "c" })
        Console.WriteLine($"POST /emails/{to} → {(int)(await client.PostAsync($"/emails/{to}", null)).StatusCode}");
    await Task.Delay(100);                                             // jen pro výpis; test by čekal na signál
    await app.StopAsync();                                             // zruší stoppingToken
    Console.WriteLine("app stopped");
}

// ── 4. scoped služba v singletonu (captive dependency) ────────────────────
static void CaptiveDependencyScene()
{
    Console.WriteLine("\n── 4. captive dependency ──");
    foreach (var env in new[] { "Development", "Production" })
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = env });
        builder.Logging.ClearProviders();
        builder.Services.AddScoped<UnitOfWork>();
        builder.Services.AddSingleton<ReportCache>();                    // singleton(scoped) = bug
        try
        {
            var app = builder.Build();
            Console.WriteLine($"{env}: Build prošel, ReportCache drží UnitOfWork #{app.Services.GetRequiredService<ReportCache>().Id} navždy");
        }
        catch (AggregateException e)
        {
            Console.WriteLine($"{env}: {e.InnerException?.Message}");
        }
    }
}

// ── 5. data na jeden request: HttpContext.Items vs AsyncLocal ──────────────
static async Task RequestDataScene()
{
    Console.WriteLine("\n── 5. Items vs AsyncLocal ──");
    var builder = WebApplication.CreateBuilder();
    builder.WebHost.UseTestServer();
    builder.Logging.ClearProviders();
    var app = builder.Build();
    app.Use(async (ctx, next) =>
    {
        ctx.Items["who"] = "middleware";
        RequestContext.Who.Value = "middleware";
        await next(ctx);
        Console.WriteLine($"middleware po next: Items={ctx.Items["who"]}  AsyncLocal={RequestContext.Who.Value}");
    });
    app.MapGet("/", async (HttpContext ctx) =>
    {
        await Task.Yield();
        Console.WriteLine($"handler vidí:       Items={ctx.Items["who"]}  AsyncLocal={RequestContext.Who.Value}");
        ctx.Items["who"] = "handler";
        RequestContext.Who.Value = "handler";                          // tok jen DOLŮ, nahoru ne
        return "ok";
    });
    await app.StartAsync();
    await app.GetTestClient().GetStringAsync("/");
    await app.StopAsync();
}

static class RequestContext
{
    public static readonly AsyncLocal<string?> Who = new();
}

sealed class NotFoundException(string message) : Exception(message);
sealed class ConflictException(string message) : Exception(message);

// ≈ Nest exception filter / FastAPI @app.exception_handler / Go writeError(w, err)
sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception exception, CancellationToken ct)
    {
        int? status = exception switch
        {
            NotFoundException => StatusCodes.Status404NotFound,
            ConflictException => StatusCodes.Status409Conflict,
            _ => null,
        };
        if (status is null) return false;                              // další handler / default 500
        ctx.Response.StatusCode = status.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = ctx,
            Exception = exception,
            ProblemDetails = { Status = status, Detail = exception.Message },
        });
    }
}

sealed class PagingOptions
{
    public const string Section = "Paging";
    [Range(1, 100)] public int DefaultPageSize { get; set; } = 20;
    [Range(1, 1000)] public int MaxPageSize { get; set; } = 100;
    public string Label { get; set; } = "default";
}

sealed class UnitOfWork
{
    static int created;
    public int Id { get; } = Interlocked.Increment(ref created);      // deterministické číslo instance
}

sealed class ReportCache(UnitOfWork uow)
{
    public int Id => uow.Id;
}

sealed class EmailWorker(Channel<string> queue, IServiceScopeFactory scopes) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var to in queue.Reader.ReadAllAsync(stoppingToken))
            {
                // singleton nesmí držet scoped službu → vlastní scope na každou zprávu
                await using var scope = scopes.CreateAsyncScope();
                var uow = scope.ServiceProvider.GetRequiredService<UnitOfWork>();
                Console.WriteLine($"   worker: email pro {to}, UnitOfWork #{uow.Id}");
            }
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("   worker: stoppingToken zrušen, končím");
        }
    }
}
// Výstup:
//
// ── 1. chyby ──
// GET  /projects/p1 → 200 X-Request-Id=rid-1 X-Direct=rid-1
//    Apollo
// GET  /projects/p9 → 404 X-Request-Id=rid-2 X-Direct=(smazaná)
//    {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.5","title":"Not Found","status":404,"detail":"project p9 not found","requestId":"rid-2"}
// POST /projects/p1 → 409 X-Request-Id=rid-3 X-Direct=(smazaná)
//    {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.10","title":"Conflict","status":409,"detail":"project p1 already exists","requestId":"rid-3"}
// GET  /boom        → 500 X-Request-Id=rid-4 X-Direct=(smazaná)
//    {"type":"https://tools.ietf.org/html/rfc9110#section-15.6.1","title":"An error occurred while processing your request.","status":500,"requestId":"rid-4"}
// GET  /nope        → 404 X-Request-Id=rid-5 X-Direct=rid-5
//    {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.5","title":"Not Found","status":404,"requestId":"rid-5"}
// GET  /stream      → klient: HttpRequestException: Error while copying content to a stream.
//
// ── 2. options ──
// DefaultPageSize=10 (json)  MaxPageSize=80 (env)  Label=cli (cli)
// StartAsync: DefaultPageSize must be <= MaxPageSize
//
// ── 3. BackgroundService + Channel ──
// POST /emails/a → 202
// POST /emails/b → 202
// POST /emails/c → 202
//    worker: email pro a, UnitOfWork #1
//    worker: email pro b, UnitOfWork #2
//    worker: email pro c, UnitOfWork #3
//    worker: stoppingToken zrušen, končím
// app stopped
//
// ── 4. captive dependency ──
// Development: Error while validating the service descriptor 'ServiceType: ReportCache Lifetime: Singleton ImplementationType: ReportCache': Cannot consume scoped service 'UnitOfWork' from singleton 'ReportCache'.
// Production: Build prošel, ReportCache drží UnitOfWork #4 navždy
//
// ── 5. Items vs AsyncLocal ──
// handler vidí:       Items=middleware  AsyncLocal=middleware
// middleware po next: Items=handler  AsyncLocal=middleware
//
// (Řádky workeru se s řádky POST můžou v jiném běhu proložit jinak — worker běží souběžně.)
//
// Všimni si:
// - IExceptionHandler mapuje doménové výjimky (404, 409); neznámá výjimka → default 500 bez textu výjimky,
// - CustomizeProblemDetails přidá requestId všem ProblemDetails, i 404 ze status code pages,
// - hlavička nastavená PŘED next zmizí, když odpověď přepíše UseExceptionHandler (vyčistí response);
//   hlavička z OnStarting přežije všechno — i když middleware leží VNĚ exception handleru,
// - když už odpověď začala (flush), nikdo status nezmění: klient dostane useknutý stream,
// - konfigurace: json < env (Paging__MaxPageSize) < command line; ValidateOnStart shodí StartAsync, ne první request,
// - worker má na každou zprávu vlastní scope (#1, #2, #3); StopAsync zruší stoppingToken,
// - scoped v singletonu: Development to odmítne už v Build (ValidateScopes), Production tiše drží jednu instanci,
// - AsyncLocal teče z middleware dolů do handleru, změna v async handleru se nahoru nevrátí; Items ano.
