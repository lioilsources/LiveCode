// DRILL 03 — role, policy a přihlášený uživatel (≈ Go: closure requireRole("admin")(next) + UserFrom(ctx))
//
// Autentizaci máš hotovou: `HeaderAuthHandler` je dole v DrillTests.cs a test ho
// zaregistruje přes `configure`. Hlavičky: X-User: alice (jméno), X-Roles: admin,editor,
// X-Scopes: articles:publish. Bez X-User je request anonymní.
//
// Napiš:
//
//   public static class App
//   {
//       public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
//   }
//
//  - configure(builder) zavolej hned po CreateBuilder()
//  - builder.Services.AddAuthorizationBuilder() a dvě policy:
//      "AdminOnly"  → role admin
//      "CanPublish" → role admin NEBO claim "scope" = "articles:publish"   (RequireAssertion)
//  - routy:
//      GET    /public                       → "hello"                                  bez auth
//      GET    /me                           → { "name": ..., "roles": [...] }          přihlášený
//      DELETE /users/{id:int}               → 204                                      "AdminOnly"
//      POST   /articles/{id:int}/publish    → { "id": id, "publishedBy": <jméno> }    "CanPublish"
//    uživatele ber z parametru `ClaimsPrincipal user`; role = user.FindAll(ClaimTypes.Role)
//
//  ⚠️ Nepřihlášený na admin routě dostane 401, ne 403. Kontrolu role proto nedělej
//     v handleru (Forbid() dá 403 i anonymovi) — patří do policy.
//  ⚠️ Dvě Require… v jedné policy jsou A ZÁROVEŇ. „Nebo" = RequireAssertion.
//
// Sval: .AddPolicy("AdminOnly", p => p.RequireRole("admin"))
//       .AddPolicy("CanPublish", p => p.RequireAssertion(ctx => ctx.User.IsInRole("admin") || ctx.User.HasClaim(...)))
//       app.MapDelete(...).RequireAuthorization("AdminOnly");
//
//   dotnet test lessons/G5-aspnet-pipeline/drills/03-roles-policy
