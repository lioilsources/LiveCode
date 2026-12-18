// DRILL 06 — MapGroup a endpoint modul jako extension metoda
//            (≈ Go subrouter s prefixem, Nest @Controller('todos'), FastAPI APIRouter(prefix=))
//
// Napiš:
//
//   public record Todo(int Id, string Title, bool Done)
//   public record TodoCreate([Required, StringLength(100, MinimumLength = 1)] string Title)
//
//   public class TodoStore               — singleton, thread-safe, id od 1
//       List<Todo> All()  (podle Id), Todo? Find(int id), Todo Add(string title),
//       Todo? MarkDone(int id)
//
//   public static class TodoEndpoints
//   {
//       public static RouteGroupBuilder MapTodos(this IEndpointRouteBuilder app)
//   }
//       — skupina "/api/todos" s .WithTags("todos"), handlery jako static metody:
//
//       GET  /api/todos                → 200 [Todo…]
//       GET  /api/todos/{id:int}       → 200 Todo | 404
//       POST /api/todos                → 201 + Location /api/todos/{id} | 400 (prázdný title)
//       PUT  /api/todos/{id:int}/done  → 200 Todo s "done":true | 404
//
//   public static class App { public static WebApplication Build(Action<WebApplicationBuilder>? configure = null) }
//       — AddValidation(), AddSingleton<TodoStore>(), configure, Build, app.MapTodos()
//
// MapTodos smí počítat jen s tím, že TodoStore je v DI (test ho volá i na vlastní appce).
//
// Sval: `var group = app.MapGroup("/api/todos").WithTags("todos");`,
//       `group.MapGet("", All); group.MapGet("/{id:int}", Get);`,
//       `static Results<Ok<Todo>, NotFound> Get(int id, TodoStore store) => …`.
//
//   dotnet test lessons/G4-aspnet-basics/drills/06-route-group
