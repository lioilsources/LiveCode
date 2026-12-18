using System.Collections.Concurrent;

sealed class Recorder
{
    private readonly Lock _gate = new();
    private int _inFlight;
    public ConcurrentQueue<string> Events { get; } = new();
    public int MaxInFlight { get; private set; }

    public async Task<string> Work(string name, int ms, CancellationToken ct)
    {
        Events.Enqueue($"start {name}");
        lock (_gate) MaxInFlight = Math.Max(MaxInFlight, ++_inFlight);
        try
        {
            await Task.Delay(ms, ct);
            Events.Enqueue($"done {name}");
            return name;
        }
        catch (OperationCanceledException)
        {
            await Task.Delay(10);                 // úklid, který sám chvíli trvá (zavření spojení…)
            Events.Enqueue($"cancelled {name}");
            throw;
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

    static Func<CancellationToken, Task<string>> Failing(Exception error, int ms = 10) => async ct =>
    {
        await Task.Delay(ms, ct);
        throw error;
    };

    [Fact]
    public async Task ReturnsResultsInInputOrder()
    {
        var r = new Recorder();
        var result = await Group.RunAll<string>(
            [ct => r.Work("a", 40, ct), ct => r.Work("b", 5, ct), ct => r.Work("c", 20, ct)]).WaitAsync(Guard);
        Assert.Equal(["a", "b", "c"], result);
        Assert.Equal(["done b", "done c", "done a"], r.Events.Where(e => e.StartsWith("done")));   // doběhly jinak
    }

    [Fact]
    public async Task RunsEverythingConcurrently()
    {
        var r = new Recorder();
        await Group.RunAll<string>(
            [ct => r.Work("a", 10, ct), ct => r.Work("b", 10, ct), ct => r.Work("c", 10, ct)]).WaitAsync(Guard);
        Assert.Equal(3, r.MaxInFlight);
    }

    [Fact]
    public async Task OriginalExceptionComesOut_NotAggregateOrCancellation()
    {
        var boom = new InvalidOperationException("boom");
        var r = new Recorder();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(
            () => Group.RunAll([ct => r.Work("a", Timeout.Infinite, ct), Failing(boom)]).WaitAsync(Guard));
        Assert.Same(boom, e);
    }

    [Fact]
    public async Task FirstError_CancelsSiblings_AndWaitsForTheirCleanup()
    {
        var r = new Recorder();
        // sourozenci by bez zrušení běželi navždy:
        //   holé WhenAll → nikdo je nezruší → zasekne se (TimeoutException z WaitAsync místo InvalidOperationException)
        await Assert.ThrowsAsync<InvalidOperationException>(() => Group.RunAll(
            [ct => r.Work("a", Timeout.Infinite, ct), Failing(new InvalidOperationException("boom")), ct => r.Work("b", Timeout.Infinite, ct)])
            .WaitAsync(Guard));
        // Už teď, bez dalšího čekání:
        //   Cancel() a hned throw (bez počkání na sourozence) → úklid ještě nedoběhl, žádné "cancelled"
        Assert.Equal(["cancelled a", "cancelled b"], r.Events.Where(e => e.StartsWith("cancelled")).Order());
    }

    [Fact]
    public async Task SiblingsDoNotKeepRunningAfterTheError()
    {
        var r = new Recorder();
        await Assert.ThrowsAsync<InvalidOperationException>(() => Group.RunAll(
            [ct => r.Work("a", 40, ct), Failing(new InvalidOperationException("boom"), 5)]).WaitAsync(Guard));
        await Task.Delay(80);
        Assert.DoesNotContain("done a", r.Events);
    }

    [Fact]
    public async Task CallerCancellation_CancelsEverything()
    {
        using var caller = new CancellationTokenSource();
        caller.CancelAfter(20);
        var r = new Recorder();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Group.RunAll(
            [ct => r.Work("a", Timeout.Infinite, ct), ct => r.Work("b", Timeout.Infinite, ct)], caller.Token).WaitAsync(Guard));
        Assert.Equal(["cancelled a", "cancelled b"], r.Events.Where(e => e.StartsWith("cancelled")).Order());
    }

    [Fact]
    public async Task EmptyInput()
    {
        Assert.Empty(await Group.RunAll(Array.Empty<Func<CancellationToken, Task<int>>>()));
    }
}
