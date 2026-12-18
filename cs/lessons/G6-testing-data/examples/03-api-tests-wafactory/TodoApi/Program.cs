// EXAMPLE 03b — „skutečný" projekt: Program.cs s top-level statements, žádná továrna App.Build.
//               Testuje ho WebApplicationFactory<Program> ve vedlejším projektu TodoApi.Tests.
//
//   dotnet build lessons/G6-testing-data/examples/03-api-tests-wafactory/TodoApi.Tests
//   dotnet test  lessons/G6-testing-data/examples/03-api-tests-wafactory/TodoApi.Tests
//
// Tak vypadá většina firemních repozitářů: src/Api/Program.cs + tests/Api.Tests/ s ProjectReference.

using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ITodoStore, InMemoryTodoStore>();

var app = builder.Build();

app.MapGet("/now", (TimeProvider time) => TypedResults.Ok(new Now(time.GetUtcNow())));

app.MapGet("/todos/{id:int}", (int id, ITodoStore store) =>
    store.Get(id) is { } todo
        ? Results.Ok(todo)
        : Results.Problem(detail: $"todo {id} not found", statusCode: StatusCodes.Status404NotFound));

app.Run();   // pod WebApplicationFactory se sem nedojde: factory si host odchytí už v builder.Build()

public record Now(DateTimeOffset Utc);

public record TodoItem(int Id, string Title);

public interface ITodoStore
{
    TodoItem? Get(int id);
}

public sealed class InMemoryTodoStore : ITodoStore
{
    private readonly ConcurrentDictionary<int, TodoItem> _rows = new() { [1] = new TodoItem(1, "seeded in production code") };

    public TodoItem? Get(int id) => _rows.GetValueOrDefault(id);
}

// Top-level statements generují třídu Program, a ta je bez tohohle řádku `internal`, takže by na ni
// testovací projekt neviděl (WebApplicationFactory<Program>). Od .NET 10 ji ASP.NET Core
// zveřejní samo source generátorem; řádek níž je zápis, který potkáš ve všech starších projektech.
public partial class Program;
