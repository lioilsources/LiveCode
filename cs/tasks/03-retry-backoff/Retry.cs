// Task 03 — retry s exponential backoff, full jitter a zrušením. Zadání: README.md.

/// <summary>Nastavení retry. Připravené, neměň.</summary>
public sealed record RetryOptions
{
    /// <summary>Počet opakování PO prvním pokusu → nejvýš Retries + 1 volání fn.</summary>
    public required int Retries { get; init; }

    public required TimeSpan BaseDelay { get; init; }

    public required TimeSpan MaxDelay { get; init; }

    /// <summary>Opakovat po téhle chybě (výjimka, číslo pokusu od 1)? Default: jen přechodné chyby.</summary>
    public Func<Exception, int, bool> ShouldRetry { get; init; } = (e, _) => Retry.IsTransient(e);

    /// <summary>Hodiny pro čekání mezi pokusy. Test podstrčí vlastní, aby nečekal.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Náhoda v intervalu [0, 1).</summary>
    public Func<double> Random { get; init; } = System.Random.Shared.NextDouble;
}

public static class Retry
{
    /// <summary>Full jitter: random() * min(maxDelay, baseDelay * 2^n). n = 0 pro první čekání.</summary>
    public static TimeSpan BackoffDelay(int n, TimeSpan baseDelay, TimeSpan maxDelay, Func<double> random)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>Přechodná chyba = má smysl to zkusit znovu. Pravidla v README.</summary>
    public static bool IsTransient(Exception e)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>Volá fn(attempt, ct) (attempt od 1), dokud neuspěje; nejvýš Retries + 1 pokusů.</summary>
    public static Task<T> ExecuteAsync<T>(
        Func<int, CancellationToken, Task<T>> fn,
        RetryOptions options,
        CancellationToken ct = default)
    {
        throw new NotImplementedException("TODO");
    }
}
