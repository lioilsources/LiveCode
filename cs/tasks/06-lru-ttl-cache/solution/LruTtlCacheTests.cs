using System.Diagnostics;
using Microsoft.Extensions.Time.Testing;

public class LruTtlCacheTests
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);
    static readonly TimeSpan Ttl = TimeSpan.FromSeconds(10);

    static (LruTtlCache<string, int> Cache, FakeTimeProvider Time) Make(int capacity = 2)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        return (new LruTtlCache<string, int>(capacity, Ttl, time), time);
    }

    static int? Get(LruTtlCache<string, int> cache, string key) => cache.TryGet(key, out var v) ? v : null;

    // --- LRU ------------------------------------------------------------------------

    [Fact]
    public void SetAndTryGet_Basics()
    {
        var (cache, _) = Make();

        cache.Set("a", 1);

        Assert.Equal(1, Get(cache, "a"));
        Assert.Null(Get(cache, "missing"));
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public void EvictsTheLeastRecentlySet_WhenFull()
    {
        var (cache, _) = Make();

        cache.Set("a", 1);
        cache.Set("b", 2);
        cache.Set("c", 3);

        Assert.False(cache.ContainsKey("a"));
        Assert.Equal(2, Get(cache, "b"));
        Assert.Equal(3, Get(cache, "c"));
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void TryGet_RefreshesRecency()
    {
        var (cache, _) = Make();
        cache.Set("a", 1);
        cache.Set("b", 2);

        Get(cache, "a"); // a je teď nejčerstvější
        cache.Set("c", 3);

        Assert.True(cache.ContainsKey("a"));
        Assert.False(cache.ContainsKey("b"));
    }

    [Fact]
    public void OverwritingAKey_RefreshesRecency_AndDoesNotGrow()
    {
        var (cache, _) = Make();
        cache.Set("a", 1);
        cache.Set("b", 2);

        cache.Set("a", 10); // přepis = použití
        cache.Set("c", 3);

        Assert.Equal(10, Get(cache, "a"));
        Assert.False(cache.ContainsKey("b"));
        Assert.Equal(2, cache.Count);
    }

    [Fact]
    public void ContainsKey_DoesNotRefreshRecency()
    {
        var (cache, _) = Make();
        cache.Set("a", 1);
        cache.Set("b", 2);

        Assert.True(cache.ContainsKey("a"));
        cache.Set("c", 3);

        Assert.False(cache.ContainsKey("a"));
        Assert.True(cache.ContainsKey("b"));
    }

    [Fact]
    public void DefaultValues_AreRealValues()
    {
        var (cache, _) = Make();
        var refs = new LruTtlCache<string, string?>(2, Ttl);

        cache.Set("zero", 0);
        refs.Set("null", null);

        // TryGet odliší „uložená nula/null" od „není tam". Vracet default(TValue) jako miss by neodlišilo.
        Assert.True(cache.TryGet("zero", out var zero));
        Assert.Equal(0, zero);
        Assert.True(refs.TryGet("null", out var nothing));
        Assert.Null(nothing);
    }

    [Fact]
    public void Remove_ReportsWhetherTheKeyWasThere()
    {
        var (cache, _) = Make();
        cache.Set("a", 1);

        Assert.True(cache.Remove("a"));
        Assert.False(cache.Remove("a"));
        Assert.False(cache.ContainsKey("a"));
        Assert.Equal(0, cache.Count);
    }

    [Fact]
    public void RemovedKey_FreesItsSlot()
    {
        var (cache, _) = Make();
        cache.Set("a", 1);
        cache.Set("b", 2);

        cache.Remove("a");
        cache.Set("c", 3);

        Assert.True(cache.ContainsKey("b")); // místo uvolnilo Remove, b nemusí pryč
        Assert.True(cache.ContainsKey("c"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CapacityBelowOne_Throws(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new LruTtlCache<string, int>(capacity, Ttl));
    }

    [Fact]
    public void DefaultClock_WorksWithoutInjection()
    {
        var cache = new LruTtlCache<string, int>(2, TimeSpan.FromMinutes(1));

        cache.Set("a", 1);

        Assert.True(cache.TryGet("a", out var v));
        Assert.Equal(1, v);
    }

    [Fact]
    public async Task SetAndTryGet_AreO1_NotAScan()
    {
        // 150k zápisů a 150k čtení nad kapacitou 50k. O(1) operace: desítky ms.
        // Scan seznamu (List.Remove, LinkedList.Remove(value), Min přes časy) při každém
        // zápisu nebo čtení: miliardy kroků.
        const int capacity = 50_000;
        var cache = new LruTtlCache<int, int>(capacity, TimeSpan.FromHours(1));

        var work = Task.Run(() =>
        {
            for (var i = 0; i < 150_000; i++)
            {
                cache.Set(i, i);
                cache.TryGet(i - capacity / 2, out _);
            }
        });

        try
        {
            await work.WaitAsync(Guard);
        }
        catch (TimeoutException)
        {
            Assert.Fail("Set/TryGet nejsou O(1): eviction nebo touch prochází celou kolekci");
        }

        Assert.True(cache.ContainsKey(149_999));
        Assert.False(cache.ContainsKey(0));
    }

    [Fact]
    public async Task IsSafeToUseFromManyThreads()
    {
        var cache = new LruTtlCache<int, int>(100, TimeSpan.FromHours(1));

        // Dictionary bez zámku se při souběžném zápisu umí rozbít (výjimka nebo nekonečná smyčka).
        var work = Task.Run(() => Parallel.For(0, 20_000, new ParallelOptions { MaxDegreeOfParallelism = 8 }, i =>
        {
            cache.Set(i % 500, i);
            cache.TryGet((i * 7) % 500, out _);
            if (i % 50 == 0)
            {
                cache.Remove(i % 500);
            }
        }));

        await work.WaitAsync(Guard);

        Assert.InRange(cache.Count, 1, 100);
    }

    // --- TTL ------------------------------------------------------------------------

    [Fact]
    public void Entry_ExpiresAfterTtl()
    {
        var (cache, time) = Make();
        cache.Set("a", 1);

        time.Advance(Ttl - TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, Get(cache, "a"));

        time.Advance(TimeSpan.FromMilliseconds(1)); // přesně uložení + TTL → už neplatí
        Assert.Null(Get(cache, "a"));
    }

    [Fact]
    public void ExpiredEntry_IsGoneForContainsKeyCountAndRemove()
    {
        var (cache, time) = Make();
        cache.Set("a", 1);
        time.Advance(TimeSpan.FromSeconds(5));
        cache.Set("b", 2);

        time.Advance(TimeSpan.FromSeconds(6)); // a expirovalo, b ještě ne

        Assert.False(cache.ContainsKey("a"));
        Assert.Equal(1, cache.Count);
        Assert.False(cache.Remove("a"));
        Assert.True(cache.ContainsKey("b"));
    }

    [Fact]
    public void TryGet_DoesNotExtendTtl_ButSetDoes()
    {
        var (cache, time) = Make();
        cache.Set("read", 1);
        cache.Set("written", 2);

        time.Advance(TimeSpan.FromSeconds(8));
        Get(cache, "read"); // čtení TTL neprodlužuje
        cache.Set("written", 3); // zápis ano: TTL znovu od teď

        time.Advance(TimeSpan.FromSeconds(8)); // 16 s od prvního zápisu, 8 s od druhého

        Assert.Null(Get(cache, "read"));
        Assert.Equal(3, Get(cache, "written"));
    }

    // --- GetOrLoadAsync (singleflight) -------------------------------------------------------

    [Fact]
    public async Task LoadsOnMiss_AndServesHitFromCache()
    {
        var (cache, _) = Make();
        var calls = 0;
        Task<int> Loader()
        {
            Interlocked.Increment(ref calls);
            return Task.FromResult(42);
        }

        Assert.Equal(42, await cache.GetOrLoadAsync("a", Loader));
        Assert.Equal(42, await cache.GetOrLoadAsync("a", Loader));

        Assert.Equal(1, calls);
        Assert.Equal(42, Get(cache, "a")); // načtená hodnota je normálně v cache
    }

    [Fact]
    public async Task LoadedDefaultValue_IsAHit()
    {
        var (cache, _) = Make();
        var calls = 0;

        await cache.GetOrLoadAsync("zero", () => Task.FromResult(calls++ * 0));
        await cache.GetOrLoadAsync("zero", () => Task.FromResult(calls++ * 0));

        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task ValueStoredBySet_IsAHit()
    {
        var (cache, _) = Make();
        cache.Set("a", 7);

        var value = await cache.GetOrLoadAsync("a", () => throw new InvalidOperationException("loader se nemá volat"));

        Assert.Equal(7, value);
    }

    [Fact]
    public async Task ConcurrentMissesForOneKey_ShareOneLoad()
    {
        var (cache, _) = Make();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        Task<int> Loader()
        {
            Interlocked.Increment(ref calls);
            return gate.Task;
        }

        var waiters = Enumerable.Range(0, 10).Select(_ => Task.Run(() => cache.GetOrLoadAsync("a", Loader))).ToArray();
        await Task.Delay(30); // ať se všichni stihnou zeptat, dokud první loader běží
        gate.SetResult(5);

        var results = await Task.WhenAll(waiters).WaitAsync(Guard);

        Assert.All(results, r => Assert.Equal(5, r));
        Assert.Equal(1, calls); // cache stampede: bez singleflightu by loader běžel 10×
    }

    [Fact]
    public async Task DifferentKeys_LoadIndependently()
    {
        var (cache, _) = Make();
        var slow = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

        var a = cache.GetOrLoadAsync("a", () => slow.Task);
        var b = await cache.GetOrLoadAsync("b", () => Task.FromResult(2)).WaitAsync(Guard); // nečeká na a

        Assert.Equal(2, b);
        Assert.False(a.IsCompleted);
        slow.SetResult(1);
        Assert.Equal(1, await a.WaitAsync(Guard));
    }

    [Fact]
    public async Task FailedLoad_ReachesEveryWaiter_AndIsNotCached()
    {
        var (cache, _) = Make();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var boom = new InvalidOperationException("db down");

        var first = cache.GetOrLoadAsync("a", () => gate.Task);
        var second = cache.GetOrLoadAsync("a", () => Task.FromResult(-1)); // sdílí běžící load
        gate.SetException(boom);

        Assert.Same(boom, await Assert.ThrowsAsync<InvalidOperationException>(() => first.WaitAsync(Guard)));
        Assert.Same(boom, await Assert.ThrowsAsync<InvalidOperationException>(() => second.WaitAsync(Guard)));

        // Chyba se necachuje: další volání spustí loader znovu.
        Assert.Equal(3, await cache.GetOrLoadAsync("a", () => Task.FromResult(3)).WaitAsync(Guard));
    }

    [Fact]
    public async Task ReloadsAfterTtlExpiry()
    {
        var (cache, time) = Make();
        var calls = 0;
        Task<int> Loader() => Task.FromResult(Interlocked.Increment(ref calls));

        Assert.Equal(1, await cache.GetOrLoadAsync("a", Loader));
        time.Advance(Ttl);

        Assert.Equal(2, await cache.GetOrLoadAsync("a", Loader));
    }

    [Fact]
    public async Task LoadedValue_RespectsCapacity()
    {
        var (cache, _) = Make(capacity: 1);
        cache.Set("a", 1);

        await cache.GetOrLoadAsync("b", () => Task.FromResult(2));

        Assert.False(cache.ContainsKey("a"));
        Assert.Equal(1, cache.Count);
    }

    [Fact]
    public async Task Loader_RunsOutsideTheLock()
    {
        // Loader visí; mezitím musí jít cache normálně používat z jiného vlákna.
        var (cache, _) = Make();
        var gate = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var loading = cache.GetOrLoadAsync("slow", () => gate.Task);

        var sw = Stopwatch.StartNew();
        await Task.Run(() => cache.Set("other", 1)).WaitAsync(Guard);

        Assert.True(sw.Elapsed < Guard);
        Assert.Equal(1, Get(cache, "other"));
        gate.SetResult(9);
        Assert.Equal(9, await loading.WaitAsync(Guard));
    }
}
