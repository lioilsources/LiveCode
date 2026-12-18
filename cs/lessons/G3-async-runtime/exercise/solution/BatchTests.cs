using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

/// <summary>
/// TimeProvider, který si zapíše, na jak dlouho se mělo čekat, a timer spustí hned.
/// Task.Delay(delay, time, ct) volá time.CreateTimer(…, delay, …) — tady to zachytíme.
/// (Task.Delay s nulovým zpožděním timer nevytváří, takže nula se nezapíše.)
/// </summary>
sealed class InstantTime : TimeProvider
{
    private readonly Lock _gate = new();
    private readonly List<TimeSpan> _delays = [];

    public List<TimeSpan> Delays
    {
        get { lock (_gate) return [.. _delays]; }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        lock (_gate) _delays.Add(dueTime);
        return System.CreateTimer(callback, state, TimeSpan.Zero, period);
    }
}

public class RetryTests
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);   // špatné řešení se typicky zasekne; ať test spadne, ne visí

    static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

    static Task<string> AlwaysFails(int attempt, CancellationToken ct) =>
        Task.FromException<string>(new HttpRequestException($"fail {attempt}"));

    [Fact]
    public async Task ReturnsFirstSuccess_AndPassesAttemptNumber()
    {
        var attempts = new List<int>();
        Task<string> Fn(int attempt, CancellationToken ct)
        {
            attempts.Add(attempt);
            return attempt < 2 ? Task.FromException<string>(new HttpRequestException($"fail {attempt}")) : Task.FromResult("ok");
        }

        Assert.Equal("ok", await Retry.RunAsync(Fn, new RetryOptions { Retries = 3, Time = new InstantTime() }));
        Assert.Equal([0, 1, 2], attempts);
    }

    [Fact]
    public async Task ThrowsTheLastError_AfterOnePlusRetriesAttempts()
    {
        var attempts = new List<int>();
        Task<string> Fn(int attempt, CancellationToken ct)
        {
            attempts.Add(attempt);
            return AlwaysFails(attempt, ct);
        }

        var e = await Assert.ThrowsAsync<HttpRequestException>(
            () => Retry.RunAsync(Fn, new RetryOptions { Retries = 2, Time = new InstantTime() }));
        Assert.Equal("fail 2", e.Message);
        Assert.Equal([0, 1, 2], attempts);
    }

    [Fact]
    public async Task DefaultIsThreeRetries_AndNoWaitAfterTheLastAttempt()
    {
        var time = new InstantTime();
        var e = await Assert.ThrowsAsync<HttpRequestException>(
            () => Retry.RunAsync(AlwaysFails, new RetryOptions { Time = time, Rand = () => 1.0 }));
        Assert.Equal("fail 3", e.Message);
        Assert.True(time.Delays.Count == 3, $"4 pokusy = 3 čekání (zapsáno {time.Delays.Count}); čekáš přes options.Time?");
    }

    [Fact]
    public async Task ShouldRetryFalse_ThrowsImmediately_WithoutWaiting()
    {
        var calls = 0;
        Task<string> Fn(int attempt, CancellationToken ct)
        {
            calls++;
            return Task.FromException<string>(new ArgumentException("400 bad request"));
        }

        var time = new InstantTime();
        await Assert.ThrowsAsync<ArgumentException>(
            () => Retry.RunAsync(Fn, new RetryOptions { Retries = 5, ShouldRetry = _ => false, Time = time }));
        Assert.Equal(1, calls);
        Assert.Empty(time.Delays);
    }

    [Fact]
    public async Task ShouldRetry_DecidesPerError()
    {
        var attempts = new List<int>();
        Task<string> Fn(int attempt, CancellationToken ct)
        {
            attempts.Add(attempt);
            return attempt == 0
                ? Task.FromException<string>(new HttpRequestException("connection reset"))   // retryable
                : Task.FromException<string>(new KeyNotFoundException("404 not found"));     // opakovat nemá smysl
        }

        await Assert.ThrowsAsync<KeyNotFoundException>(() => Retry.RunAsync(Fn, new RetryOptions
        {
            Retries = 5,
            ShouldRetry = e => e is HttpRequestException,
            Time = new InstantTime(),
        }));
        Assert.Equal([0, 1], attempts);
    }

    [Fact]
    public async Task ExponentialBackoff_WithFullJitter_CappedByMaxDelay()
    {
        var time = new InstantTime();
        await Assert.ThrowsAsync<HttpRequestException>(() => Retry.RunAsync(AlwaysFails, new RetryOptions
        {
            Retries = 4, BaseDelay = Ms(100), MaxDelay = Ms(300), Time = time, Rand = () => 1.0,
        }));
        // jitter na maximu → 100, 200, pak dvakrát strop 300
        Assert.Equal([Ms(100), Ms(200), Ms(300), Ms(300)], time.Delays);
    }

    [Fact]
    public async Task Jitter_ScalesTheDelay()
    {
        var time = new InstantTime();
        await Assert.ThrowsAsync<HttpRequestException>(() => Retry.RunAsync(AlwaysFails, new RetryOptions
        {
            Retries = 3, BaseDelay = Ms(100), Time = time, Rand = () => 0.5,
        }));
        Assert.Equal([Ms(50), Ms(100), Ms(200)], time.Delays);
    }

    [Fact]
    public async Task WaitsOnTheInjectedTimeProvider()
    {
        // 10 s backoffu na FakeTimeProvideru: posouváme falešný čas, skutečně nečekáme.
        // Task.Delay(delay, ct) bez TimeProvideru by opravdu čekal 10 s a test by spadl.
        var fake = new FakeTimeProvider();
        var start = fake.GetUtcNow();
        DateTimeOffset? secondAttemptAt = null;

        Task<string> Fn(int attempt, CancellationToken ct)
        {
            if (attempt == 0) return Task.FromException<string>(new HttpRequestException("flaky"));
            secondAttemptAt = fake.GetUtcNow();
            return Task.FromResult("ok");
        }

        var task = Retry.RunAsync(Fn, new RetryOptions
        {
            Retries = 1, BaseDelay = TimeSpan.FromSeconds(10), MaxDelay = TimeSpan.FromMinutes(1), Time = fake, Rand = () => 1.0,
        });
        for (var i = 0; i < 60 && !task.IsCompleted; i++)
        {
            fake.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(1);                   // ať se continuation stihne rozběhnout
        }

        Assert.True(task.IsCompleted, "retry pořád čeká: čekej přes Task.Delay(delay, options.Time, ct)");
        Assert.Equal("ok", await task);
        Assert.Equal(TimeSpan.FromSeconds(10), secondAttemptAt - start);
    }

    [Fact]
    public async Task DoesNotRetryCancellation()
    {
        using var cts = new CancellationTokenSource();
        var calls = 0;
        Task<string> Fn(int attempt, CancellationToken ct)
        {
            calls++;
            cts.Cancel();                          // volající to zrušil uprostřed pokusu
            return Task.FromCanceled<string>(ct);
        }

        var time = new InstantTime();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Retry.RunAsync(Fn, new RetryOptions { Retries = 3, Time = time }, cts.Token).WaitAsync(Guard));
        Assert.Equal(1, calls);
        Assert.Empty(time.Delays);
    }

    [Fact]
    public async Task CancelDuringBackoff_StopsImmediately()
    {
        var fake = new FakeTimeProvider();         // nikdy neposuneme: backoff „trvá věčně"
        using var cts = new CancellationTokenSource();
        var calls = 0;
        Task<string> Fn(int attempt, CancellationToken ct)
        {
            calls++;
            return Task.FromException<string>(new HttpRequestException("flaky"));
        }

        var task = Retry.RunAsync(Fn, new RetryOptions { Retries = 5, Time = fake, Rand = () => 1.0 }, cts.Token);
        Assert.False(task.IsCompleted);
        await cts.CancelAsync();
        // Task.Delay(delay, time) bez tokenu by na zrušení nereagoval a tohle by viselo
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task.WaitAsync(Guard));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task OperationCanceledFromFn_WithoutOurCancel_IsRetriedLikeAnyError()
    {
        // timeout HttpClientu hází TaskCanceledException, ačkoli NÁŠ token zrušený není
        Task<string> Fn(int attempt, CancellationToken ct) => attempt == 0
            ? Task.FromException<string>(new TaskCanceledException("http timeout"))
            : Task.FromResult("ok");

        Assert.Equal("ok", await Retry.RunAsync(Fn, new RetryOptions { Time = new InstantTime() }).WaitAsync(Guard));
    }

    [Fact]
    public async Task WorksWithTheRealTimeAndRandom()
    {
        Task<int> Fn(int attempt, CancellationToken ct) =>
            attempt == 0 ? Task.FromException<int>(new HttpRequestException("once")) : Task.FromResult(attempt);

        Assert.Equal(1, await Retry.RunAsync(Fn, new RetryOptions { BaseDelay = Ms(1) }).WaitAsync(Guard));
    }
}

