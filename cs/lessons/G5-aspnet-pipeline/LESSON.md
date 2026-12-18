# G5 — ASP.NET Core request pipeline: middleware, auth, filtry, chyby

> V Go máš jeden nástroj: `func(http.Handler) http.Handler`. Nest jich má pět
> (M → G → I → P → H → I → F), FastAPI dva (middleware a dependencies).
> **ASP.NET Core má dvě vrstvy: middleware pipeline a endpoint filtry.**
> Autentizace, autorizace, CORS i rate limit jsou middleware z krabice; guard
> a interceptor z Nestu tu jsou endpoint filtr, exception filter je
> `IExceptionHandler`. Otázka z pohovoru je pořád stejná: *„kam bys dal auth?
> a logování? a mapování chyb?"*

## Jak spouštět examples

```bash
cd cs
dotnet run lessons/G5-aspnet-pipeline/examples/01-pipeline-order.cs
```

Appka se staví v souboru a žene se přes `TestServer`, bez portu. Minimal API,
binding, `TypedResults` a DI lifetimes jsou v G4; `WebApplicationFactory` v G6.

---

## 1. Mapa pipeline — pořadí, které musíš umět nakreslit ⚠️

```
            request  (Kestrel)
               │
   ┌───────────▼────────────┐
   │ UseExceptionHandler    │  úplně vně: výjimka odkudkoli pod ním → ProblemDetails 500
   └───────────┬────────────┘  (pak UseHsts / UseHttpsRedirection, jen produkce)
   ┌───────────▼────────────┐
   │ UseRouting             │  vybere endpoint (ctx.GetEndpoint()); 404/405 ještě NEPOSÍLÁ
   └───────────┬────────────┘
   ┌───────────▼────────────┐
   │ UseCors                │  preflight OPTIONS odpoví sám
   └───────────┬────────────┘
   ┌───────────▼────────────┐
   │ UseAuthentication      │  kdo jsi → ctx.User; nikdy neodmítá
   └───────────┬────────────┘
   ┌───────────▼────────────┐
   │ UseAuthorization       │  smíš? → 401 challenge / 403 forbid
   └───────────┬────────────┘
   ┌───────────▼────────────┐
   │ UseRateLimiter         │  → 429 (default 503!)
   └───────────┬────────────┘
   ┌───────────▼────────────┐
   │ TVOJE MIDDLEWARE       │  už zná endpoint i usera
   └───────────┬────────────┘
   ┌───────────▼────────────┐
   │ ENDPOINT               │  binding (rozbitý JSON → 400) → validace (→ 400)
   │                        │  → group filtry → endpoint filtry → handler
   └───────────┬────────────┘  žádný endpoint → 404, „405 endpoint" → 405 + Allow
               │  zpět přes middleware v obráceném pořadí
               ▼
            response
```

Pořadí `app.Use…` **je** pořadí průchodu: **první registrovaný je vnější**. Ve
FastAPI je to obráceně (poslední registrovaný je vnější), v Go stejně jako tady,
když čteš `recover(requestID(mux))` zleva.

Celé pořadí i s výpisem je v `examples/01-pipeline-order.cs`. Co z něj plyne (ověřené během):

- **Auth je před endpointem:** nepřihlášený s rozbitým tělem dostane **401, ne 400**.
  Pořadí chyb: 401 → 403 → 429 → 400 (binding/validace) → handler.
- **Validace z `AddValidation()` běží PŘED tvými filtry** (i group filtry), rozbitý JSON taky.
- 🧨 **Nenaparsovaný query parametr je výjimka:** `?page=abc` na `int page` pustí
  filtry (vidí `page = 0`!), handler ne, a vrátí prázdnou 400.
