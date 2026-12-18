// Task 05 — aplikace. Připravené, neměň.

using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;

public static class App
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<PaymentDeclinedHandler>();
        builder.Services.AddSingleton<IdempotencyStore>();
        builder.Services.AddSingleton<IPaymentGateway, AlwaysApprovingGateway>();

        // Až PO výchozích registracích: poslední registrace vyhrává, test tak přebije bránu.
        configure?.Invoke(builder);

        var app = builder.Build();
        app.UseExceptionHandler(); // PaymentDeclinedException → 402, cokoli jiného → 500 ProblemDetails
        app.UseStatusCodePages();

        // Validace těla (AddValidation) běží PŘED tímhle filtrem: nevalidní tělo klíč nespálí.
        app.MapPost("/payments", CreatePayment).AddEndpointFilter<IdempotencyFilter>();

        return app;
    }

    static async Task<Created<Payment>> CreatePayment(PaymentRequest body, IPaymentGateway gateway, CancellationToken ct)
    {
        // ct = HttpContext.RequestAborted: klient spadne → brána dostane zrušení.
        var payment = await gateway.ChargeAsync(body, ct);
        return TypedResults.Created($"/payments/{payment.Id}", payment);
    }
}

/// <summary>PaymentDeclinedException → 402 ProblemDetails. Ostatní výjimky nechá defaultu (500).</summary>
sealed class PaymentDeclinedHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not PaymentDeclinedException declined)
        {
            return false;
        }

        http.Response.StatusCode = StatusCodes.Status402PaymentRequired;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = { Status = StatusCodes.Status402PaymentRequired, Title = "Payment declined", Detail = declined.Message },
        });
    }
}
