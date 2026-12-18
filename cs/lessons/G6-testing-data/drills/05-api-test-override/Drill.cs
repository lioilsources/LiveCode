// DRILL 05 — testovatelná appka: App.Build(configure) + repozitář z DI, který test vymění
//
// Napiš (všechno v tomhle souboru, global namespace):
//
//   public record Note(int Id, string Title);
//   public record NoteIn([Required, StringLength(100)] string Title);     ⚠️ public, jinak validace nepoběží
//
//   public interface INotesRepository
//   {
//       Note Add(string title);
//       Note? Get(int id);
//   }
//
//   public sealed class InMemoryNotesRepository : INotesRepository        id od 1, stav na INSTANCI
//
//   public static class App
//   {
//       public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
//           - WebApplication.CreateBuilder(), AddValidation(), INotesRepository → InMemoryNotesRepository (singleton)
//           - configure?.Invoke(builder) AŽ PO svých registracích, těsně před builder.Build():
//             test tam přidá `AddSingleton<INotesRepository>(fake)` a poslední registrace vyhrává
//           - POST /notes        tělo NoteIn → 201, Location /notes/{id}, tělo Note
//           - GET  /notes/{id:int}  → 200 Note, neznámé id → 404
//           - obě routy berou INotesRepository parametrem handleru (z DI), nic statického
//   }
//
// Test vyrobí appku na TestServeru, podstrčí fake a ověří, že routy sahají jen na něj
// (≈ FastAPI dependency_overrides, Nest overrideProvider). Další test hlídá, že dvě appky
// nesdílejí data: žádné `static` úložiště.
//
// Sval: `using System.ComponentModel.DataAnnotations;`, `builder.Services.AddSingleton<I, Impl>()`,
//       `app.MapPost("/notes", (NoteIn body, INotesRepository repo) => TypedResults.Created(...))`,
//       `repo.Get(id) is { } note ? Results.Ok(note) : Results.NotFound()`.
//
//   dotnet test lessons/G6-testing-data/drills/05-api-test-override