public class BatchTests
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task ProcessesEverything_InInputOrder()
    {
        int[] items = [3, 1, 2];

        async Task<int> Worker(int x, CancellationToken ct)
        {
            await Task.Delay(x * 10, ct);          // 3 doběhne poslední, ve výsledku je první
            return x * 100;
        }

        var result = await Batch.ProcessAsync(items, Worker, concurrency: 3);
        Assert.Equal([(3, 300), (1, 100), (2, 200)], result.Ok);
        Assert.Empty(result.Failed);
        Assert.Equal([3, 1, 2], items);            // vstup se nemění
    }

    [Fact]
    public async Task RespectsTheConcurrencyLimit_AndUsesIt()
    {
        var gate = new Lock();
        int inFlight = 0, maxInFlight = 0;

        async Task<int> Worker(int x, CancellationToken ct)
        {
            lock (gate) maxInFlight = Math.Max(maxInFlight, ++inFlight);
            await Task.Delay(5 + x % 3 * 5, ct);
            lock (gate) inFlight--;
            return x;
        }

        await Batch.ProcessAsync([.. Enumerable.Range(0, 15)], Worker, concurrency: 4);
        Assert.True(maxInFlight == 4, $"běželo {maxInFlight} naráz: víc = WhenAll přes všechno; míň = sekvenčně");
    }

    [Fact]
    public async Task IsAPool_NotBatches()
    {
        // Položka 0 drží jeden slot, dokud ji neuvolní POSLEDNÍ položka.
        // Pool to zvládne (zbytek proteče druhým slotem), dávky po dvou se zaseknou.
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<int> Worker(int x, CancellationToken ct)
        {
            if (x == 0) await release.Task;
            else if (x == 5) release.SetResult();
            else await Task.Delay(1, ct);
            return x;
        }

        try
        {
            var result = await Batch.ProcessAsync([.. Enumerable.Range(0, 6)], Worker, concurrency: 2).WaitAsync(Guard);
            Assert.Equal([0, 1, 2, 3, 4, 5], result.Ok.Select(r => r.Item));
        }
        catch (TimeoutException)
        {
            Assert.Fail("zaseklo se to: zpracováváš po dávkách, ne poolem");
        }
    }

    [Fact]
    public async Task ItemFailure_DoesNotStopTheOthers()
    {
        async Task<string> Worker(string s, CancellationToken ct)
        {
            await Task.Delay(s == "bad1" ? 30 : 1, ct);   // bad1 selže až PO bad2
            if (s.StartsWith("bad")) throw new InvalidOperationException($"cannot {s}");
            return s.ToUpperInvariant();
        }

        var result = await Batch.ProcessAsync(["a", "bad1", "b", "bad2", "c"], Worker, concurrency: 2);
        Assert.Equal([("a", "A"), ("b", "B"), ("c", "C")], result.Ok);
        // v pořadí vstupu, ne v pořadí, v jakém chyby nastaly
        Assert.Equal(["bad1", "bad2"], result.Failed.Select(f => f.Item));
        Assert.Equal(["cannot bad1", "cannot bad2"], result.Failed.Select(f => f.Error.Message));
        Assert.All(result.Failed, f => Assert.IsType<InvalidOperationException>(f.Error));
    }

    [Fact]
    public async Task RetriesEachItem_ThroughTheInjectedTime()
    {
        var calls = new ConcurrentDictionary<int, int>();
        var time = new InstantTime();

        Task<int> Worker(int x, CancellationToken ct)
        {
            var n = calls.AddOrUpdate(x, 1, (_, c) => c + 1);
            return x == 2 && n < 3 ? Task.FromException<int>(new HttpRequestException("flaky")) : Task.FromResult(x);
        }

        var result = await Batch.ProcessAsync([1, 2, 3], Worker, concurrency: 2,
            new RetryOptions { Retries = 2, BaseDelay = TimeSpan.FromMilliseconds(50), Time = time, Rand = () => 1.0 });
        Assert.Equal([(1, 1), (2, 2), (3, 3)], result.Ok);
        Assert.Empty(result.Failed);
        Assert.Equal(new Dictionary<int, int> { [1] = 1, [2] = 3, [3] = 1 }, calls.ToDictionary());
        Assert.True(time.Delays.SequenceEqual([TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(100)]),
            "RetryOptions musí dojít až do Retry.RunAsync");
    }

    [Fact]
    public async Task DoesNotRetryByDefault()
    {
        var calls = 0;
        Task<int> Worker(int x, CancellationToken ct)
        {
            Interlocked.Increment(ref calls);
            return Task.FromException<int>(new HttpRequestException("down"));
        }

        var result = await Batch.ProcessAsync([1], Worker, concurrency: 1);
        Assert.Equal(1, calls);
        Assert.Empty(result.Ok);
        Assert.Equal([1], result.Failed.Select(f => f.Item));
    }

    [Fact]
    public async Task NullAndZero_AreStillResults()
    {
        Task<int?> Worker(int x, CancellationToken ct) => Task.FromResult<int?>(x == 2 ? null : 0);

        var result = await Batch.ProcessAsync([1, 2], Worker, concurrency: 2);
        Assert.Equal([(1, (int?)0), (2, (int?)null)], result.Ok);
        Assert.Empty(result.Failed);
    }

    [Fact]
    public async Task Cancellation_Propagates_AndNothingStartsAfterwards()
    {
        using var cts = new CancellationTokenSource();
        var started = new ConcurrentQueue<int>();
        var finished = new ConcurrentQueue<int>();
        var cancelled = new ConcurrentQueue<int>();

        async Task<int> Worker(int x, CancellationToken ct)
        {
            started.Enqueue(x);
            if (x == 4) cts.Cancel();              // „Ctrl-C" přesně ve chvíli, kdy startuje položka 4
            try
            {
                await Task.Delay(5, ct);
            }
            catch (OperationCanceledException)
            {
                cancelled.Enqueue(x);
                throw;
            }
            finished.Enqueue(x);
            return x;
        }

        var batch = Batch.ProcessAsync([.. Enumerable.Range(0, 20)], Worker, concurrency: 2,
            new RetryOptions { Retries = 2, Time = new InstantTime() }, cts.Token);

        // zrušení celé dávky není „položka selhala": nesbírá se do Failed, letí ven
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => batch.WaitAsync(Guard));

        Assert.Contains(4, cancelled);
        // každý rozběhnutý worker buď doběhl, nebo dostal zrušení — a právě jednou
        Assert.Equal(started.Except(finished).Order(), cancelled.Order());
        Assert.True(started.Count <= 6, $"po zrušení se nespouští další položky (startovalo {started.Count})");
        var snapshot = started.ToArray();
        await Task.Delay(30);
        Assert.Equal(snapshot, started);
    }

    [Fact]
    public async Task CancelAfter_CancelsRunningWorkers()
    {
        var started = new ConcurrentQueue<int>();
        var cancelled = new ConcurrentQueue<int>();

        async Task<int> Worker(int x, CancellationToken ct)
        {
            started.Enqueue(x);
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

        // volající dá dávce deadline zvenku — ProcessAsync k tomu nepotřebuje parametr navíc
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(20));
        // worker(item, CancellationToken.None) → worker o zrušení neví a tohle visí
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Batch.ProcessAsync([.. Enumerable.Range(0, 10)], Worker, concurrency: 2, ct: cts.Token).WaitAsync(Guard));
        Assert.Equal([0, 1], started.Order());
        Assert.Equal([0, 1], cancelled.Order());
    }

    [Fact]
    public async Task EmptyInput()
    {
        var result = await Batch.ProcessAsync(Array.Empty<int>(), (x, _) => Task.FromResult(x), concurrency: 3);
        Assert.Empty(result.Ok);
        Assert.Empty(result.Failed);
    }
}
