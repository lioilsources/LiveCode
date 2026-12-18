// DRILL 04 — vstupní a výstupní DTO s validací
//            (≈ Nest DTO + class-validator + whitelist, Pydantic model + extra="forbid")
//
// Napiš:
//
//   public record UserCreate(…)          — co klient posílá
//       Email     string, povinný, tvar e-mailu
//       Name      string, povinný, 2–50 znaků
//       Password  string, povinný, aspoň 8 znaků
//       Age       int?, volitelný, 0–150
//     + neznámé pole v JSON je chyba (400)
//
//   public record UserOut(int Id, string Email, string Name, int? Age)   — BEZ hesla
//
//   public static class App { public static WebApplication Build(Action<WebApplicationBuilder>? configure = null) }
//       — AddValidation() + AddProblemDetails()
//
//   POST /users → 201, hlavička Location: /users/1, tělo UserOut
//                 id je zatím natvrdo 1 (úložiště přijde v drillu 05)
//   neplatný vstup → 400 application/problem+json s `errors` podle jména vlastnosti
//
// ⚠️ Record musí být public: interní typ AddValidation tiše přeskočí a projde cokoli.
//
// Sval: `[Required, EmailAddress] string Email`, `[Range(0, 150)] int? Age = null`,
//       `[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]` na recordu,
//       `TypedResults.Created($"/users/{id}", new UserOut(...))`.
//
//   dotnet test lessons/G4-aspnet-basics/drills/04-dto-validation
