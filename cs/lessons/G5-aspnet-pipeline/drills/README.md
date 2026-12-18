# Drills — request pipeline do prstů

> Nejsou na pochopení, ale na **psaní**. Každý `Drill.cs` je prázdný (jen zadání
> v komentáři), píše se z prázdné stránky a má test. Cíl: napsat middleware,
> auth handler, policy, endpoint filtr, exception handler a options **bez
> přemýšlení nad syntaxí** — na pohovoru chceš přemýšlet o tom, *kam* co patří,
> ne jak se to píše.

## Jak drilovat

1. Otevři `Drill.cs` — je prázdný. Napiš řešení **bez koukání** do LESSON.md.
2. `dotnet test lessons/G5-aspnet-pipeline/drills/0N-…` — dokud v souboru nic
   není, hlásí kompilace `CS0103: The name 'App' does not exist`. To je záměr.
3. Zelená → další drill.
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 5 minut, třetí kolo naslepo.

```bash
cd cs
dotnet test lessons/G5-aspnet-pipeline/drills/03-roles-policy   # jeden
bin/test lessons/G5-aspnet-pipeline/drills                      # všechny
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | `middleware` | `app.Use(async (ctx, next) => …)`, `ctx.Items`, `Response.OnStarting`, `try/catch when (!HasStarted)`, pořadí registrace | `func(next http.Handler) http.Handler`, `recover()` middleware |
| 02 | `api-key-auth` | `AuthenticationHandler<AuthenticationSchemeOptions>`, `NoResult`/`Fail`/`Success`, `HandleChallengeAsync`, `MapGroup(...).RequireAuthorization()` | auth middleware jen kolem subrouteru: `mux.Handle("/reports/", auth(reports))` |
| 03 | `roles-policy` | `AddAuthorizationBuilder().AddPolicy`, `RequireRole`, `RequireAssertion`, parametr `ClaimsPrincipal` | closure `requireRole("admin")(next)`, `UserFrom(ctx)` |
| 04 | `endpoint-filter` | `IEndpointFilter`, short-circuit `TypedResults.Problem`, obálka `{ data }` kolem ne-`IResult` výsledku | wrapper kolem jednoho `HandlerFunc` |
| 05 | `exception-handler` | `IExceptionHandler`, `IProblemDetailsService.TryWriteAsync`, `UseExceptionHandler` + `UseStatusCodePages` | `errors.As` + `switch` v jednom `writeError(w, err)` |
| 06 | `options` | `AddOptions<T>().BindConfiguration().ValidateDataAnnotations().Validate().ValidateOnStart()`, `IOptions<T>` | `envconfig.Process` + `validate()` v `main()` |

## 6 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```csharp
// 1) middleware — PRVNÍ registrovaný je vnější; hlavička přes OnStarting přežije i 500
app.Use(async (ctx, next) =>
{
    var rid = ctx.Request.Headers["X-Request-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
    ctx.Items["RequestId"] = rid;
    ctx.Response.OnStarting(() => { ctx.Response.Headers["X-Request-Id"] = rid; return Task.CompletedTask; });
    await next(ctx);
});

// 2) autentizace: handler → ClaimsPrincipal; challenge = 401 s WWW-Authenticate
public sealed class ApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e)
    : AuthenticationHandler<AuthenticationSchemeOptions>(o, l, e)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var key)) return Task.FromResult(AuthenticateResult.NoResult());
        if (key != "secret") return Task.FromResult(AuthenticateResult.Fail("invalid API key"));
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = 401;
        Response.Headers.WWWAuthenticate = "ApiKey";
        return Task.CompletedTask;
    }
}
builder.Services.AddAuthentication("ApiKey").AddScheme<AuthenticationSchemeOptions, ApiKeyHandler>("ApiKey", null);

// 3) policy + role + current user
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", p => p.RequireRole("admin"))
    .AddPolicy("CanPublish", p => p.RequireAssertion(c => c.User.IsInRole("admin") || c.User.HasClaim("scope", "articles:publish")));
app.MapDelete("/users/{id:int}", (int id, ClaimsPrincipal user) => TypedResults.NoContent()).RequireAuthorization("AdminOnly");

// 4) endpoint filtr — vidí argumenty i vrácený OBJEKT
public sealed class EnvelopeFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var result = await next(ctx);
        return result is IResult ? result : new { data = result };
    }
}
app.MapGroup("/api").AddEndpointFilter<EnvelopeFilter>();

// 5) doménová výjimka → ProblemDetails na jednom místě
public sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception ex, CancellationToken ct)
    {
        int? status = ex switch { NotFoundException => 404, ConflictException => 409, _ => null };
        if (status is null) return false;
        ctx.Response.StatusCode = status.Value;
        return await problems.TryWriteAsync(new() { HttpContext = ctx, Exception = ex, ProblemDetails = { Status = status, Detail = ex.Message } });
    }
}
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
app.UseExceptionHandler();

// 6) options — bind, validace, fail fast při startu
builder.Services.AddOptions<PagingOptions>()
    .BindConfiguration("Paging")
    .ValidateDataAnnotations()
    .Validate(o => o.DefaultPageSize <= o.MaxPageSize, "DefaultPageSize must be <= MaxPageSize")
    .ValidateOnStart();
app.MapGet("/items", (int? pageSize, IOptions<PagingOptions> options) => ...);
```
