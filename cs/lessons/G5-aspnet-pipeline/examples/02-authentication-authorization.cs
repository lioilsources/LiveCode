#:package Microsoft.AspNetCore.TestHost
// Example 02 — autentizace vs autorizace: API klíč, role, policy, 401 vs 403.
//
//   cd cs && dotnet run lessons/G5-aspnet-pipeline/examples/02-authentication-authorization.cs
//
// Autentizace = „kdo jsi" (AuthenticationHandler → ctx.User). Autorizace = „smíš?"
// (policy → 401 challenge, nebo 403 forbid). Nest: AuthGuard + RolesGuard;
// FastAPI: get_current_user + require_role; Go: middleware, který dá user do ctx.
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Options;

var builder = WebApplication.CreateBuilder();
builder.WebHost.UseTestServer();
builder.Logging.ClearProviders();
builder.Services.AddProblemDetails();
builder.Services.AddAuthentication(ApiKeyHandler.SchemeName)                    // default schéma
    .AddScheme<AuthenticationSchemeOptions, ApiKeyHandler>(ApiKeyHandler.SchemeName, null);
builder.Services.AddAuthorizationBuilder()
    // fallback = policy pro endpointy BEZ [Authorize]/RequireAuthorization: „zamkni vše"
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
    .AddPolicy("AdminOnly", p => p.RequireRole("admin"))
    .AddPolicy("CanPublish", p => p.RequireAssertion(ctx =>
        ctx.User.IsInRole("admin") || ctx.User.HasClaim("scope", "articles:publish")));
builder.Services.AddSingleton<IAuthorizationHandler, OwnerHandler>();

var app = builder.Build();
app.UseStatusCodePages();                         // prázdné 401/403/404 dostanou ProblemDetails tělo
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => "ok").AllowAnonymous();                          // díra ve fallbacku
app.MapGet("/me", (ClaimsPrincipal user) => new                              // ≈ @CurrentUser()
{
    id = user.FindFirstValue(ClaimTypes.NameIdentifier),
    name = user.Identity?.Name,
    roles = user.FindAll(ClaimTypes.Role).Select(c => c.Value),
});
app.MapDelete("/users/{id:int}", (int id) => TypedResults.NoContent()).RequireAuthorization("AdminOnly");
app.MapPost("/articles/{id:int}/publish", (int id, ClaimsPrincipal user) =>
    TypedResults.Ok(new { id, publishedBy = user.Identity!.Name })).RequireAuthorization("CanPublish");

// resource-based: o přístupu rozhoduje i DATO (vlastník), ne jen user → IAuthorizationService v handleru
app.MapGet("/documents/{id:int}", async (int id, ClaimsPrincipal user, IAuthorizationService auth) =>
{
    var doc = new Document(id, OwnerId: id == 1 ? "u1" : "u2");
    var result = await auth.AuthorizeAsync(user, doc, new OwnerRequirement());
    return result.Succeeded ? Results.Ok(doc) : Results.Forbid();             // přihlášený → 403
});

// 🧨 dvě pasti v handleru: Unauthorized() nevolá challenge, Forbid() dá 403 i anonymovi
app.MapGet("/trap/unauthorized", () => TypedResults.Unauthorized()).AllowAnonymous();
app.MapGet("/trap/forbid", () => TypedResults.Forbid()).AllowAnonymous();
app.MapGet("/trap/challenge", () => TypedResults.Challenge()).AllowAnonymous();

await app.StartAsync();
var client = app.GetTestClient();

Console.WriteLine("── autentizace: 401 = challenge ──");
await Send("GET", "/health", null);
await Send("GET", "/me", null);
await Send("GET", "/me", "nope");
await Send("GET", "/me", "key-alice");
Console.WriteLine("\n── autorizace: 403 = forbid ──");
await Send("DELETE", "/users/7", null);
await Send("DELETE", "/users/7", "key-alice");
await Send("DELETE", "/users/7", "key-root");
await Send("POST", "/articles/3/publish", "key-alice");
await Send("POST", "/articles/3/publish", "key-bob");
await Send("POST", "/articles/3/publish", "key-root");
Console.WriteLine("\n── resource-based ──");
await Send("GET", "/documents/1", "key-alice");
await Send("GET", "/documents/2", "key-alice");
Console.WriteLine("\n── fallback policy a neznámá routa ──");
await Send("GET", "/nope", null);
await Send("GET", "/nope", "key-alice");
Console.WriteLine("\n── pasti ──");
await Send("GET", "/trap/unauthorized", null);
await Send("GET", "/trap/challenge", null);
await Send("GET", "/trap/forbid", null);

