// Task 04 — endpoint filtr: klíč klienta, 401, 429 + Retry-After. Zadání: README.md.

public sealed class RateLimitFilter(FixedWindowLimiter limiter) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        _ = limiter; // jen ať kompilátor nehlásí CS9113 (nepoužitý parametr); smaž
        throw new NotImplementedException("TODO");
    }
}
