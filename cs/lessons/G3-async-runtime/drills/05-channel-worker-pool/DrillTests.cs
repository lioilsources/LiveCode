using System.Collections.Concurrent;
using System.Threading.Channels;

public class DrillTests
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);   // špatné řešení se typicky zasekne; ať test spadne, ne visí

    static ChannelReader<int> Filled(params int[] items)
    {
        var ch = Channel.CreateUnbounded<int>();
        foreach (var item in items) ch.Writer.TryWrite(item);
        ch.Writer.Complete();                     // ≈ close(jobs)
        return ch.Reader;
    }

    [Fact]
    public async Task ProcessesEverything_AndReturnsOnlyAfterAllHandlersFinished()
    {
        var finished = new ConcurrentQueue<int>();

        async Task Handler(int x, CancellationToken ct)
        {
            await Task.Delay(5 + x % 3 * 5, ct);
            finished.Enqueue(x);
        }

        var errors = await Workers.RunWorkers(Filled([.. Enumerable.Range(0, 10)]), 3, Handler).WaitAsync(Guard);
        // WhenAny místo WhenAll by se vrátilo, když skončí první worker — a ostatní by ještě pracovali
        Assert.Equal(Enumerable.Range(0, 10), finished.Order());
        Assert.Empty(errors);
    }

    [Fact]
    public async Task RunsExactlyNWorkersAtOnce()
    {
        var gate = new Lock();
        int inFlight = 0, maxInFlight = 0;

        async Task Handler(int x, CancellationToken ct)
        {
            lock (gate) maxInFlight = Math.Max(maxInFlight, ++inFlight);
            await Task.Delay(10, ct);
            lock (gate) inFlight--;
        }

        await Workers.RunWorkers(Filled([.. Enumerable.Range(0, 12)]), 4, Handler).WaitAsync(Guard);
        Assert.Equal(4, maxInFlight);
    }

    [Fact]
    public async Task KeepsReadingUntilTheWriterCompletes()
    {
        // producent je pomalejší než workeři: channel je chvílemi prázdný, ale ještě není zavřený
        var ch = Channel.CreateBounded<int>(2);
        var seen = new ConcurrentQueue<int>();
        var producer = Task.Run(async () =>
        {
            for (var i = 0; i < 5; i++)
            {
                await Task.Delay(10);
                await ch.Writer.WriteAsync(i);
            }
            ch.Writer.Complete();
        });

        Task Handler(int x, CancellationToken ct)
        {
            seen.Enqueue(x);
            return Task.CompletedTask;
        }

        await Workers.RunWorkers(ch.Reader, 2, Handler).WaitAsync(Guard);
        await producer;
        // `while (reader.TryRead(out var x))` skončí při první prázdné chvíli — ReadAllAsync čeká na Complete
        Assert.Equal([0, 1, 2, 3, 4], seen.Order());
    }

    [Fact]
    public async Task HandlerError_IsCollected_AndWorkerKeepsGoing()
    {
        var handled = new ConcurrentQueue<int>();

        async Task Handler(int x, CancellationToken ct)
        {
            await Task.Delay(2, ct);
            handled.Enqueue(x);
            if (x % 2 == 1) throw new InvalidOperationException($"bad {x}");
        }

        // 3 chyby, jen 2 workeři: kdyby chyba workera zabila, zbytek by nikdo nezpracoval
        var errors = await Workers.RunWorkers(Filled(0, 1, 2, 3, 4, 5), 2, Handler).WaitAsync(Guard);
        Assert.Equal([0, 1, 2, 3, 4, 5], handled.Order());
        Assert.Equal(["bad 1", "bad 3", "bad 5"], errors.Select(e => e.Message).Order());
        Assert.All(errors, e => Assert.IsType<InvalidOperationException>(e));
    }

    [Fact]
    public async Task OperationCanceledFromHandler_WithoutOurCancel_IsAnItemError()
    {
        // např. timeout HttpClientu: TaskCanceledException, ale náš ct zrušený není
        Task Handler(int x, CancellationToken ct) =>
            x == 1 ? Task.FromException(new TaskCanceledException("http timeout")) : Task.CompletedTask;

        var errors = await Workers.RunWorkers(Filled(0, 1, 2), 2, Handler).WaitAsync(Guard);
        var error = Assert.Single(errors);
        Assert.IsType<TaskCanceledException>(error);
    }

    [Fact]
    public async Task Cancellation_ReachesHandlers_PropagatesOut_AndNothingStartsAfterwards()
    {
        using var cts = new CancellationTokenSource();
        var ch = Channel.CreateUnbounded<int>();
        for (var i = 0; i < 10; i++) ch.Writer.TryWrite(i);   // channel zůstane otevřený
        var started = new ConcurrentQueue<int>();
        var cancelled = new ConcurrentQueue<int>();
        var bothStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task Handler(int x, CancellationToken ct)
        {
            started.Enqueue(x);
            if (started.Count == 2) bothStarted.TrySetResult();
            try
            {
                await Task.Delay(Timeout.Infinite, ct);   // skončí JEN zrušením tokenu
            }
            catch (OperationCanceledException)
            {
                cancelled.Enqueue(x);
                throw;
            }
        }

        var run = Workers.RunWorkers(ch.Reader, 2, Handler, cts.Token);
        await bothStarted.Task.WaitAsync(Guard);
        await cts.CancelAsync();

        // handler(item, CancellationToken.None) → handler o zrušení neví a tohle visí
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Guard));
        Assert.Equal([0, 1], cancelled.Order());
        // `catch (Exception)` bez `when` zrušení spolkne a worker si vezme další položku
        await Task.Delay(30);
        Assert.Equal([0, 1], started.Order());
    }

    [Fact]
    public async Task EmptyCompletedChannel_ReturnsNoErrors()
    {
        var errors = await Workers.RunWorkers(Filled(), 3, (_, _) => Task.CompletedTask).WaitAsync(Guard);
        Assert.Empty(errors);
    }
}