async Task Send(string method, string url, string? apiKey)
{
    var request = new HttpRequestMessage(new HttpMethod(method), url);
    if (apiKey is not null) request.Headers.Add("X-Api-Key", apiKey);
    var response = await client.SendAsync(request);
    var body = await response.Content.ReadAsStringAsync();
    var title = System.Text.Json.Nodes.JsonNode.Parse(body.StartsWith('{') ? body : "{}")?["title"];
    var shown = response.Content.Headers.ContentType?.MediaType == "application/problem+json" ? $"problem title={title}" : body;
    var challenge = response.Headers.WwwAuthenticate.Count > 0 ? $" WWW-Authenticate: {response.Headers.WwwAuthenticate}" : "";
    Console.WriteLine($"{method,-6} {url,-22} key={apiKey ?? "-",-9} → {(int)response.StatusCode}{challenge} {shown}");
}

record Document(int Id, string OwnerId);
sealed class OwnerRequirement : IAuthorizationRequirement;

sealed class OwnerHandler : AuthorizationHandler<OwnerRequirement, Document>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, OwnerRequirement requirement, Document resource)
    {
        if (context.User.FindFirstValue(ClaimTypes.NameIdentifier) == resource.OwnerId)
            context.Succeed(requirement);                 // nic nevoláš = neprošlo
        return Task.CompletedTask;
    }
}

sealed class ApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "ApiKey";

    // v reálu DB / secret manager; klíče porovnávej CryptographicOperations.FixedTimeEquals
    static readonly Dictionary<string, (string Id, string Name, string[] Roles, string[] Scopes)> Keys = new()
    {
        ["key-alice"] = ("u1", "alice", [], []),
        ["key-bob"] = ("u2", "bob", [], ["articles:publish"]),
        ["key-root"] = ("u0", "root", ["admin"], []),
    };

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var key))
            return Task.FromResult(AuthenticateResult.NoResult());            // „tohle schéma se nevyjadřuje"
        if (!Keys.TryGetValue(key.ToString(), out var u))
            return Task.FromResult(AuthenticateResult.Fail("invalid API key")); // vyjádřilo se: neplatí

        List<Claim> claims = [new(ClaimTypes.NameIdentifier, u.Id), new(ClaimTypes.Name, u.Name)];
        claims.AddRange(u.Roles.Select(r => new Claim(ClaimTypes.Role, r)));
        claims.AddRange(u.Scopes.Select(s => new Claim("scope", s)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName)); // authenticationType ≠ null → IsAuthenticated
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    // 401 má říct, JAK se přihlásit; default nastaví jen status
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = SchemeName;
        return Task.CompletedTask;
    }
}
// Výstup:
//
// ── autentizace: 401 = challenge ──
// GET    /health                key=-         → 200 ok
// GET    /me                    key=-         → 401 WWW-Authenticate: ApiKey problem title=Unauthorized
// GET    /me                    key=nope      → 401 WWW-Authenticate: ApiKey problem title=Unauthorized
// GET    /me                    key=key-alice → 200 {"id":"u1","name":"alice","roles":[]}
//
// ── autorizace: 403 = forbid ──
// DELETE /users/7               key=-         → 401 WWW-Authenticate: ApiKey problem title=Unauthorized
// DELETE /users/7               key=key-alice → 403 problem title=Forbidden
// DELETE /users/7               key=key-root  → 204
// POST   /articles/3/publish    key=key-alice → 403 problem title=Forbidden
// POST   /articles/3/publish    key=key-bob   → 200 {"id":3,"publishedBy":"bob"}
// POST   /articles/3/publish    key=key-root  → 200 {"id":3,"publishedBy":"root"}
//
// ── resource-based ──
// GET    /documents/1           key=key-alice → 200 {"id":1,"ownerId":"u1"}
// GET    /documents/2           key=key-alice → 403 problem title=Forbidden
//
// ── fallback policy a neznámá routa ──
// GET    /nope                  key=-         → 401 WWW-Authenticate: ApiKey problem title=Unauthorized
// GET    /nope                  key=key-alice → 404 problem title=Not Found
//
// ── pasti ──
// GET    /trap/unauthorized     key=-         → 401 problem title=Unauthorized
// GET    /trap/challenge        key=-         → 401 WWW-Authenticate: ApiKey problem title=Unauthorized
// GET    /trap/forbid           key=-         → 403 problem title=Forbidden
//
// Všimni si:
// - chybějící i neplatný klíč = 401 s WWW-Authenticate (challenge schématu),
// - přihlášený bez role/claimu = 403 (forbid); nepřihlášený na admin routě = 401, ne 403,
// - fallback policy zamkne i NEZNÁMOU routu: anonym dostane 401 místo 404,
// - RequireAssertion = „role NEBO claim"; víc Require… v jedné policy = A ZÁROVEŇ,
// - TypedResults.Unauthorized() nastaví jen 401 (bez WWW-Authenticate); Challenge() zavolá schéma,
// - TypedResults.Forbid() dá 403 i anonymovi — v handleru nejdřív rozliš, jestli je user přihlášený.