- **404 a 405 vzniknou až na konci**; `UseRouting` jen vybere endpoint (pro špatnou metodu „405 endpoint").
- **Autentizace běží pro každý request** (i pro 404) a neodmítá; odmítá až `UseAuthorization`.

> Když `UseRouting`/`UseAuthentication`/`UseAuthorization` nezavoláš, `WebApplication`
> je přidá sám **na začátek** — tvoje `app.Use` pak vidí endpoint i usera a 401 vznikne
> dřív, než se k němu request dostane (ověřeno). Něco před routingem = zavolej `UseRouting()` sám.

### Kde vzniká který status

| Kód | Kde vzniká | Tělo, když nic nepřidáš | S `AddProblemDetails` + `UseStatusCodePages` |
|---|---|---|---|
| **400** | binding (rozbitý JSON, `?page=abc`, chybějící povinný parametr) | prázdné | `application/problem+json` „Bad Request" |
| **400** | validace `AddValidation()` | `{"title", "errors": {"Sku": [...]}}`, `application/json` | stejné, ale `application/problem+json` + `type`, `status`, `traceId` |
| **401** | `UseAuthorization` → challenge schématu | prázdné, bez `WWW-Authenticate` (dokud ho schéma nepřidá) | problem „Unauthorized" |
| **403** | `UseAuthorization` → forbid; nebo tvůj `Results.Forbid()` | prázdné | problem „Forbidden" |
| **404** | konec pipeline (žádný endpoint), route constraint `{id:int}` nesedí | prázdné | problem „Not Found" |
| **405** | „405 endpoint" z routingu, hlavička `Allow: GET,POST` | prázdné | problem „Method Not Allowed" |
| **429** | `UseRateLimiter` (když nastavíš `RejectionStatusCode`) | prázdné | problem „Too Many Requests" |
| **500** | nezachycená výjimka | Kestrel: prázdná 500; TestServer: výjimka **proletí do testu** | problem, **bez textu výjimky** |

### Nest ↔ FastAPI ↔ ASP.NET Core ↔ Go

| Fáze | Nest | FastAPI | ASP.NET Core | Go |
|---|---|---|---|---|
| průřezové věci | middleware | middleware | middleware (`app.Use`) | `func(http.Handler) http.Handler` |
| kdo jsi | guard (AuthGuard) | dependency `get_current_user` | `AuthenticationHandler` (`UseAuthentication`) | auth middleware → `ctx.Value` |
| smíš? | guard + `@Roles` | dependency `require_role` | policy (`RequireAuthorization("AdminOnly")`) | `requireRole("admin")(next)` |
| kolem handleru, vidí objekt | interceptor | — (middleware vidí bajty) | **endpoint filtr** | wrapper kolem `HandlerFunc` |
| validace vstupu | pipe + DTO | Pydantic | `AddValidation()` + DataAnnotations | `json.Decode` + `validate()` |
| `@CurrentUser()` | param decorator | `Annotated[User, Depends(...)]` | parametr `ClaimsPrincipal user` | `UserFrom(ctx)` |
| chyby → HTTP | exception filter | `@app.exception_handler` | `IExceptionHandler` + ProblemDetails | `errors.As` + `writeError` |
| start a stop | `onModuleInit` | `lifespan` | `IHostedService` / `BackgroundService` | `main()` + `srv.Shutdown` |

> Věta na pohovor: **„Pipeline je řetěz middleware v pořadí registrace: exception
> handler, routing, autentizace, autorizace, pak endpoint. Proto nepřihlášený
> dostane 401 dřív, než se vůbec parsuje tělo, a 404 vzniká až na konci."**

## 2. Middleware

Tři tvary. Inline lambda — nejčastější:

```csharp
app.Use(async (ctx, next) =>
{
    var started = Stopwatch.GetTimestamp();
    ctx.Response.OnStarting(() =>                       // těsně před odesláním hlaviček
    {
        ctx.Response.Headers["X-Elapsed-Ms"] = Stopwatch.GetElapsedTime(started).TotalMilliseconds.ToString("F1");
        return Task.CompletedTask;
    });
    await next(ctx);                                    // ⚠️ zapomeneš → request končí tady (short-circuit)
});
```

Třída, když middleware potřebuje DI nebo konfiguraci — konvence, žádný interface:

```csharp
public sealed class RequestIdMiddleware(RequestDelegate next, ILogger<RequestIdMiddleware> log)
{
    public async Task InvokeAsync(HttpContext ctx)                     // scoped služby sem jako parametry
    {
        var rid = ctx.Request.Headers["X-Request-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
        ctx.Items["RequestId"] = rid;
        ctx.Response.OnStarting(() => { ctx.Response.Headers["X-Request-Id"] = rid; return Task.CompletedTask; });
        using (log.BeginScope("RequestId:{RequestId}", rid))            // §9: každý log řádek ponese rid
            await next(ctx);
    }
}
app.UseMiddleware<RequestIdMiddleware>();
```

🧨 Konvenční middleware je **singleton**: scoped službu (DbContext) dej do parametrů
`InvokeAsync`, ne do konstruktoru. (Alternativa: `IMiddleware` registrovaný v DI.)

**Short-circuit** = nezavolat `next`. Endpoint s `.ShortCircuit()` (.NET 8) se spustí hned
v `UseRouting` — autentizace ani další middleware neproběhnou (ověřeno); na `/health`, `robots.txt`.

### `OnStarting`, ne „nastav hlavičku a pak next"

Hlavičky odcházejí s prvním bajtem těla. Po `await next(ctx)` už je pozdě
(`Response.HasStarted == true` → `InvalidOperationException: The response headers cannot be
modified because the response has already started.`).
Nastavit je *před* `next` taky nestačí:

- 🧨 **`UseExceptionHandler` před zápisem 500 zavolá `Response.Clear()` — smaže
  i hlavičky nastavené dřív.** I middleware, které leží *vně* exception handleru,
  přijde o hlavičku nastavenou před `next` (ověřeno v `examples/03`). Callback
  z `OnStarting` přežije a doběhne těsně před odesláním. Request-id a timing proto
  vždycky přes `OnStarting`.
- **Odpověď, která už začala** (`WriteAsync` + flush), nejde vzít zpátky: status 200
  odešel, výjimka po něm jen utrhne spojení; klient vidí useknutý stream (`ResponseEnded`).

**Větvení:** `app.Map("/legacy", b => …)` (prefix) a `app.MapWhen(pred, b => …)`
jsou samostatné větve, do hlavní pipeline se nevrací; `app.UseWhen(pred, b => …)`
přidá middleware jen části requestů a vrátí se. Na API stačí route groups (`app.MapGroup("/api")`).

> Věta na pohovor: **„První registrovaný middleware je vnější. Request-id dávám
> úplně ven a hlavičku nastavuju v `OnStarting`, protože exception handler před
> zápisem chyby response vyčistí."**

## 3. Chyby: `UseExceptionHandler`, `IExceptionHandler`, ProblemDetails

Doména hází vlastní výjimky. Na HTTP je převádí **jedno místo**:

```csharp
public sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception exception, CancellationToken ct)
    {
        int? status = exception switch
        {
            NotFoundException => StatusCodes.Status404NotFound,
            ConflictException => StatusCodes.Status409Conflict,
            _ => null,
        };
        if (status is null) return false;               // další handler v řetězu, nakonec default 500
        ctx.Response.StatusCode = status.Value;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = ctx,
            Exception = exception,
            ProblemDetails = { Status = status, Detail = exception.Message },
        });
    }
}

builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = c =>
    c.ProblemDetails.Extensions["requestId"] = c.HttpContext.Items["RequestId"]);   // pro VŠECHNY problémy
builder.Services.AddExceptionHandler<DomainExceptionHandler>();   // víc handlerů = v pořadí registrace
app.UseExceptionHandler();                                        // co nejvíc vně
app.UseStatusCodePages();                                         // prázdné 4xx/5xx → ProblemDetails tělo
```

Ověřené chování (`examples/03-errors-options-hosted.cs`, sonda v `examples/01`):

- **Bez `UseExceptionHandler`:** Kestrel pošle prázdnou 500; v Development sám
  zapojí **developer exception page** se stack trace; TestServer výjimku **vyhodí do testu**.
- 🧨 **`app.UseExceptionHandler()` bez `AddProblemDetails()`** shodí start:
  *„Either the 'ExceptionHandlingPath' or the 'ExceptionHandler' property must be set…"*.
- **S oběma:** neznámá výjimka → `500 application/problem+json`
  `{"title":"An error occurred while processing your request.","status":500,"traceId":…}`, text výjimky jen v logu.
- `CustomizeProblemDetails` běží pro **každý** ProblemDetails (výjimka, validace, status code pages).
- **ProblemDetails** (RFC 9457) = `type`, `title`, `status`, `detail`, `instance` + extensions;
  standardní tvar chyb v .NET. Starší kód: `UseExceptionHandler("/error")` nebo vlastní `try/catch` middleware.

> Věta na pohovor: **„Service hází doménové výjimky, které o HTTP nevědí; jeden
> `IExceptionHandler` je mapuje na ProblemDetails a neznámé nechá na default 500
> bez detailů. V Go dělám totéž: `errors.As` na jednom místě v HTTP vrstvě."**

## 4. Autentizace vs autorizace — 401 je challenge, 403 forbid

| | Otázka | Kde | Výsledek |
|---|---|---|---|
| **Autentizace** | kdo jsi? | `AuthenticationHandler` v `UseAuthentication` | `ctx.User` (anonym, když nic) — **nikdy neodmítne** |
| **Autorizace** | smíš? | policy v `UseAuthorization` | nepřihlášený → **challenge (401)**, přihlášený bez práva → **forbid (403)** |

```csharp
public sealed class ApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var key))
            return Task.FromResult(AuthenticateResult.NoResult());           // schéma se nevyjadřuje
        if (!Keys.TryGetValue(key.ToString(), out var user))
            return Task.FromResult(AuthenticateResult.Fail("invalid API key"));
        Claim[] claims = [new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.Name)];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));   // typ ≠ null → IsAuthenticated
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = 401;
        Response.Headers.WWWAuthenticate = "ApiKey";                         // default hlavičku nepřidá
        return Task.CompletedTask;
    }
}

builder.Services.AddAuthentication("ApiKey").AddScheme<AuthenticationSchemeOptions, ApiKeyHandler>("ApiKey", null);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", p => p.RequireRole("admin"))
    .AddPolicy("CanPublish", p => p.RequireAssertion(c =>
        c.User.IsInRole("admin") || c.User.HasClaim("scope", "articles:publish")));

var api = app.MapGroup("/api").RequireAuthorization();                  // celá skupina chce přihlášení
api.MapGet("/me", (ClaimsPrincipal user) => new { name = user.Identity!.Name });
api.MapDelete("/users/{id:int}", (int id) => TypedResults.NoContent()).RequireAuthorization("AdminOnly");
app.MapGet("/health", () => "ok");                                       // veřejné: visí mimo skupinu
```

Controllery píšou `[Authorize(Policy = "AdminOnly")]` a `[AllowAnonymous]` — stejná metadata, stejný middleware.

**JWT** v praxi: `AddAuthentication().AddJwtBearer(o => …)` (balíček `…Authentication.JwtBearer`,
tady není): `Authority` (issuer, klíče přes OIDC discovery), `Audience`, `TokenValidationParameters`.
Z `Authorization: Bearer …` udělá `ClaimsPrincipal`, challenge = 401 s `WWW-Authenticate: Bearer`.
Policy, role i 401/403 zůstanou stejné — mění se jen schéma.

Ověřené pasti (`examples/02-authentication-authorization.cs`):

- **Nepřihlášený na admin routě dostane 401, ne 403** — policy nejdřív zjistí, že není přihlášený.
- 🧨 **`TypedResults.Forbid()` v handleru dá 403 i anonymovi.** Role patří do policy, ne do `if`.
- 🧨 **`TypedResults.Unauthorized()` jen nastaví 401** bez `WWW-Authenticate`; `TypedResults.Challenge()` zavolá schéma.
- **Fallback policy** (`SetFallbackPolicy(RequireAuthenticatedUser)`) = „zamkni
  všechno, co nemá vlastní policy" — i **neznámou routu**: anonym dostane na
  `/nope` 401 místo 404. Veřejné endpointy pak potřebují `.AllowAnonymous()`.
  (Ekvivalent `FastAPI(dependencies=[...])`, ten ale 404 nechá.)
- **Víc `Require…` v jedné policy = A ZÁROVEŇ.** „Nebo" je `RequireAssertion` nebo vlastní `IAuthorizationHandler`.
- **Resource-based** („smí *tenhle* dokument?") policy nezná data → v handleru
  `await auth.AuthorizeAsync(user, doc, new OwnerRequirement())` + `AuthorizationHandler<OwnerRequirement, Document>`.
- Klíče porovnávej `CryptographicOperations.FixedTimeEquals`, ne `==` (timing útok).

> Věta na pohovor: **„Autentizace jen zjistí, kdo jsi, a nikdy neodmítá.
> Autorizace podle policy buď challenge — 401, nevím kdo jsi — nebo forbid —
> 403, vím, ale nesmíš. Role proto kontroluje policy, ne `if` v handleru."**

## 5. Endpoint filtry — guard a interceptor v jednom

```csharp
public sealed class TenantFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var tenant = ctx.HttpContext.Request.Headers["X-Tenant"].FirstOrDefault();
        if (string.IsNullOrEmpty(tenant))
            return TypedResults.Problem(title: "missing X-Tenant header", statusCode: 400);  // ≈ guard: next nevolám
        var result = await next(ctx);                                                     // ≈ interceptor: kolem handleru
        return result is IResult ? result : new { data = result };                        // vidí OBJEKT, ne bajty
    }
}

app.MapGroup("/api").AddEndpointFilter<TenantFilter>();   // inline: .AddEndpointFilter(async (c, next) => …)
```

| | Middleware | Endpoint filtr |
|---|---|---|
| zná endpoint a jeho metadata | jen po `UseRouting` | vždycky |
| vidí argumenty handleru | ne | `ctx.Arguments`, `GetArgument<T>(i)` |
| vidí návratovou hodnotu | ne, jen bajty odpovědi | **ano, objekt před serializací** |
| běží pro 404/405 | ano | ne (endpoint není) |
| pořadí | pořadí `app.Use…` | group filtry → endpoint filtry, v pořadí `AddEndpointFilter` |

- **Obálku `{ data }` dělej filtrem, ne middleware.** Middleware by musel
  přečíst tělo, deserializovat, zabalit a přepsat `Content-Length`. Totéž ve
  FastAPI řešil `response_model`; tady filtr, který `IResult` pustí beze změny.
- ⚠️ Validace (`AddValidation`) a rozbitý JSON skončí 400 **před** tvými filtry —
  filtr nevaliduje, dostane platné argumenty. Výjimka: nenaparsovaný query
  parametr, tam filtr běží s defaultní hodnotou (§1).
- Controllery mají MVC filtry (authorization → resource → action → exception → result);
  endpoint filtry jsou jejich minimal API obdoba.

> Věta na pohovor: **„Endpoint filtr je guard i interceptor z Nestu: zná
> endpoint, vidí argumenty i vrácený objekt a může request ukončit. Middleware
> beru na věci, které neznají endpoint — request-id, CORS, kompresi."**

## 6. Rate limiter (vestavěný od .NET 7)

```csharp
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;          // 🧨 default je 503
    o.AddFixedWindowLimiter("search", w => { w.PermitLimit = 10; w.Window = TimeSpan.FromSeconds(1); });
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetTokenBucketLimiter(ctx.User.Identity?.Name ?? "anon", _ => new TokenBucketRateLimiterOptions
        {
            TokenLimit = 100, TokensPerPeriod = 100, ReplenishmentPeriod = TimeSpan.FromMinutes(1),
        }));
});
app.UseRateLimiter();                              // po UseRouting (policy endpointu) a po auth (partition podle usera)
app.MapGet("/search", …).RequireRateLimiting("search");
```

Algoritmy: fixed/sliding window, token bucket, concurrency. Počítadla jsou **v paměti
procesu** (jako `x/time/rate` v Go): tři repliky = trojnásobný limit; sdílený limit dělá gateway nebo Redis.

## 7. Konfigurace a options pattern

Zdroje v `CreateBuilder`, **pozdější přebíjí dřívější**: `appsettings.json` → `appsettings.{Env}.json`
→ user secrets (jen Development) → env → command line (ověřeno v `examples/03`). Hierarchie `:`,
v env **`Paging__MaxPageSize`** (dvě podtržítka); prostředí `ASPNETCORE_ENVIRONMENT` (default `Production`).

```csharp
public sealed class PagingOptions
{
    public const string Section = "Paging";
    [Range(1, 100)] public int DefaultPageSize { get; set; } = 20;
    [Range(1, 1000)] public int MaxPageSize { get; set; } = 100;
}

builder.Services.AddOptions<PagingOptions>()
    .BindConfiguration(PagingOptions.Section)
    .ValidateDataAnnotations()
    .Validate(o => o.DefaultPageSize <= o.MaxPageSize, "DefaultPageSize must be <= MaxPageSize")
    .ValidateOnStart();                            // špatná konfigurace shodí StartAsync, ne první request

app.MapGet("/items", (int? pageSize, IOptions<PagingOptions> options) => …);
```

| | Lifetime | Změna konfigurace za běhu | Kdy |
|---|---|---|---|
| `IOptions<T>` | singleton | neuvidí (hodnota se spočítá jednou) | default |
| `IOptionsSnapshot<T>` | **scoped** | nová hodnota pro každý request | per-request, ne do singletonu |
| `IOptionsMonitor<T>` | singleton | `CurrentValue` + `OnChange(...)` | singletony a hosted services |

- **Fail fast:** bez `ValidateOnStart` vyletí `OptionsValidationException` až
  při prvním `.Value` — tedy v prvním requestu. S ním při `StartAsync` (`Build` ještě projde).
- Test: `b.Configuration.AddInMemoryCollection(...)` v `configure` (poslední
  zdroj vyhrává), nebo rovnou `b.Services.Configure<PagingOptions>(o => …)`.
  Proměnné prostředí v testech nenastavuj — sdílí je paralelně běžící testy.
- Secrets do konfigurace z prostředí nebo secret manageru, **nikdy** do `appsettings.json` v repu.

Go `envconfig` v `main()`, Nest `ConfigModule`, FastAPI `pydantic-settings` — pravidlo stejné:
**čti na jednom místě, validuj při startu, v testu přepiš zdroj, ne globální stav.**

## 8. `BackgroundService`, fronta a scoped služby v singletonu

```csharp
builder.Services.AddSingleton(Channel.CreateBounded<string>(100));      // bounded = backpressure
builder.Services.AddHostedService<EmailWorker>();

app.MapPost("/emails/{to}", async (string to, Channel<string> queue, CancellationToken ct) =>
{
    await queue.Writer.WriteAsync(to, ct);                               // endpoint jen zařadí
    return TypedResults.Accepted($"/emails/{to}");
});

public sealed class EmailWorker(Channel<string> queue, IServiceScopeFactory scopes, ILogger<EmailWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var to in queue.Reader.ReadAllAsync(stoppingToken))
        {
            await using var scope = scopes.CreateAsyncScope();          // vlastní scope na každou zprávu
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            try { /* … */ }
            catch (Exception ex) { log.LogError(ex, "sending to {To} failed"); }   // jedna zpráva nesmí shodit worker
        }
    }
}
```

- `BackgroundService` je třída nad `IHostedService`; hosted service je **singleton** a startuje s hostem.
- 🧨 **Singleton nesmí držet scoped službu** (captive dependency — DbContext by
  žil věčně a sdílel se mezi vlákny). Ověřeno: v **Development** `Build()` spadne
  na *„Cannot consume scoped service 'UnitOfWork' from singleton 'ReportCache'"*
  (ValidateScopes je zapnuté jen tam), v **Production** projde a tiše drží jednu
  instanci. Řešení: `IServiceScopeFactory.CreateAsyncScope()` na jednotku práce.
- 🧨 Nezachycená výjimka v `ExecuteAsync` od .NET 6 **zastaví celý host**
  (`BackgroundServiceExceptionBehavior.StopHost`). Proto `try/catch` kolem jedné zprávy.
- **Shutdown:** SIGTERM → `StopAsync` zruší `stoppingToken` a čeká (`HostOptions.ShutdownTimeout`, 30 s).
- **Není durable:** restart = fronta pryč. Co se stát *musí*, patří do brokeru nebo outboxu
  (jako `BackgroundTasks` ve FastAPI nebo `go send()` v Go).

> Věta na pohovor: **„Endpoint zapíše do bounded `Channel`, `BackgroundService`
> čte a pro každou zprávu si otevře scope, protože hosted service je singleton
> a DbContext je scoped. Na věci, které se musí stát, beru durable frontu."**

## 9. Data na jeden request: `HttpContext.Items` vs `AsyncLocal`, logging scopes

| | `HttpContext.Items` | `AsyncLocal<T>` (a `IHttpContextAccessor`) |
|---|---|---|
| kde žije | v `HttpContext` requestu | v `ExecutionContext` — teče s `await` |
| kdo na něj dosáhne | kdo drží `HttpContext`: middleware, filtr, handler | kdokoli v call stacku, i service a logger |
| typ | `IDictionary<object, object?>` | `AsyncLocal<string?>` |
| směr | oběma směry | **jen dolů** |
| Go obdoba | `r.Context().Value(key)` | `ctx.Value(key)` bez předávání `ctx` |

Ověřeno v `examples/03`: změna v `async` handleru se do middleware po `await next`
vrátí přes `Items`, přes `AsyncLocal` ne (async metoda si při návratu obnoví kontext,
jako `ContextVar` v Pythonu). `IHttpContextAccessor` je `AsyncLocal` uvnitř — v service jen výjimečně.

**Logging scopes** — request-id v každém log řádku, i ze service, která o HTTP neví:

```csharp
using (log.BeginScope("RequestId:{RequestId}", rid))     // šablona, ne Dictionary (SimpleConsole by vypsal typ)
    await next(ctx);
// builder.Logging.AddSimpleConsole(o => o.IncludeScopes = true);
// info: Program[0] => … => RequestId:rid-mw handler sees …
```

Scope je taky `AsyncLocal` → vidí ho každý `ILogger` v call stacku. ASP.NET Core sám přidává
`TraceId`, `SpanId`, `RequestPath`. Placeholdery `{RequestId}`, ne `$"…"` — jinak se ztratí strukturované pole.

## 10. Do hovoru

- **CORS:** `AddCors` + `app.UseCors("web")` mezi `UseRouting` a `UseAuthentication` —
  preflight `OPTIONS` nemá credentials, nesmí ho shodit autorizace.
- **Za proxy:** `UseForwardedHeaders()` úplně na začátku (jinak appka vidí `http` a IP proxy); `UseHsts()` jen mimo Development.
- **Limity:** `MaxRequestBodySize` → 413; timeouty `AddRequestTimeouts()` + `UseRequestTimeouts()`.
- **Health checks:** `AddHealthChecks()` + `app.MapHealthChecks("/health")`, liveness a readiness zvlášť.
- **Procesy:** jeden proces s thread poolem (jako Go), ne N workerů jako uvicorn.
  Stav v paměti je sdílený v procesu, ale ne mezi replikami.

## 11. Shrnutí — pravidla do kapsy

1. Pořadí: **exception handler → (HSTS) → routing → CORS → authentication →
   authorization → rate limiter → tvoje middleware → endpoint (binding →
   validace → filtry → handler)**. První registrovaný middleware je vnější.
2. Chyby: **401/403 autorizace, 429 rate limiter, 400 binding a validace,
   404/405 konec pipeline, 500 nezachycená výjimka.** Auth jde před tělem: 401 dřív než 400.
3. Validace a rozbitý JSON vrátí 400 **před** tvými filtry; nenaparsovaný query
   parametr filtry pustí s defaultní hodnotou.
4. Hlavičky z middleware **přes `OnStarting`** — exception handler response vyčistí.
5. **Autentizace neodmítá, autorizace ano:** 401 = challenge (s `WWW-Authenticate`),
   403 = forbid. Role do policy, ne do `if` s `Forbid()`.
6. **Doména nezná HTTP.** `IExceptionHandler` mapuje, `AddProblemDetails` +
   `UseStatusCodePages` sjednotí tvar, `CustomizeProblemDetails` přidá `requestId`.
7. **Endpoint filtr vidí argumenty i vrácený objekt** — obálka a guard sem, ne do middleware.
8. Rate limiter: **`RejectionStatusCode = 429`**, partition podle usera, počítadla jen v procesu.
9. **Options:** `BindConfiguration` + `ValidateDataAnnotations` + **`ValidateOnStart`**;
   env přebije json, `Section__Key`; `IOptionsSnapshot` je scoped.
10. **Hosted service je singleton:** scoped služby přes `IServiceScopeFactory`,
    `try/catch` kolem zprávy, fronta v paměti není durable.
11. `Items` pro HTTP vrstvu, **`AsyncLocal`/logging scope pro logy**; `AsyncLocal` teče jen dolů.

---

## Kontrolní otázky

1. Nakresli cestu `POST /orders` od Kestrelu po odpověď: `UseExceptionHandler`,
   routing, autentizace, autorizace, binding, validace, endpoint filtry, handler.
   Kde vznikne 400, 401, 403, 404, 405 a 500? Co dostane nepřihlášený klient
   s rozbitým tělem a proč? Kdy endpoint filtr poběží, i když binding selhal?
2. Jaký je rozdíl mezi autentizací a autorizací v ASP.NET Core? Proč nepřihlášený
   na admin routě dostane 401 a přihlášený bez role 403? Co je na
   `TypedResults.Forbid()` v handleru špatně a co udělá fallback policy
   s neznámou routou?
3. Service hodí jednou `NotFoundException` a jindy `InvalidOperationException`.
   Co uvidí klient s `UseExceptionHandler` + `IExceptionHandler` + `AddProblemDetails`,
   a co bez nich (Kestrel, Development, TestServer)? Proč tvůj request-id
   middleware musí hlavičku nastavit v `OnStarting`, a co se stane, když výjimka
   přiletí až po prvním zapsaném bajtu těla?
