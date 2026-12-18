// EXAMPLE 03 — appka pod testem: továrna App.Build(configure), závislosti přes DI, čas přes TimeProvider.
//              Testy na TestServeru jsou vedle v TodoApiTests.cs.
//
//   dotnet test lessons/G6-testing-data/examples/03-api-tests
//
// Konvence tohohle repa (≈ Go `newServer(deps)` + httptest, FastAPI `create_app()`):
// každý test si postaví VLASTNÍ appku a přes `configure` vymění, co potřebuje.
// Velký projekt s Program.cs testuje WebApplicationFactory — viz 03-api-tests-wafactory/.

using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http.HttpResults;

public record Todo(int Id, string Title, DateTimeOffset CreatedAt);

// ⚠️ public: validační generátor (.NET 10, AddValidation) vidí jen veřejné typy.
//    Interní record by prošel bez jediné kontroly.
public record CreateTodo([Required, StringLength(100)] string Title);

public interface ITodoRepository
{
    Todo Add(string title, DateTimeOffset createdAt);
    Todo? Get(int id);
}

public sealed class InMemoryTodoRepository : ITodoRepository
{
    private readonly ConcurrentDictionary<int, Todo> _rows = new();   // singleton → souběžné requesty
    private int _lastId;

    public Todo Add(string title, DateTimeOffset createdAt)
    {
        var todo = new Todo(Interlocked.Increment(ref _lastId), title, createdAt);
        _rows[todo.Id] = todo;
        return todo;
    }

    public Todo? Get(int id) => _rows.GetValueOrDefault(id);
}

public static class App
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();                            // chyby jako application/problem+json
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ITodoRepository, InMemoryTodoRepository>();

        configure?.Invoke(builder);   // AŽ po výchozích registracích: poslední registrace vyhrává

        var app = builder.Build();

        app.MapPost("/todos", (CreateTodo body, ITodoRepository repo, TimeProvider time) =>
        {
            var todo = repo.Add(body.Title.Trim(), time.GetUtcNow());
            return TypedResults.Created($"/todos/{todo.Id}", todo);
        });

        app.MapGet("/todos/{id:int}", Results<Ok<Todo>, ProblemHttpResult> (int id, ITodoRepository repo) =>
            repo.Get(id) is { } todo
                ? TypedResults.Ok(todo)
                : TypedResults.Problem(detail: $"todo {id} not found", statusCode: StatusCodes.Status404NotFound));

        return app;
    }
}
