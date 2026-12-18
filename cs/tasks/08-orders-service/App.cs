// Task 08 — aplikace. Zadání: README.md.

public static class App
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IInventory>(InMemoryInventory.Seeded());
        builder.Services.AddSingleton<OrdersService>();

        // TODO: handler doménových výjimek (IExceptionHandler), JSON: enum jako "reserved",
        //       čísla striktně ("2" není 2)

        // Až PO výchozích registracích: poslední registrace vyhrává, test tak přebije sklad a hodiny.
        configure?.Invoke(builder);

        var app = builder.Build();

        // TODO: middleware pro výjimky a tři endpointy:
        // POST /orders, GET /orders/{id}, POST /orders/{id}/cancel

        return app;
    }
}
