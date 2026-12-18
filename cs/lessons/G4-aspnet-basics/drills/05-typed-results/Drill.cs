// DRILL 05 — TypedResults, Results<…> a ProblemDetails
//            (≈ http.Error(w, msg, 404) + w.WriteHeader(204); FastAPI HTTPException)
//
// Napiš:
//
//   public record Note(string Slug, string Text)
//
//   public class NoteStore               — úložiště v paměti, thread-safe
//                                          (ConcurrentDictionary<string, Note>: TryAdd, TryGetValue, TryRemove)
//
//   public static class App { public static WebApplication Build(Action<WebApplicationBuilder>? configure = null) }
//       — AddProblemDetails(), NoteStore jako singleton
//
//   POST   /notes         → 201 + Location /notes/{slug} + tělo Note
//                           409 ProblemDetails, detail "note <slug> already exists"
//   GET    /notes/{slug}  → 200 + Note
//                           404 ProblemDetails, detail "note <slug> not found"
//   DELETE /notes/{slug}  → 204 bez těla
//                           404 jako GET
//
// Handlery vrací konkrétní union typy, ne IResult:
//   Results<Created<Note>, ProblemHttpResult>, Results<Ok<Note>, ProblemHttpResult>,
//   Results<NoContent, ProblemHttpResult>
// (test to pozná z metadat endpointu: Results.Created(...) žádná nemá)
//
// Sval: `using Microsoft.AspNetCore.Http.HttpResults;`,
//       `TypedResults.Created($"/notes/{note.Slug}", note)`,
//       `TypedResults.Problem($"note {slug} not found", statusCode: 404)`,
//       `TypedResults.NoContent()`.
//
//   dotnet test lessons/G4-aspnet-basics/drills/05-typed-results
