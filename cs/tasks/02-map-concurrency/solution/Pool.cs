// Task 02 — MapWithConcurrency. Vzorové řešení.

using System.Runtime.ExceptionServices;

public static class Pool
{
    /// <summary>
    /// Zavolá <paramref name="fn"/> pro každou položku, nejvýš <paramref name="limit"/> volání
    /// běží souběžně. Výsledky ve stejném pořadí jako <paramref name="items"/>. První chyba
    /// letí volajícímu tak, jak je, rozběhnutá volání se zruší a nic dalšího už nezačne.
    /// </summary>
    public static async Task<TOut[]> MapWithConcurrency<TIn, TOut>(
        IReadOnlyList<TIn> items,
        int limit,
        Func<TIn, CancellationToken, Task<TOut>> fn,
        CancellationToken ct = default)
    {
        // V async metodě skončí i tahle výjimka v Tasku — volající ji dostane při await.
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        var results = new TOut[items.Count];
        if (items.Count == 0)
        {
            return results;
        }

        // Linked token ≈ errgroup.WithContext: zruší ho volající (ct) i první chyba.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        using var sem = new SemaphoreSlim(limit); // ≈ errgroup.SetLimit(limit)
        Exception? first = null;

        async Task RunOne(int index)
        {
            // Tasky vzniknou všechny hned, ale ČEKAJÍ tady. Limit řídí, kdy se zavolá fn.
            await sem.WaitAsync(cts.Token);
            try
            {
                // Místo mohlo přijít těsně po chybě (Release předběhl zrušení čekatele).
                cts.Token.ThrowIfCancellationRequested();
                results[index] = await fn(items[index], cts.Token);
            }
            catch (Exception e) when (e is not OperationCanceledException || !cts.IsCancellationRequested)
            {
                // Skutečná chyba z fn (i OperationCanceledException, kterou jsme nezpůsobili my,
                // třeba timeout HttpClientu). Zapamatuj první a zruš sourozence.
                Interlocked.CompareExchange(ref first, e, null);
                cts.Cancel(); // dřív než Release ve finally → čekající už fn nezavolá
                throw;
            }
            finally
            {
                sem.Release();
            }
        }

        var tasks = new Task[items.Count];
        for (var i = 0; i < items.Count; i++)
        {
            tasks[i] = RunOne(i);
        }

        try
        {
            // WhenAll čeká na VŠECHNY tasky — po návratu na pozadí nic neběží.
            await Task.WhenAll(tasks);
        }
        catch when (first is not null)
        {
            // Volající chce původní chybu, ne OperationCanceledException sourozence.
            // Throw zachová původní stack trace (jako `throw;`).
            ExceptionDispatchInfo.Throw(first);
        }

        // Pořadí drží pole indexované vstupem, ne pořadí dokončení.
        return results;
    }
}
