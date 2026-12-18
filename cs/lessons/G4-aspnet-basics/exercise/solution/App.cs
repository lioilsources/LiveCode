// Books API: tenké endpointy → BooksService. Appku staví App.Build(), test si přes
// configure zapne TestServer a případně vymění službu.
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.HttpResults;

public static class App
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();
        // Web default JSON čte čísla i ze stringu ("1965" → 1965). Strict = jen opravdové číslo.
        builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
        builder.Services.AddSingleton<BooksService>();   // AddScoped = prázdná knihovna v každém requestu
        configure?.Invoke(builder);                      // až po registracích: test override vyhraje
        var app = builder.Build();
        app.MapBooks();
        return app;
    }
}

public static class BookEndpoints
{
    public static RouteGroupBuilder MapBooks(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/books").WithTags("books");
        group.MapGet("", List);
        group.MapGet("/{id:int}", Get);
        group.MapPost("", Create);
        group.MapPatch("/{id:int}", Update);
        group.MapDelete("/{id:int}", Delete);
        return group;
    }

    static Ok<List<Book>> List(string? author, BooksService service) => TypedResults.Ok(service.FindAll(author));

    static Results<Ok<Book>, ProblemHttpResult> Get(int id, BooksService service) =>
        service.Find(id) is { } book ? TypedResults.Ok(book) : NotFound(id);

    static Results<Created<Book>, ProblemHttpResult> Create(BookCreate data, BooksService service)
    {
        try
        {
            var book = service.Create(data);
            return TypedResults.Created($"/books/{book.Id}", book);
        }
        catch (IsbnConflictException e)
        {
            return Conflict(e);
        }
    }

    static Results<Ok<Book>, ProblemHttpResult> Update(int id, BookUpdate patch, BooksService service)
    {
        try
        {
            return service.Update(id, patch) is { } book ? TypedResults.Ok(book) : NotFound(id);
        }
        catch (IsbnConflictException e)
        {
            return Conflict(e);
        }
    }

    static Results<NoContent, ProblemHttpResult> Delete(int id, BooksService service) =>
        service.Remove(id) ? TypedResults.NoContent() : NotFound(id);

    static ProblemHttpResult NotFound(int id) =>
        TypedResults.Problem($"book {id} not found", statusCode: StatusCodes.Status404NotFound);

    static ProblemHttpResult Conflict(IsbnConflictException e) =>
        TypedResults.Problem(e.Message, statusCode: StatusCodes.Status409Conflict);
}
