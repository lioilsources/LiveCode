// Exercise G3 — vzorové řešení. Zadání je v ../README.md.

/// <summary>Nastavení retry. Čas a náhoda jsou injektované: v testech se nečeká a jitter je deterministický.</summary>
public sealed record RetryOptions
{
    public int Retries { get; init; } = 3;                                   // opakování NAVÍC k prvnímu pokusu
    public TimeSpan BaseDelay { get; init; } = TimeSpan.FromMilliseconds(100);
    public TimeSpan MaxDelay { get; init; } = TimeSpan.FromSeconds(5);
    public Func<Exception, bool> ShouldRetry { get; init; } = static _ => true;
    public TimeProvider Time { get; init; } = TimeProvider.System;            // čekej přes Task.Delay(delay, Time, ct)
    public Func<double> Rand { get; init; } = Random.Shared.NextDouble;       // číslo z [0, 1)
}

public static class Retry
{
    public static async Task<T> RunAsync<T>(
        Func<int, CancellationToken, Task<T>> fn,   // dostane číslo pokusu: 0, 1, 2, …
        RetryOptions? options = null,
        CancellationToken ct = default)
    {
        var o = options ?? new RetryOptions();
        for (var attempt = 0; ; attempt++)
        {
            ct.ThrowIfCancellationRequested();      // po zrušení už žádný další pokus
            try
            {
                return await fn(attempt, ct);
            }
            // Filtr rozhodne, jestli výjimku chytit. Když ne, letí ven beze změny (i se stackem):
            // zrušení volajícím, poslední pokus, neretryovatelná chyba.
            catch (Exception e) when (!ct.IsCancellationRequested && attempt < o.Retries && o.ShouldRetry(e))
            {
            }

            var capMs = Math.Min(o.MaxDelay.TotalMilliseconds, o.BaseDelay.TotalMilliseconds * Math.Pow(2, attempt));
            var delay = TimeSpan.FromMilliseconds(o.Rand() * capMs);              // full jitter
            await Task.Delay(delay, o.Time, ct);    // token i sem: zrušení přeruší i čekání
        }
    }
}

/// <summary>Ok = (item, value), Failed = (item, error); obojí v pořadí vstupu.</summary>
public sealed record BatchResult<TIn, TOut>(
    IReadOnlyList<(TIn Item, TOut Value)> Ok,
    IReadOnlyList<(TIn Item, Exception Error)> Failed);

public static class Batch
{
    public static async Task<BatchResult<TIn, TOut>> ProcessAsync<TIn, TOut>(
        IReadOnlyList<TIn> items,
        Func<TIn, CancellationToken, Task<TOut>> worker,
        int concurrency,
        RetryOptions? retry = null,                 // null = bez opakování
        CancellationToken ct = default)
    {
        var options = retry ?? new RetryOptions { Retries = 0 };
        using var sem = new SemaphoreSlim(concurrency);
        // Zápis přes index: pořadí vstupu se zachová, ať položky doběhnou jakkoli.
        // Chybu značí errors[i], ne hodnota — null i 0 jsou platné výsledky workera.
        var values = new TOut[items.Count];
        var errors = new Exception?[items.Count];

        async Task One(int i)
        {
            await sem.WaitAsync(ct);                // nejvýš `concurrency` položek uvnitř
            try
            {
                values[i] = await Retry.RunAsync((_, token) => worker(items[i], token), options, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)   // položka selhala → sesbírat
            {
                errors[i] = e;                                       // zrušení celé dávky letí dál
            }
            finally
            {
                sem.Release();
            }
        }

        await Task.WhenAll(Enumerable.Range(0, items.Count).Select(One));

        var indices = Enumerable.Range(0, items.Count).ToList();
        return new BatchResult<TIn, TOut>(
            [.. indices.Where(i => errors[i] is null).Select(i => (items[i], values[i]))],
            [.. indices.Where(i => errors[i] is not null).Select(i => (items[i], errors[i]!))]);
    }
}
