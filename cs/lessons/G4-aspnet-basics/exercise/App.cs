// Books API: tenké endpointy → BooksService. Appku staví App.Build(), test si přes
// configure zapne TestServer a případně vymění službu.

public static class App
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        // TODO: validace, ProblemDetails, JSON bez čísel ve stringu ("1965" → 400),
        //       BooksService se správným lifetimem
        configure?.Invoke(builder);   // nech až za svými registracemi: test override musí vyhrát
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
        // TODO: každý endpoint jen deleguje na BooksService a vrací TypedResults
        //   GET    /books?author=      → 200 [Book…]
        //   GET    /books/{id:int}     → 200 Book | 404 ProblemDetails "book <id> not found"
        //   POST   /books              → 201 + Location /books/{id} | 409
        //   PATCH  /books/{id:int}     → 200 Book | 404 | 409
        //   DELETE /books/{id:int}     → 204 | 404
        return group;
    }
}
