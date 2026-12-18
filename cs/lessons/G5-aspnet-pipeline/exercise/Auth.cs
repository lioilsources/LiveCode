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

    /// <summary>TODO: ClaimsPrincipal → User (NameIdentifier = Id, Name = Name).</summary>
    public static User ToUser(this ClaimsPrincipal principal) => throw new NotImplementedException("TODO");
}

public sealed class ApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    /// <summary>
    /// TODO: hlavička X-Api-Key → uživatel z ApiKeys.Users.
    /// Chybí → NoResult(); neznámý klíč → Fail(...);
    /// jinak ticket s claims NameIdentifier a Name.
    /// </summary>
    protected override Task<AuthenticateResult> HandleAuthenticateAsync() => throw new NotImplementedException("TODO");

    // TODO: HandleChallengeAsync → 401 a hlavička WWW-Authenticate: ApiKey
    //       (tělo ProblemDetails doplní UseStatusCodePages)
}
