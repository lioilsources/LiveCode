#:package Microsoft.AspNetCore.TestHost
// Example 01 — pořadí request pipeline, změřené výpisem.
//
//   cd cs && dotnet run lessons/G5-aspnet-pipeline/examples/01-pipeline-order.cs
//
// Každá vrstva vypíše řádek ve chvíli, kdy běží. Requesty projdou vším, spadnou
// na validaci, na rozbitém JSONu, na query parametru, na autentizaci,
// na autorizaci, na routingu (404, 405), na výjimce a na rate limiteru.
//
// Nest: M → G → I → P → H → I → F. FastAPI: middleware → routing → dependencies
// → validace. ASP.NET Core: middleware (v pořadí app.Use…) → routing → auth
// middleware → endpoint filtry → handler. Validace z AddValidation() je
// endpoint filtr, který běží PŘED tvými filtry.
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder();
builder.WebHost.UseTestServer();
builder.Logging.ClearProviders();
builder.Services.AddProblemDetails();            // jednotné chyby: application/problem+json
builder.Services.AddValidation();                // DataAnnotations na parametrech minimal API (.NET 10)
builder.Services.AddAuthentication("ApiKey")
    .AddScheme<AuthenticationSchemeOptions, ApiKeyHandler>("ApiKey", null);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("AdminOnly", p => p.RequireRole("admin"));
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;   // default je 503!
    o.AddFixedWindowLimiter("one-per-hour", w => { w.PermitLimit = 1; w.Window = TimeSpan.FromHours(1); });
});

var app = builder.Build();

// ── pipeline: pořadí app.Use… = pořadí průchodu ────────────────────────────
app.UseExceptionHandler();                       // úplně vně: chytí výjimku odkudkoli pod sebou
app.Use(async (ctx, next) =>
{
    Log("1", $"middleware před routingem   endpoint={ctx.GetEndpoint()?.DisplayName ?? "null"}");
    await next(ctx);
    Log("1", $"middleware před routingem ← {ctx.Response.StatusCode}");
});
app.UseRouting();                                // tady se vybere endpoint (404/405 až na konci)
app.Use(async (ctx, next) =>
{
    Log("2", $"middleware po routingu      endpoint={ctx.GetEndpoint()?.DisplayName ?? "null"}");
    await next(ctx);
});
app.UseAuthentication();                         // kdo jsi → ctx.User (handler vypíše „3")
app.UseAuthorization();                          // smíš? → 401 challenge / 403 forbid
app.UseRateLimiter();                            // po routingu, ať zná policy endpointu
app.Use(async (ctx, next) =>
{
    Log("4", $"middleware po auth          user={ctx.User.Identity?.Name ?? "anonym"}");
    await next(ctx);
});

// ── endpointy ──────────────────────────────────────────────────────────────
var orders = app.MapGroup("/orders")
    .RequireAuthorization()
    .AddEndpointFilter(async (c, next) =>
    {
        Log("5", $"group filter                args=[{string.Join(", ", c.Arguments)}]");
        var result = await next(c);
        Log("5", $"group filter ←              result={result?.GetType().Name}");
        return result;
    });

orders.MapPost("/", (OrderIn order) =>
    {
        Log("7", $"handler                     {order}");
        return TypedResults.Created($"/orders/1", order);
    })
    .AddEndpointFilter(async (c, next) => { Log("6", "endpoint filter"); return await next(c); });

orders.MapGet("/", (int page) =>
    {
        Log("7", $"handler                     page={page}");
        return TypedResults.Ok(new { page });
    })
    .AddEndpointFilter(async (c, next) => { Log("6", "endpoint filter"); return await next(c); });

orders.MapDelete("/{id:int}", (int id) => TypedResults.NoContent()).RequireAuthorization("AdminOnly");
orders.MapGet("/boom", string () => throw new InvalidOperationException("connection string=secret"));
orders.MapGet("/limited", () => "ok").RequireRateLimiting("one-per-hour");

await app.StartAsync();
var client = app.GetTestClient();

await Send("POST", "/orders", """{"sku":"book","qty":2}""", "user");
await Send("POST", "/orders", """{"sku":"","qty":0}""", "user");
await Send("POST", "/orders", """{"sku":""", "user");
await Send("GET", "/orders?page=abc", null, "user");
await Send("POST", "/orders", """{"sku":""}""", null);
await Send("DELETE", "/orders/1", null, "user");
await Send("GET", "/nope", null, null);
await Send("PUT", "/orders", null, "user");
await Send("GET", "/orders/boom", null, "user");
await Send("GET", "/orders/limited", null, "user");
await Send("GET", "/orders/limited", null, "user");

async Task Send(string method, string url, string? json, string? apiKey)
{
    Console.WriteLine($"\n{method} {url} {json} key={apiKey ?? "-"}");
    var request = new HttpRequestMessage(new HttpMethod(method), url);
    if (json is not null) request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
    if (apiKey is not null) request.Headers.Add("X-Api-Key", apiKey);
    var response = await client.SendAsync(request);
    var body = await response.Content.ReadAsStringAsync();
    body = Regex.Replace(body, @",""traceId"":""[^""]*""", "");      // traceId je pokaždé jiné
    var allow = response.Content.Headers.Allow.Count > 0 ? $" Allow: {string.Join(",", response.Content.Headers.Allow)}" : "";
    if (body.Length > 0) body = " " + body;
    Console.WriteLine($"→ {(int)response.StatusCode} {response.Content.Headers.ContentType?.MediaType ?? "(bez těla)"}{allow}{body}");
}

