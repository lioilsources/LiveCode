// Task 01 — Todo CRUD. Zadání: README.md.

public static class App
{
    /// <summary>Nová aplikace s vlastním (prázdným) úložištěm. Test ji staví pro každý test znovu.</summary>
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();

        // TODO: služby — validace, ProblemDetails, TimeProvider, TodoService (jaký lifetime?)

        // Až PO výchozích registracích: poslední registrace vyhrává, test tak přebije hodiny.
        configure?.Invoke(builder);

        var app = builder.Build();

        // TODO: middleware a pět endpointů pod /todos:
        // POST "/", GET "/", GET "/{id}", PATCH "/{id}", DELETE "/{id}"

        return app;
    }
}
