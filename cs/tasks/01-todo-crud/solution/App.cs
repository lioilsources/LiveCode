// Task 01 — Todo CRUD. Vzorové řešení.
//
// Ručně (bez testů) si to pustíš přes vlastní Program.cs s App.Build().Run();
// tady stačí testy na TestServeru.

using Microsoft.AspNetCore.Http.HttpResults;
using System.ComponentModel.DataAnnotations;

public static class App
{
    /// <summary>Nová aplikace s vlastním (prázdným) úložištěm. Test ji staví pro každý test znovu.</summary>
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();

        builder.Services.AddValidation(); // DataAnnotations na parametrech a DTO → 400 ProblemDetails
        builder.Services.AddProblemDetails(); // chybové odpovědi jako application/problem+json
        builder.Services.AddSingleton(TimeProvider.System);
        // Singleton: úložiště žije s aplikací. AddScoped by dal každému requestu prázdné.
        builder.Services.AddSingleton<TodoService>();

        // Až PO výchozích registracích: poslední registrace vyhrává, test tak přebije hodiny.
        configure?.Invoke(builder);

        var app = builder.Build();
        app.UseStatusCodePages(); // prázdné 400/404 (chybný JSON, NotFound()) → ProblemDetails

        var todos = app.MapGroup("/todos");
        todos.MapPost("/", Create);
        todos.MapGet("/", List);
        todos.MapGet("/{id:guid}", GetById); // ne-GUID neprojde route constraintem → 404
        todos.MapPatch("/{id:guid}", Update);
        todos.MapDelete("/{id:guid}", Delete);

        return app;
    }

    // Tenké handlery: binding a HTTP kódy. Service přichází z DI jako parametr (≈ Depends).

    static Created<Todo> Create(TodoCreate body, TodoService service)
    {
        var todo = service.Create(body);
        return TypedResults.Created($"/todos/{todo.Id}", todo);
    }

    static Ok<IReadOnlyList<Todo>> List(
        TodoService service,
        bool? done,
        [Range(1, 100)] int limit = 50,
        [Range(0, int.MaxValue)] int offset = 0) =>
        TypedResults.Ok(service.List(done, limit, offset));

    // Results<A, B> = union typů výsledku: kompilátor i OpenAPI vidí obě větve.
    static Results<Ok<Todo>, NotFound> GetById(Guid id, TodoService service) =>
        service.Get(id) is { } todo ? TypedResults.Ok(todo) : TypedResults.NotFound();

    static Results<Ok<Todo>, NotFound> Update(Guid id, TodoUpdate body, TodoService service) =>
        service.Update(id, body) is { } todo ? TypedResults.Ok(todo) : TypedResults.NotFound();

    static Results<NoContent, NotFound> Delete(Guid id, TodoService service) =>
        service.Delete(id) ? TypedResults.NoContent() : TypedResults.NotFound();
}
