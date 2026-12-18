using System.Collections.Concurrent;

/// <summary>Počítá souběžně běžící volání fn — čas neměříme, počítáme.</summary>
sealed class Tracker
{
    private readonly Lock _gate = new();
    private int _inFlight;
    public int MaxInFlight { get; private set; }
    public ConcurrentQueue<int> Started { get; } = new();

    public async Task<int> Fn(int x, CancellationToken ct)
    {
        Started.Enqueue(x);
        lock (_gate) MaxInFlight = Math.Max(MaxInFlight, ++_inFlight);
        try
        {
            await Task.Delay(5 + x * 7 % 4 * 3, ct);   // různě dlouhé úlohy, 5–14 ms
            return x * 10;
        }
        finally
        {
            lock (_gate) _inFlight--;
        }
    }
}

public class DrillTests
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);   // špatné řešení se typicky zasekne; ať test spadne, ne visí

    [Fact]
    public async Task NeverExceedsLimit_AndReallyUsesIt()
    {
        var t = new Tracker();
        await Pool.MapWithConcurrency(Enumerable.Range(0, 20).ToList(), 3, t.Fn);
        Assert.True(t.MaxInFlight == 3,
            $"běželo {t.MaxInFlight} naráz: víc = chybí limit (nebo semafor až po zavolání fn — Task je hot); míň = sekvenčně");
    }

    [Fact]
    public async Task KeepsInputOrder()
    {
        var t = new Tracker();
        var items = Enumerable.Range(0, 12).ToList();
        Assert.Equal(items.Select(x => x * 10), await Pool.MapWithConcurrency(items, 4, t.Fn));
    }

    [Fact]
    public async Task ProcessesEveryItemExactlyOnce()
    {
        var t = new Tracker();
        await Pool.MapWithConcurrency([5, 6, 7, 8, 9], 2, t.Fn);
        Assert.Equal([5, 6, 7, 8, 9], t.Started.Order());
    }

    [Fact]
    public async Task LimitLargerThanNumberOfItems()
    {
        var t = new Tracker();
        var result = await Pool.MapWithConcurrency([1, 2], 10, t.Fn);
        Assert.Equal([10, 20], result);
        Assert.Equal(2, t.MaxInFlight);
    }

    [Fact]
    public async Task EmptyInput()
    {
        var t = new Tracker();
        Assert.Empty(await Pool.MapWithConcurrency(Array.Empty<int>(), 3, t.Fn));
    }

    [Fact]
    public async Task NotBatching_FreeSlotIsRefilledImmediately()
    {
        // Položka 0 drží jeden slot, dokud ji neuvolní POSLEDNÍ položka.
        //   pool:   ostatní protečou druhým slotem, poslední uvolní nultou → hotovo
        //   dávky:  [0, 1] musí doběhnout, než začne [2, 3] → nultou nikdo neuvolní
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<int> Fn(int x, CancellationToken ct)
        {
            if (x == 0) await release.Task;
            else if (x == 5) release.SetResult();
            else await Task.Delay(1, ct);
            return x;
        }

        try
        {
            var result = await Pool.MapWithConcurrency(Enumerable.Range(0, 6).ToList(), 2, Fn).WaitAsync(Guard);
            Assert.Equal([0, 1, 2, 3, 4, 5], result);
        }
        catch (TimeoutException)
        {
            Assert.Fail("zaseklo se to: zpracováváš po dávkách, ne poolem");
        }
    }

    [Fact]
    public async Task DoesNotMutateInput()
    {
        var t = new Tracker();
        int[] items = [3, 1, 2];
        var result = await Pool.MapWithConcurrency(items, 2, t.Fn);
        Assert.Equal([30, 10, 20], result);
        Assert.Equal([3, 1, 2], items);
    }

    [Fact]
    public async Task ErrorInFn_Propagates()
    {
        async Task<int> Fn(int x, CancellationToken ct)
        {
            await Task.Delay(1, ct);
            if (x == 3) throw new InvalidOperationException("bad 3");
            return x;
        }

        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => Pool.MapWithConcurrency([1, 2, 3, 4], 2, Fn));
        Assert.Equal("bad 3", e.Message);
    }

    [Fact]
    public async Task Cancellation_ReachesRunningFn_AndNothingStartsAfterwards()
    {
        using var cts = new CancellationTokenSource();
        var started = new ConcurrentQueue<int>();
        var cancelled = new ConcurrentQueue<int>();
        var bothStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<int> Fn(int x, CancellationToken ct)
        {
            started.Enqueue(x);
            if (started.Count == 2) bothStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, ct);   // skončí JEN zrušením tokenu
                return x;
            }
            catch (OperationCanceledException)
            {
                cancelled.Enqueue(x);
                throw;
            }
        }

        var task = Pool.MapWithConcurrency(Enumerable.Range(0, 10).ToList(), 2, Fn, cts.Token);
        await bothStarted.Task.WaitAsync(Guard);
        await cts.CancelAsync();

        // fn(item, CancellationToken.None) → fn nikdy nezjistí, že má skončit, a tohle visí
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task.WaitAsync(Guard));
        Assert.Equal([0, 1], cancelled.Order());
        // uvolněné sloty pustí další položky i po zrušení, pokud po WaitAsync chybí
        // ct.ThrowIfCancellationRequested() (WaitAsync(ct) prohraje závod s Release)
        await Task.Delay(30);
        Assert.Equal([0, 1], started.Order());
    }
}
