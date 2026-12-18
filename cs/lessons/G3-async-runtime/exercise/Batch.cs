// Exercise G3 — viz README.md v tomto adresáři.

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
    public static Task<T> RunAsync<T>(
        Func<int, CancellationToken, Task<T>> fn,   // dostane číslo pokusu: 0, 1, 2, …
        RetryOptions? options = null,
        CancellationToken ct = default) =>
        throw new NotImplementedException("TODO");
}

/// <summary>Ok = (item, value), Failed = (item, error); obojí v pořadí vstupu.</summary>
public sealed record BatchResult<TIn, TOut>(
    IReadOnlyList<(TIn Item, TOut Value)> Ok,
    IReadOnlyList<(TIn Item, Exception Error)> Failed);

public static class Batch
{
    public static Task<BatchResult<TIn, TOut>> ProcessAsync<TIn, TOut>(
        IReadOnlyList<TIn> items,
        Func<TIn, CancellationToken, Task<TOut>> worker,
        int concurrency,
        RetryOptions? retry = null,                 // null = bez opakování
        CancellationToken ct = default) =>
        throw new NotImplementedException("TODO");
}
