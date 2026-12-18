// Task 04 — endpoint filtr: klíč klienta, 401, 429 + Retry-After. Vzorové řešení.

using System.Globalization;

// IEndpointFilter ≈ Nest guard / FastAPI dependency: běží po routingu a bindingu,
// těsně před handlerem, a může ho přeskočit vlastním výsledkem.
public sealed class RateLimitFilter(FixedWindowLimiter limiter) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;

        // Klíč z hlavičky, ne z IP: za proxy/NATem má půlka světa stejnou adresu.
        var key = http.Request.Headers["X-Api-Key"].ToString();
        if (string.IsNullOrWhiteSpace(key))
        {
            return TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Missing X-Api-Key header");
        }

        if (!limiter.TryAcquire(key, out var retryAfter))
        {
            // Retry-After v celých sekundách, zaokrouhleno nahoru (0,2 s → 1, ne 0).
            var seconds = (int)Math.Ceiling(retryAfter.TotalSeconds);
            http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
            return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests, title: "Too Many Requests");
        }

        return await next(context); // handler
    }
}
