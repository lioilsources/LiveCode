using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;

public class RetryBackoffTests
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);
    static readonly Func<double> Half = () => 0.5; // náhoda napevno: polovina stropu

    /// <summary>
    /// Hodiny, které nečekají: Task.Delay(d, time, ct) si přes CreateTimer řekne o timer,
    /// my si zapíšeme d a timer hned „odpálíme". HangOn = k: k-tý timer neodpálí nikdy
    /// (visí, dokud čekání někdo nezruší tokenem).
    /// </summary>
    sealed class ScriptedTime(int? hangOn = null) : TimeProvider
    {
        public ConcurrentQueue<TimeSpan> Delays { get; } = new();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Delays.Enqueue(dueTime);
            if (Delays.Count != hangOn)
            {
                ThreadPool.QueueUserWorkItem(_ => callback(state));
            }

            return new NoopTimer();
        }

        sealed class NoopTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;
            public void Dispose() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    /// <summary>fn, která spadne na prvních `failures` pokusech a pak vrátí "ok".</summary>
    sealed class Flaky(int failures, Func<int, Exception>? error = null)
    {
        public ConcurrentQueue<int> Attempts { get; } = new();
        public ConcurrentQueue<Exception> Raised { get; } = new();

        public async Task<string> Call(int attempt, CancellationToken ct)
        {
            Attempts.Enqueue(attempt);
            await Task.Yield();
            if (Attempts.Count <= failures)
            {
                var e = error?.Invoke(attempt) ?? new HttpRequestException($"fail {attempt}"); // bez odpovědi = přechodná
                Raised.Enqueue(e);
                throw e;
            }

            return "ok";
        }
    }

    static RetryOptions Options(ScriptedTime time, int retries = 3, double baseMs = 100, double maxMs = 1000) => new()
    {
        Retries = retries,
        BaseDelay = TimeSpan.FromMilliseconds(baseMs),
        MaxDelay = TimeSpan.FromMilliseconds(maxMs),
        Time = time,
        Random = Half,
    };

    static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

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

    // --- BackoffDelay -------------------------------------------------------------

    [Fact]
    public void BackoffDelay_GrowsExponentially_AndIsCapped()
    {
        var delays = Enumerable.Range(0, 6).Select(n => Retry.BackoffDelay(n, Ms(100), Ms(1000), Half));

        Assert.Equal([Ms(50), Ms(100), Ms(200), Ms(400), Ms(500), Ms(500)], delays);
    }

    [Theory]
    [InlineData(0.0, 0)]
    [InlineData(0.25, 100)]
    [InlineData(0.999, 399.6)]
    public void BackoffDelay_IsFullJitter_RandomTimesCeiling(double random, double expectedMs)
    {
        Assert.Equal(Ms(expectedMs), Retry.BackoffDelay(2, Ms(100), Ms(10_000), () => random));
    }

    [Theory]
    [InlineData(31)]
    [InlineData(32)] // 1 << 32 == 1 v C#
    [InlineData(64)]
    [InlineData(1000)] // Math.Pow(2, 1000) * TimeSpan → OverflowException
    [InlineData(int.MaxValue)]
    public void BackoffDelay_SurvivesHugeAttemptNumbers(int n)
    {
        Assert.Equal(TimeSpan.FromSeconds(10), Retry.BackoffDelay(n, Ms(100), TimeSpan.FromSeconds(10), () => 1.0));
    }

    // --- IsTransient ----------------------------------------------------------------

    [Theory]
    [InlineData(null, true)] // odpověď nepřišla vůbec
    [InlineData(HttpStatusCode.InternalServerError, true)]
    [InlineData(HttpStatusCode.BadGateway, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(HttpStatusCode.RequestTimeout, true)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    [InlineData(HttpStatusCode.Unauthorized, false)]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.Conflict, false)]
    public void IsTransient_HttpErrors(HttpStatusCode? status, bool expected)
    {
        Assert.Equal(expected, Retry.IsTransient(new HttpRequestException("http", null, status)));
    }

    [Fact]
    public void IsTransient_TimeoutsYes_BugsAndValidationNo()
    {
        Assert.True(Retry.IsTransient(new TimeoutException()));
        Assert.True(Retry.IsTransient(new TaskCanceledException("HttpClient.Timeout")));
        Assert.False(Retry.IsTransient(new ArgumentException("bad input")));
        Assert.False(Retry.IsTransient(new InvalidOperationException("bug")));
    }

    // --- ExecuteAsync: úspěch a vyčerpání pokusů ------------------------------------------

    [Fact]
    public async Task ReturnsTheFirstSuccess_WithoutWaiting()
    {
        var time = new ScriptedTime();
        var fn = new Flaky(failures: 0);

        Assert.Equal("ok", await Retry.ExecuteAsync(fn.Call, Options(time)).WaitAsync(Guard));
        Assert.Equal([1], fn.Attempts);
        Assert.Empty(time.Delays);
    }

    [Fact]
    public async Task RetriesWithBackoff_UntilItSucceeds()
    {
        var time = new ScriptedTime();
        var fn = new Flaky(failures: 3);

        var result = await Retry.ExecuteAsync(fn.Call, Options(time)).WaitAsync(Guard);

        Assert.Equal("ok", result);
        Assert.Equal([1, 2, 3, 4], fn.Attempts);
        // Čeká se přes injektované hodiny (Task.Delay(d, options.Time, ct)), ne přes reálný čas.
        Assert.Equal([Ms(50), Ms(100), Ms(200)], time.Delays);
    }

    [Fact]
    public async Task DelaysAreCappedByMaxDelay()
    {
        var time = new ScriptedTime();
        var fn = new Flaky(failures: 5);

        await Retry.ExecuteAsync(fn.Call, Options(time, retries: 5, baseMs: 100, maxMs: 300)).WaitAsync(Guard);

        Assert.Equal([Ms(50), Ms(100), Ms(150), Ms(150), Ms(150)], time.Delays);
    }

    [Fact]
    public async Task GivesUpAfterRetriesPlusOneAttempts_WithTheLastError()
    {
        var time = new ScriptedTime();
        var fn = new Flaky(failures: 99);

        var raised = await Assert.ThrowsAsync<HttpRequestException>(() =>
            Retry.ExecuteAsync(fn.Call, Options(time, retries: 2)).WaitAsync(Guard));

        Assert.Equal([1, 2, 3], fn.Attempts);
        Assert.Same(fn.Raised.Last(), raised); // poslední chyba, ne první, ne zabalená
        Assert.Equal(2, time.Delays.Count); // po posledním pokusu se už nečeká
    }

    [Fact]
    public async Task ZeroRetries_MeansExactlyOneAttempt()
    {
        var time = new ScriptedTime();
        var fn = new Flaky(failures: 1);

        await Assert.ThrowsAsync<HttpRequestException>(() =>
            Retry.ExecuteAsync(fn.Call, Options(time, retries: 0)).WaitAsync(Guard));

        Assert.Equal([1], fn.Attempts);
        Assert.Empty(time.Delays);
    }

    [Fact]
    public async Task DefaultsWork_WithTheRealClockAndRandom()
    {
        var fn = new Flaky(failures: 2);
        var options = new RetryOptions { Retries = 3, BaseDelay = Ms(1), MaxDelay = Ms(5) };

        Assert.Equal("ok", await Retry.ExecuteAsync(fn.Call, options).WaitAsync(Guard));
        Assert.Equal([1, 2, 3], fn.Attempts);
    }

    // --- ExecuteAsync: co se opakuje ------------------------------------------------------

    [Fact]
    public async Task ShouldRetryFalse_StopsImmediately()
    {
        var time = new ScriptedTime();
        var fn = new Flaky(failures: 99, error: a => new ArgumentException($"fail {a}"));
        var asked = new ConcurrentQueue<(Exception, int)>();

        var raised = await Assert.ThrowsAsync<ArgumentException>(() => Retry.ExecuteAsync(fn.Call, Options(time, retries: 5) with
        {
            ShouldRetry = (e, attempt) =>
            {
                asked.Enqueue((e, attempt));
                return e is not ArgumentException;
            },
        }).WaitAsync(Guard));

        Assert.Equal("fail 1", raised.Message);
        Assert.Equal([1], fn.Attempts);
        Assert.Equal([(fn.Raised.Single(), 1)], asked);
        Assert.Empty(time.Delays);
    }

    [Fact]
    public async Task ShouldRetry_IsAskedAfterEveryFailure()
    {
        var time = new ScriptedTime();
        var attempts = new ConcurrentQueue<int>();
        var asked = new ConcurrentQueue<int>();

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Retry.ExecuteAsync<string>(async (attempt, _) =>
        {
            attempts.Enqueue(attempt);
            await Task.Yield();
            throw attempt < 3 ? new TimeoutException("transient") : new UnauthorizedAccessException("403");
        }, Options(time, retries: 9) with
        {
            ShouldRetry = (e, attempt) =>
            {
                asked.Enqueue(attempt);
                return e is TimeoutException;
            },
        }).WaitAsync(Guard));

        Assert.Equal([1, 2, 3], attempts);
        Assert.Equal([1, 2, 3], asked);
        Assert.Equal(2, time.Delays.Count);
    }

    [Fact]
    public async Task DefaultShouldRetry_DoesNotRetryAClientError()
    {
        var time = new ScriptedTime();
        var fn = new Flaky(failures: 99, error: _ => new HttpRequestException("bad", null, HttpStatusCode.BadRequest));

        await Assert.ThrowsAsync<HttpRequestException>(() => Retry.ExecuteAsync(fn.Call, Options(time)).WaitAsync(Guard));

        Assert.Equal([1], fn.Attempts); // 400 se opakováním nespraví
    }

    [Fact]
    public async Task DefaultShouldRetry_RetriesAServerError()
    {
        var time = new ScriptedTime();
        var fn = new Flaky(failures: 1, error: _ => new HttpRequestException("down", null, HttpStatusCode.ServiceUnavailable));

        Assert.Equal("ok", await Retry.ExecuteAsync(fn.Call, Options(time)).WaitAsync(Guard));
        Assert.Equal([1, 2], fn.Attempts);
    }

    [Fact]
    public async Task OperationCanceled_WithoutCallerCancellation_IsATimeoutAndIsRetried()
    {
        // Timeout HttpClientu: TaskCanceledException, ale volající nic nerušil.
        var time = new ScriptedTime();
        var fn = new Flaky(failures: 1, error: _ => new TaskCanceledException("HttpClient.Timeout"));

        Assert.Equal("ok", await Retry.ExecuteAsync(fn.Call, Options(time)).WaitAsync(Guard));
        Assert.Equal([1, 2], fn.Attempts);
    }

    // --- ExecuteAsync: zrušení ------------------------------------------------------------

    [Fact]
    public async Task CallerCancellation_IsNeverRetried_AndShouldRetryIsNotAsked()
    {
        var time = new ScriptedTime();
        using var cts = new CancellationTokenSource();
        var attempts = new ConcurrentQueue<int>();
        var asked = new ConcurrentQueue<int>();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Retry.ExecuteAsync<string>(async (attempt, ct) =>
        {
            attempts.Enqueue(attempt);
            await cts.CancelAsync();
            ct.ThrowIfCancellationRequested();
            return "unreachable";
        }, Options(time, retries: 5) with
        {
            ShouldRetry = (_, attempt) =>
            {
                asked.Enqueue(attempt);
                return true;
            },
        }, cts.Token).WaitAsync(Guard));

        // `catch (Exception)` bez filtru by se zeptal ShouldRetry a zkusil to znovu.
        Assert.Equal([1], attempts);
        Assert.Empty(asked);
        Assert.Empty(time.Delays);
    }

    [Fact]
    public async Task CancelWhileFnRuns_EndsPromptly()
    {
        var time = new ScriptedTime();
        using var cts = new CancellationTokenSource();
        var attempts = new ConcurrentQueue<int>();
        var asked = new ConcurrentQueue<int>();

        var run = Retry.ExecuteAsync<string>(async (attempt, ct) =>
        {
            attempts.Enqueue(attempt);
            await Task.Delay(Timeout.Infinite, ct); // visí, dokud někdo nezruší token
            return "unreachable";
        }, Options(time) with
        {
            ShouldRetry = (_, attempt) =>
            {
                asked.Enqueue(attempt);
                return true;
            },
        }, cts.Token);
        await WaitUntil(() => !attempts.IsEmpty || run.IsCompleted);

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Guard));
        Assert.Equal([1], attempts);
        Assert.Empty(asked);
        Assert.Empty(time.Delays);
    }

    [Fact]
    public async Task CancelDuringTheBackoffWait_EndsPromptly()
    {
        var time = new ScriptedTime(hangOn: 1);
        using var cts = new CancellationTokenSource();
        var fn = new Flaky(failures: 99);

        var run = Retry.ExecuteAsync(fn.Call, Options(time, baseMs: 10_000, maxMs: 60_000), cts.Token);
        await WaitUntil(() => time.Delays.Count == 1 || run.IsCompleted); // jsme uprostřed prvního čekání

        await cts.CancelAsync();

        // Polknuté zrušení (try { await Task.Delay } catch { }) by dojelo zbylé pokusy.
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Guard));
        Assert.Equal([1], fn.Attempts);
        Assert.Equal([TimeSpan.FromSeconds(5)], time.Delays);
    }

    [Fact]
    public async Task DeadlineAroundRetry_WorksLikeContextWithTimeout()
    {
        var time = new ScriptedTime(hangOn: 1);
        var fn = new Flaky(failures: 99);
        using var deadline = new CancellationTokenSource(TimeSpan.FromMilliseconds(20)); // ≈ context.WithTimeout

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Retry.ExecuteAsync(fn.Call, Options(time, baseMs: 10_000, maxMs: 60_000), deadline.Token).WaitAsync(Guard));

        Assert.Equal([1], fn.Attempts);
    }
}
