// DRILL 03 — query, hlavička a [AsParameters] s validací
//            (≈ r.URL.Query().Get + strconv + ruční if; FastAPI Query(ge=, le=))
//
// Napiš:
//
//   public record SearchQuery(…)        — parametry jedné routy v jednom recordu
//       Q          string, povinný, 2–50 znaků
//       Limit      int 1–100, default 20
//       Offset     int ≥ 0, default 0
//       Sort       string "asc" nebo "desc", default "asc"
//       Tag        string[]?, opakovatelný ?tag=a&tag=b, chybí → []
//       RequestId  string? z hlavičky X-Request-Id, chybí → null
//
//   public static class App { public static WebApplication Build(Action<WebApplicationBuilder>? configure = null) }
//       — AddValidation() + AddProblemDetails()
//
//   GET /search → 200 a vrať rovnou ten record:
//       {"q":"dune","limit":20,"offset":0,"sort":"asc","tag":[],"requestId":null}
//
//   Chybějící q nebo limit=abc → 400 (binding). limit=500, q=d, sort=up → 400
//   ProblemDetails s `errors` pro Limit, Q, Sort. Ani jeden `if` nepíšeš.
//
// ⚠️ Record musí být public, jinak ho AddValidation tiše přeskočí.
// ⚠️ Sort jako enum by "desc" odmítl (enum z query je case-sensitive) a "5" pustil.
//
// Sval: `([AsParameters] SearchQuery query) => query`,
//       `[Range(1, 100)] int Limit = 20`, `[AllowedValues("asc", "desc")]`,
//       `[StringLength(50, MinimumLength = 2)]`, `[FromHeader(Name = "X-Request-Id")]`.
//
//   dotnet test lessons/G4-aspnet-basics/drills/03-params-binding