static void Log(string step, string text) => Console.WriteLine($"   {step}  {text}");

// ⚠️ veřejný typ: validační source generator internal typy přeskočí (validace by tiše neběžela)
public record OrderIn([Required] string Sku, [Range(1, 100)] int Qty);

// Autentizace API klíčem: „user" → přihlášený, „admin" → přihlášený s rolí admin.
sealed class ApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        Console.WriteLine("   3  authentication handler");
        if (!Request.Headers.TryGetValue("X-Api-Key", out var key))
            return Task.FromResult(AuthenticateResult.NoResult());
        List<Claim> claims = [new(ClaimTypes.Name, key.ToString())];
        if (key == "admin") claims.Add(new(ClaimTypes.Role, "admin"));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
// Výstup:
//
//
// POST /orders {"sku":"book","qty":2} key=user
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=HTTP: POST /orders/
//    3  authentication handler
//    4  middleware po auth          user=user
//    5  group filter                args=[OrderIn { Sku = book, Qty = 2 }]
//    6  endpoint filter
//    7  handler                     OrderIn { Sku = book, Qty = 2 }
//    5  group filter ←              result=Created`1
//    1  middleware před routingem ← 201
// → 201 application/json {"sku":"book","qty":2}
//
// POST /orders {"sku":"","qty":0} key=user
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=HTTP: POST /orders/
//    3  authentication handler
//    4  middleware po auth          user=user
//    1  middleware před routingem ← 400
// → 400 application/problem+json {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"Sku":["The Sku field is required."],"Qty":["The field Qty must be between 1 and 100."]}}
//
// POST /orders {"sku": key=user
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=HTTP: POST /orders/
//    3  authentication handler
//    4  middleware po auth          user=user
//    1  middleware před routingem ← 400
// → 400 (bez těla)
//
// GET /orders?page=abc  key=user
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=HTTP: GET /orders/
//    3  authentication handler
//    4  middleware po auth          user=user
//    5  group filter                args=[0]
//    6  endpoint filter
//    5  group filter ←              result=EmptyHttpResult
//    1  middleware před routingem ← 400
// → 400 (bez těla)
//
// POST /orders {"sku":""} key=-
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=HTTP: POST /orders/
//    3  authentication handler
//    1  middleware před routingem ← 401
// → 401 (bez těla)
//
// DELETE /orders/1  key=user
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=HTTP: DELETE /orders/{id:int}
//    3  authentication handler
//    1  middleware před routingem ← 403
// → 403 (bez těla)
//
// GET /nope  key=-
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=null
//    3  authentication handler
//    4  middleware po auth          user=anonym
//    1  middleware před routingem ← 404
// → 404 (bez těla)
//
// PUT /orders  key=user
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=405 HTTP Method Not Supported
//    3  authentication handler
//    4  middleware po auth          user=user
//    1  middleware před routingem ← 405
// → 405 (bez těla) Allow: GET,POST
//
// GET /orders/boom  key=user
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=HTTP: GET /orders/boom
//    3  authentication handler
//    4  middleware po auth          user=user
//    5  group filter                args=[]
// → 500 application/problem+json {"type":"https://tools.ietf.org/html/rfc9110#section-15.6.1","title":"An error occurred while processing your request.","status":500}
//
// GET /orders/limited  key=user
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=HTTP: GET /orders/limited
//    3  authentication handler
//    4  middleware po auth          user=user
//    5  group filter                args=[]
//    5  group filter ←              result=String
//    1  middleware před routingem ← 200
// → 200 text/plain ok
//
// GET /orders/limited  key=user
//    1  middleware před routingem   endpoint=null
//    2  middleware po routingu      endpoint=HTTP: GET /orders/limited
//    3  authentication handler
//    1  middleware před routingem ← 429
// → 429 (bez těla)
//
// Všimni si:
// - pořadí app.Use… je pořadí průchodu; první registrovaný je VNĚJŠÍ (opak FastAPI),
// - middleware před UseRouting endpoint nezná (null), po něm už ano — i „405" je endpoint,
// - autentizace běží pro každý request, i pro 404; 401 a 403 vzniknou v UseAuthorization
//   a dál se nejde (řádek „4" chybí), takže nepřihlášený s rozbitým tělem dostane 401, ne 400,
// - validace (AddValidation) i rozbitý JSON vrátí 400 DŘÍV, než se spustí tvoje filtry,
// - nenaparsovaný query parametr je jinak: filtry běží (vidí page=0!), handler ne, 400,
// - 404 a 405 vzniknou až na konci pipeline (endpoint chybí nebo je to „405 endpoint"),
// - výjimka přeskočí cestu ven (řádek „1 ←" chybí), odpověď vyrobí UseExceptionHandler;
//   text výjimky ven nejde,
// - 429 jen proto, že RejectionStatusCode je nastavený (default 503); tělo nemá,
//   to by doplnil až UseStatusCodePages.
