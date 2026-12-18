// DRILL 01 — dva middleware a jejich pořadí (≈ Go: handler zabalený do dvou func(http.Handler) http.Handler)
//
// Napiš:
//
//   public static class App
//   {
//       public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
//   }
//
//  - WebApplication.CreateBuilder(), zavolej configure(builder), pak Build()
//  1. middleware request id (VNĚJŠÍ, registruj ho první):
//     - hlavička X-Request-Id z requestu, jinak Guid.NewGuid().ToString("N")
//     - ulož do ctx.Items["RequestId"]
//     - do odpovědi ji dej přes ctx.Response.OnStarting(...), ne přímo před next
//  2. middleware na chyby (VNITŘNÍ):
//     - try { await next(ctx); } catch (Exception) when (!ctx.Response.HasStarted)
//     - ctx.Response.Clear() (smaže i hlavičky!), pak 500 a JSON
//       { "error": "internal", "requestId": <id z Items> }  → ctx.Response.WriteAsJsonAsync(...)
//  3. routy:
//     - GET /ping    → { "pong": true }
//     - GET /whoami  → { "requestId": <ctx.Items["RequestId"]> }
//     - GET /boom    → throw new InvalidOperationException("boom")   (handler s explicitním typem: string () => throw ...)
//
//  ⚠️ I ta 500 musí nést X-Request-Id. Hlavička nastavená přímo před next zmizí
//     při Response.Clear(); OnStarting callback přežije.
//
// Sval: app.Use(async (ctx, next) => { ...; await next(ctx); ... });
//       ctx.Response.OnStarting(() => { ctx.Response.Headers["X-..."] = ...; return Task.CompletedTask; });
//
//   dotnet test lessons/G5-aspnet-pipeline/drills/01-middleware
