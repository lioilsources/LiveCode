// DRILL 01 — minimal API z prázdné stránky (≈ mux.HandleFunc("GET /items/{id}", h) + strconv.Atoi)
//
// Napiš:
//
//   public static class App
//   {
//       public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
//   }
//
//   CreateBuilder() → configure?.Invoke(builder) → Build() → Map… → return app
//   (test si přes configure zapne TestServer)
//
//   GET /health         → 200 {"status":"ok"}
//   GET /items/count    → 200 {"count":0}
//   GET /items/{id}     → 200 {"id":21,"double":42,"q":null}
//       - id je int s route constraintem: /items/abc → 404 (routa nesedí), ne 400
//       - q je volitelný query parametr: ?q=dune → "q":"dune"
//   POST /items/21      → 405 (nepíšeš nic, POST prostě nemapuješ)
//
// Sval: `app.MapGet("/items/{id:int}", (int id, string? q) => new { id, Double = id * 2, q })`,
//       anonymní objekt → JSON v camelCase.
//
//   dotnet test lessons/G4-aspnet-basics/drills/01-route-basics
