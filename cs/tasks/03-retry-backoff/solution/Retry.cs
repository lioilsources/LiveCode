// Task 03 — retry s exponential backoff, full jitter a zrušením. Vzorové řešení.

using System.Net;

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
        ArgumentOutOfRangeException.ThrowIfNegative(n);

        // 🧨 `1 << n` v C# maskuje posun na 5 bitů: 1 << 32 == 1, delay spadne zpátky na base.
        // 🧨 `baseDelay * Math.Pow(2, 5000)` = TimeSpan * ∞ → OverflowException.
        // Exponent proto omez předem; 2^62 krát cokoli rozumného už je nad stropem.
        var exponential = baseDelay.Ticks * Math.Pow(2, Math.Min(n, 62));
        var ceiling = Math.Min(maxDelay.Ticks, exponential);
        return TimeSpan.FromTicks((long)(random() * ceiling));
    }

    /// <summary>Přechodná chyba = má smysl to zkusit znovu. Pravidla v README.</summary>
    public static bool IsTransient(Exception e) => e switch
    {
        // StatusCode null = odpověď vůbec nepřišla (DNS, spojení odmítnuto, reset).
        HttpRequestException { StatusCode: null } => true,
        HttpRequestException { StatusCode: HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests } => true,
        HttpRequestException { StatusCode: >= HttpStatusCode.InternalServerError } => true,
        TimeoutException => true,
        // Timeout HttpClientu hází TaskCanceledException, ne TimeoutException.
        TaskCanceledException => true,
        _ => false,
    };

    /// <summary>Volá fn(attempt, ct) (attempt od 1), dokud neuspěje; nejvýš Retries + 1 pokusů.</summary>
    public static async Task<T> ExecuteAsync<T>(
        Func<int, CancellationToken, Task<T>> fn,
        RetryOptions options,
        CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await fn(attempt, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // Zrušil to volající → žádný další pokus, ShouldRetry se neptáme.
                throw;
            }
            catch (Exception e) when (attempt <= options.Retries && options.ShouldRetry(e, attempt))
            {
                // Opakujeme. Filtr `when` se vyhodnotí PŘED odvinutím zásobníku;
                // výjimky, pro které je false, letí ven beze změny i se stack trace.
            }

            var delay = BackoffDelay(attempt - 1, options.BaseDelay, options.MaxDelay, options.Random);
            // Čekání s tokenem ≈ select { case <-time.After(d): case <-ctx.Done(): }.
            // Zrušení během něj vyhodí TaskCanceledException rovnou ven.
            await Task.Delay(delay, options.Time, ct);
        }
    }
}
