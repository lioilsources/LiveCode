// Autentizace API klíčem: hlavička X-Api-Key → ClaimsPrincipal.
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

public sealed record User(string Id, string Name);

public static class ApiKeys
{
    public const string SchemeName = "ApiKey";

    // API klíč → uživatel (v reálu tabulka / secret manager)
    public static readonly IReadOnlyDictionary<string, User> Users = new Dictionary<string, User>
    {
        ["key-alice"] = new("u1", "alice"),
        ["key-bob"] = new("u2", "bob"),
    };

    public static User ToUser(this ClaimsPrincipal principal) =>
        new(principal.FindFirstValue(ClaimTypes.NameIdentifier)!, principal.Identity!.Name!);
}

public sealed class ApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Api-Key", out var key))
            return Task.FromResult(AuthenticateResult.NoResult());
        if (!ApiKeys.Users.TryGetValue(key.ToString(), out var user))
            return Task.FromResult(AuthenticateResult.Fail("invalid API key"));

        Claim[] claims = [new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.Name)];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = ApiKeys.SchemeName;
        return Task.CompletedTask;                     // tělo doplní UseStatusCodePages
    }
}
