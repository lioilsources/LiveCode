// Task 05 — Idempotency-Key jako endpoint filtr. Zadání: README.md.

public sealed class IdempotencyFilter(IdempotencyStore store) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        _ = store; // jen ať kompilátor nehlásí CS9113 (nepoužitý parametr); smaž
        throw new NotImplementedException("TODO");
    }
}
