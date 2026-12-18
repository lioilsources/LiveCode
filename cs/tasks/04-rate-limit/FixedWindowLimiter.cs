// Task 04 — fixed window limiter per klient. Zadání: README.md.

using Microsoft.Extensions.Options;

/// <summary>Stav všech oken. Singleton v DI; hodiny a nastavení přijdou konstruktorem.</summary>
public sealed class FixedWindowLimiter(IOptions<RateLimitOptions> options, TimeProvider time)
{
    /// <summary>
    /// true = request smí dál (a spotřeboval místo v okně). false = limit vyčerpán,
    /// retryAfter = za jak dlouho začne nové okno.
    /// </summary>
    public bool TryAcquire(string clientKey, out TimeSpan retryAfter)
    {
        _ = (options, time); // jen ať kompilátor nehlásí CS9113 (nepoužitý parametr); smaž
        throw new NotImplementedException("TODO");
    }
}
