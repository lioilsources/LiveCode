using System.Collections.Concurrent;
using System.Diagnostics;

public class MapConcurrencyTests
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);

    /// <summary>Sleduje, kolik volání běží zároveň a jak které skončilo. Thread-safe.</summary>
    sealed class Tracker
    {
        int _active;
        int _maxActive;
        public ConcurrentQueue<int> Started { get; } = new();
        public ConcurrentQueue<int> Finished { get; } = new();
        public ConcurrentQueue<int> Cancelled { get; } = new();
        public int Active => Volatile.Read(ref _active);
        public int MaxActive => Volatile.Read(ref _maxActive);

        public async Task<T> Track<T>(int index, Func<Task<T>> body)
        {
            Started.Enqueue(index);
            var now = Interlocked.Increment(ref _active);
            int seen;
            while ((seen = Volatile.Read(ref _maxActive)) < now)
            {
                Interlocked.CompareExchange(ref _maxActive, now, seen);
            }

            try
            {
                var result = await body();
                Finished.Enqueue(index);
                return result;
            }
            catch (OperationCanceledException)
            {
                Cancelled.Enqueue(index);
                throw;
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }
    }

    static async Task WaitUntil(Func<bool> condition)
    {
        var sw = Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.Elapsed > Guard)
            {
                throw new TimeoutException("podmínka nenastala do 2 s");
            }

            await Task.Delay(1);
        }
    }

    // --- pořadí a limit ---------------------------------------------------------

    [Fact]
    public async Task ResultsFollowInputOrder_NotCompletionOrder()
    {
        var finished = new ConcurrentQueue<int>();
        int[] delaysMs = [60, 5, 30, 1, 10];

        var output = await Pool.MapWithConcurrency(delaysMs, 2, async (ms, ct) =>
        {
            await Task.Delay(ms, ct);
            finished.Enqueue(ms);
            return $"{ms} ms";
        }).WaitAsync(Guard);

        Assert.Equal(["60 ms", "5 ms", "30 ms", "1 ms", "10 ms"], output);
        Assert.NotEqual(60, finished.First()); // test sám: volání mají dobíhat v jiném pořadí, než přišla
    }

    [Fact]
    public async Task NeverExceedsTheLimit_ButActuallyUsesIt()
    {
        var t = new Tracker();
        var items = Enumerable.Range(0, 12).ToArray();

        var output = await Pool.MapWithConcurrency(items, 3, (i, ct) => t.Track(i, async () =>
        {
            await Task.Delay(5 + i % 3 * 5, ct); // různě dlouhé úlohy
            return i * 2;
        })).WaitAsync(Guard);

        Assert.Equal(items.Select(i => i * 2), output);
        Assert.Equal(3, t.MaxActive);
        Assert.Equal(items, t.Started.Order()); // každá položka právě jednou
    }

    [Fact]
    public async Task LimitAboveInputSize_RunsEverythingAtOnce()
    {
        var t = new Tracker();

        var output = await Pool.MapWithConcurrency([0, 1, 2], 10, (i, ct) => t.Track(i, async () =>
        {
            await Task.Delay(10, ct);
            return i;
        })).WaitAsync(Guard);

        Assert.Equal([0, 1, 2], output);
        Assert.Equal(3, t.MaxActive);
    }

    [Fact]
    public async Task LimitOne_IsStrictlySequential()
    {
        var t = new Tracker();

        await Pool.MapWithConcurrency([0, 1, 2, 3], 1, (i, ct) => t.Track(i, async () =>
        {
            await Task.Delay(2, ct);
            return i;
        })).WaitAsync(Guard);

        Assert.Equal(1, t.MaxActive);
        Assert.Equal([0, 1, 2, 3], t.Started);
    }

    [Fact]
    public async Task IsAPool_NotBatchesOfLimit()
    {
        // Položka 0 visí, dokud se nerozběhne POSLEDNÍ položka.
        // Pool: druhé místo mezitím odbaví 1..5, poslední uvolní nultou → hotovo.
        // Dávky po dvou (Chunk + WhenAll): dávka [0, 1] čeká na nultou, na poslední nikdy nedojde.
        const int last = 5;
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var run = Pool.MapWithConcurrency(Enumerable.Range(0, last + 1).ToArray(), 2, async (i, ct) =>
        {
            if (i == 0)
            {
                await release.Task.WaitAsync(ct);
            }
            else if (i == last)
            {
                release.TrySetResult();
            }
            else
            {
                await Task.Yield();
            }

            return i * 10;
        });

        int[] output;
        try
        {
            output = await run.WaitAsync(Guard);
        }
        catch (TimeoutException)
        {
            Assert.Fail("dávkování: po doběhnutí jednoho volání má hned startovat další, ne až celá dávka");
            return;
        }

        Assert.Equal([0, 10, 20, 30, 40, 50], output);
    }

    [Fact]
    public async Task Handles10kItems()
    {
        var items = Enumerable.Range(0, 10_000).ToArray();

        var output = await Pool.MapWithConcurrency(items, 16, (x, _) => Task.FromResult(x + 1)).WaitAsync(Guard);

        Assert.Equal(10_000, output.Length);
        Assert.Equal(1, output[0]);
        Assert.Equal(10_000, output[^1]);
    }

    // --- hraniční vstupy ---------------------------------------------------------

    [Fact]
    public async Task EmptyInput_ReturnsEmptyArray_AndNeverCallsFn()
    {
        var calls = 0;

        var output = await Pool.MapWithConcurrency(Array.Empty<int>(), 4, (x, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(x);
        });

        Assert.Empty(output);
        Assert.Equal(0, calls);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task LimitBelowOne_ThrowsArgumentOutOfRange_BeforeAnyCall(int limit)
    {
        var calls = 0;

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Pool.MapWithConcurrency([1, 2, 3], limit, (x, _) =>
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(x);
        }));

        Assert.Equal(0, calls); // limit se kontroluje dřív, než se cokoli spustí
    }

    // --- chyba -------------------------------------------------------------------

    /// <summary>Limit 2, osm položek: nultá visí (dokud ji někdo nezruší), první po Yield spadne.</summary>
    sealed class FailingRun
    {
        public Tracker Tracker { get; } = new();
        public InvalidOperationException Boom { get; } = new("boom at 1");
        public Exception? Raised { get; private set; }

        public async Task<FailingRun> Run()
        {
            try
            {
                // Řešení, které na visící nultou čeká bez zrušení, by se nevrátilo → TimeoutException.
                await Pool.MapWithConcurrency(Enumerable.Range(0, 8).ToArray(), 2, (i, ct) => Tracker.Track(i, async () =>
                {
                    if (i == 0)
                    {
                        await Task.Delay(Timeout.Infinite, ct);
                    }

                    await Task.Yield();
                    if (i == 1)
                    {
                        throw Boom;
                    }

                    return i;
                })).WaitAsync(Guard);
            }
            catch (Exception e)
            {
                Raised = e; // test chce vidět, CO přesně vyletělo
            }

            return this;
        }
    }

    [Fact]
    public async Task FirstError_ReachesTheCallerAsItself()
    {
        var run = await new FailingRun().Run();

        // Ne AggregateException, ne OperationCanceledException nulté položky, ne TimeoutException.
        Assert.Same(run.Boom, run.Raised);
    }

    [Fact]
    public async Task FirstError_CancelsCallsInFlight_AndWaitsForThem()
    {
        var run = await new FailingRun().Run();

        Assert.Same(run.Boom, run.Raised);
        // Nultá by sama nikdy nedoběhla. Kdo nezruší token, nechá ji viset (nebo se nevrátí).
        Assert.Equal(0, run.Tracker.Active); // po návratu nesmí běžet žádné fn
        Assert.Contains(0, run.Tracker.Cancelled); // rozběhnuté volání dostane OperationCanceledException
    }

    [Fact]
    public async Task AfterTheFirstError_NoOtherItemStarts()
    {
        var run = await new FailingRun().Run();
        Assert.Contains(1, run.Tracker.Started);

        await Task.Delay(30); // dej šanci tomu, co případně zůstalo běžet na pozadí

        Assert.Equal([0, 1], run.Tracker.Started.Order()); // položky z fronty se po chybě už nemají spustit
        Assert.Empty(run.Tracker.Finished);
        Assert.Equal(0, run.Tracker.Active);
    }

    [Fact]
    public async Task FnThatThrowsSynchronously_StillReachesTheCaller()
    {
        // Lambda bez async: výjimka vyletí přímo z volání fn(...), ne z vráceného Tasku.
        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            Pool.MapWithConcurrency<int, int>([1, 2], 2, (x, _) => throw new ArgumentException($"bad item {x}"))
                .WaitAsync(Guard));

        Assert.StartsWith("bad item", ex.Message);
    }

    [Fact]
    public async Task OperationCanceledFromFn_WithoutCallerCancellation_IsAnErrorToo()
    {
        // Např. timeout HttpClientu hází TaskCanceledException, i když volající nic nerušil.
        var timeout = new TaskCanceledException("HttpClient timeout");

        var raised = await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Pool.MapWithConcurrency<int, int>([1, 2, 3], 2, async (x, _) =>
            {
                await Task.Yield();
                if (x == 2)
                {
                    throw timeout;
                }

                return x;
            }).WaitAsync(Guard));

        Assert.Same(timeout, raised);
    }

    // --- zrušení zvenku --------------------------------------------------------------

    [Fact]
    public async Task CancellingTheCaller_CancelsCallsInFlight_AndThrows()
    {
        var t = new Tracker();
        using var cts = new CancellationTokenSource();

        var run = Pool.MapWithConcurrency(Enumerable.Range(0, 10).ToArray(), 3, (i, ct) => t.Track(i, async () =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return i;
        }), cts.Token);
        await WaitUntil(() => t.Active == 3 || run.IsCompleted);

        await cts.CancelAsync();

        // Polknuté zrušení (catch → return default) by vrátilo pole místo výjimky.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Guard));
        Assert.Equal(0, t.Active);
        Assert.Superset(new HashSet<int>([0, 1, 2]), t.Cancelled.ToHashSet());
        Assert.Empty(t.Finished);
        Assert.Equal(3, t.Started.Count); // ani po zrušení se nic dalšího nespustí
    }
}
