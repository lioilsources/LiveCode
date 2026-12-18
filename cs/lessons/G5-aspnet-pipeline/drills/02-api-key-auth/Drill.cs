// DRILL 02 — autentizace API klíčem: vlastní AuthenticationHandler (≈ Go: auth middleware jen kolem subrouteru)
//
// Napiš:
//
//   public sealed class ApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
//                                     ILoggerFactory logger, UrlEncoder encoder)
//       : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
//
//  - HandleAuthenticateAsync: hlavička X-Api-Key
//      chybí               → AuthenticateResult.NoResult()
//      "key-alice"         → claims NameIdentifier "u1", Name "alice"
//      "key-bob"           → claims NameIdentifier "u2", Name "bob"
//      jiný klíč           → AuthenticateResult.Fail("invalid API key")
//      úspěch: new ClaimsIdentity(claims, Scheme.Name) → ClaimsPrincipal → AuthenticationTicket
//  - HandleChallengeAsync: 401 a hlavička WWW-Authenticate: ApiKey
//
//   public static class App
//   {
//       public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
//   }
//
//  - AddAuthentication("ApiKey").AddScheme<AuthenticationSchemeOptions, ApiKeyHandler>("ApiKey", null)
//  - AddAuthorization()
//  - GET /health                → "ok"                      veřejné
//  - skupina /reports s RequireAuthorization() (jedno místo pro celou skupinu):
//      GET /reports             → { "owner": <Name> }
//      GET /reports/{id:int}    → { "id": id, "owner": <Name> }
//    jméno ber z parametru ClaimsPrincipal user (user.Identity!.Name)
//
//  ⚠️ 401 vznikne v UseAuthorization jako challenge tvého schématu; v handleru endpointu
//     ho nevracej (TypedResults.Unauthorized() hlavičku WWW-Authenticate nepošle).
//
// Sval: usings System.Security.Claims, System.Text.Encodings.Web,
//       Microsoft.AspNetCore.Authentication, Microsoft.Extensions.Options;
//       app.MapGroup("/reports").RequireAuthorization();
//
//   dotnet test lessons/G5-aspnet-pipeline/drills/02-api-key-auth
