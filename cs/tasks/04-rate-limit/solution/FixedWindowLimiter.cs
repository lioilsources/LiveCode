// Task 04 — fixed window limiter per klient. Vzorové řešení.

using Microsoft.Extensions.Options;

/// <summary>Stav všech oken. Singleton v DI; hodiny a nastavení přijdou konstruktorem.</summary>
public sealed class FixedWindowLimiter(IOptions<RateLimitOptions> options, TimeProvider time)
{
    sealed class Window(DateTimeOffset start)
    {
        public DateTimeOffset Start { get; } = start;
        public int Count { get; set; }
    }

    readonly Dictionary<string, Window> _windows = [];

    // Requesty běží souběžně na thread poolu: „přečti počet → zvyš" musí být atomické.
    // ConcurrentDictionary samo nestačí — chrání slovník, ne čtení a zápis Count.
    readonly Lock _lock = new();

    /// <summary>
    /// true = request smí dál (a spotřeboval místo v okně). false = limit vyčerpán,
    /// retryAfter = za jak dlouho začne nové okno.
    /// </summary>
    public bool TryAcquire(string clientKey, out TimeSpan retryAfter)
    {
        var limit = options.Value; // IOptions<T>.Value: jednou spočítané, pak cache
        var now = time.GetUtcNow();

        lock (_lock)
        {
            // Líně: žádný timer na reset, nové okno založí první request po konci starého.
            if (!_windows.TryGetValue(clientKey, out var window) || now >= window.Start + limit.Window)
            {
                window = new Window(now);
                _windows[clientKey] = window;
            }

            if (window.Count < limit.PermitLimit)
            {
                window.Count++;
                retryAfter = TimeSpan.Zero;
                return true;
            }

            // Odmítnutý request se nepočítá a okno neposouvá.
            retryAfter = window.Start + limit.Window - now;
            return false;
        }
    }
}
