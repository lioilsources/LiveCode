using System.Collections.Concurrent;
using System.Diagnostics;

public class DrillTests
{
    static readonly TimeSpan Short = TimeSpan.FromMilliseconds(20);
    static readonly TimeSpan Long = TimeSpan.FromSeconds(5);
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);   // špatné řešení se typicky zasekne; ať test spadne, ne visí

    static async Task<int> ValueAfter(int ms, int value, CancellationToken ct)
    {
        await Task.Delay(ms, ct);
        return value;
    }

    static async Task<int> FailAfter(int ms, string message, CancellationToken ct)
    {
        await Task.Delay(ms, ct);
        throw new InvalidOperationException(message);
    }

    [Fact]
    public void OperationTimeoutException_IsTimeoutException_WithMessageAndTimeout()
    {
        var e = new OperationTimeoutException(TimeSpan.FromMilliseconds(50));
        Assert.IsAssignableFrom<TimeoutException>(e);
        Assert.Equal("timeout after 50 ms", e.Message);
        Assert.Equal(TimeSpan.FromMilliseconds(50), e.Timeout);
    }

    [Fact]
    public async Task ReturnsValue_WhenOpIsFastEnough()
    {
        Assert.Equal(42, await Timeouts.WithTimeout(ct => ValueAfter(1, 42, ct), Long));
    }

    [Fact]
    public async Task PassesThroughTheOriginalError()
    {
        // `catch (Exception) { throw new OperationTimeoutException… }` by z každé chyby udělalo timeout
        var e = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Timeouts.WithTimeout(ct => FailAfter(1, "orig", ct), Long));
        Assert.Equal("orig", e.Message);
    }

    [Fact]
    public async Task Timeout_ThrowsOperationTimeoutException_WrappingTheCancellation()
    {
        var e = await Assert.ThrowsAsync<OperationTimeoutException>(
            () => Timeouts.WithTimeout(ct => ValueAfter(Timeout.Infinite, 0, ct), Short).WaitAsync(Guard));
        Assert.Equal(Short, e.Timeout);
        Assert.IsAssignableFrom<OperationCanceledException>(e.InnerException);
    }

    [Fact]
    public async Task Timeout_ReallyCancelsTheOperation_BeforeThrowing()
    {
        var events = new ConcurrentQueue<string>();

        async Task<string> Op(CancellationToken ct)
        {
            events.Enqueue("start");
            try
            {
                await Task.Delay(Timeout.Infinite, ct);   // skončí JEN zrušením tokenu
                events.Enqueue("finished");
                return "late";
            }
            catch (OperationCanceledException)
            {
                events.Enqueue("cancelled");
                throw;
            }
            finally
            {
                events.Enqueue("cleanup");
            }
        }

        var sw = Stopwatch.StartNew();
        await Assert.ThrowsAsync<OperationTimeoutException>(() => Timeouts.WithTimeout(Op, Short).WaitAsync(Guard));
        // už teď, bez dalšího čekání: op dostala zrušený token a uklidila po sobě
        // (WaitAsync(timeout) nebo WhenAny s Task.Delay by ji nechaly viset)
        Assert.Equal(["start", "cancelled", "cleanup"], events);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(1), "na timeout se nečeká do konce operace");
    }

    [Fact]
    public async Task CancelFromCaller_IsNotATimeout()
    {
        using var caller = new CancellationTokenSource();
        caller.CancelAfter(Short);
        // `catch (OperationCanceledException)` bez filtru `when` by zrušení přebarvilo na timeout
        var e = await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Timeouts.WithTimeout(ct => ValueAfter(Timeout.Infinite, 0, ct), Long, caller.Token).WaitAsync(Guard));
        Assert.True(caller.IsCancellationRequested);
        Assert.IsNotType<OperationTimeoutException>(e);
    }

    [Fact]
    public async Task CallerTokenReachesTheOperation()
    {
        using var caller = new CancellationTokenSource();
        CancellationToken seen = default;

        var task = Timeouts.WithTimeout(async ct =>
        {
            seen = ct;
            await Task.Delay(Timeout.Infinite, ct);
            return 0;
        }, Long, caller.Token);

        await caller.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task.WaitAsync(Guard));
        Assert.True(seen.IsCancellationRequested, "zrušení volajícím musí dojít až do op (linked token, ne nový)");
    }
}
