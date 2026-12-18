// Task 08 — aplikace. Vzorové řešení.

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;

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

        builder.Services.AddExceptionHandler<DomainExceptionHandler>();
        builder.Services.ConfigureHttpJsonOptions(o =>
        {
            // Enum je defaultně číslo (0, 1). Ven chceme "reserved" / "cancelled".
            o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
            // 🧨 Web defaulty mají AllowReadingFromString: "qty": "2" by prošlo jako 2.
            o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict;
        });

        // Až PO výchozích registracích: poslední registrace vyhrává, test tak přebije sklad a hodiny.
        configure?.Invoke(builder);

        var app = builder.Build();
        app.UseExceptionHandler(); // DomainException → DomainExceptionHandler, ostatní → 500 ProblemDetails

        var orders = app.MapGroup("/orders");
        orders.MapPost("/", PlaceOrder);
        orders.MapGet("/{id:guid}", (Guid id, OrdersService service) => TypedResults.Ok(service.GetOrder(id)));
        orders.MapPost("/{id:guid}/cancel", CancelOrder);

        return app;
    }

    static async Task<Created<Order>> PlaceOrder(PlaceOrderRequest body, OrdersService service, CancellationToken ct)
    {
        // DTO → doména. Service nezná PlaceOrderRequest, HTTP vrstva nezná rezervace.
        var items = body.Items.Select(i => new OrderItem(i.Sku, i.Qty)).ToList();
        var order = await service.PlaceOrderAsync(items, ct);
        return TypedResults.Created($"/orders/{order.Id}", order);
    }

    static async Task<Ok<Order>> CancelOrder(Guid id, OrdersService service, CancellationToken ct) =>
        TypedResults.Ok(await service.CancelOrderAsync(id, ct));
}

/// <summary>
/// Jedno místo, kde se doménové chyby mapují na HTTP (≈ Nest exception filter, FastAPI
/// exception_handler). Jen DomainException: bug má zůstat 500, ne 4xx s hezkou hláškou.
/// </summary>
sealed class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException domain)
        {
            return false; // nech to dalšímu handleru / výchozím 500 ProblemDetails
        }

        http.Response.StatusCode = domain switch
        {
            OrderNotFoundException => StatusCodes.Status404NotFound,
            OutOfStockException => StatusCodes.Status409Conflict,
            InvalidOrderException or UnknownSkuException => StatusCodes.Status422UnprocessableEntity,
            _ => StatusCodes.Status400BadRequest,
        };
        await http.Response.WriteAsJsonAsync(new { error = new { code = domain.Code, message = domain.Message } }, ct);
        return true;
    }
}
