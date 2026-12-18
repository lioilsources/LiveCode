// EXAMPLE 02 — čas bez čekání: FakeTimeProvider, retry se zaznamenaným backoffem, timeout přes Advance
//
//   dotnet test lessons/G6-testing-data/examples/02-fakes-and-time --filter "FullyQualifiedName~Time"
//
// FakeTimeProvider (balíček Microsoft.Extensions.TimeProvider.Testing) stojí, dokud ho neposuneš:
// GetUtcNow() vrací pořád totéž a časovače (Task.Delay(…, time), CancellationTokenSource(…, time),
// WaitAsync(…, time)) vystřelí až při Advance(...). Obdoba Jest fake timers, ale bez globální magie.

using Microsoft.Extensions.Time.Testing;

public class InviteTimeTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Invite_IsValidUntilTheLastTick()
    {
        var service = new InviteService(_time);
        var invite = service.Issue();

        _time.Advance(InviteService.Lifetime - TimeSpan.FromTicks(1));
        Assert.True(service.IsValid(invite));

        _time.Advance(TimeSpan.FromTicks(1));   // přesně ExpiresAt → už neplatí
        Assert.False(service.IsValid(invite));
    }

    [Fact]
    public void Invite_ExpiresAtIsComputedFromTheInjectedClock()
    {
        var invite = new InviteService(_time).Issue();

        // S DateTime.UtcNow v kódu by tady vyšel dnešek, ne rok 2030 → test chytí natvrdo zadrátovaný čas.
        Assert.Equal(new DateTimeOffset(2030, 1, 2, 9, 0, 0, TimeSpan.Zero), invite.ExpiresAt);
    }
}

public class RetryTimeTests
{
    [Fact]
    public async Task Retry_BacksOffExponentially_WithoutWaiting()
    {
        var calls = 0;
        var waits = new List<TimeSpan>();

        var result = await Retry.WithBackoffAsync(
            _ => ++calls < 3 ? throw new HttpRequestException("flaky") : Task.FromResult("ok"),
            attempts: 5,
            delay: (d, _) => { waits.Add(d); return Task.CompletedTask; });   // „spí" 0 ms

        Assert.Equal("ok", result);
        Assert.Equal([TimeSpan.FromMilliseconds(500), TimeSpan.FromSeconds(1)], waits);
    }

    [Fact]
    public async Task Retry_LastAttemptFailure_IsRethrown()
    {
        var waits = 0;

        await Assert.ThrowsAsync<HttpRequestException>(() => Retry.WithBackoffAsync<string>(
            _ => throw new HttpRequestException("down"),
            attempts: 3,
            delay: (_, _) => { waits++; return Task.CompletedTask; }));

        Assert.Equal(2, waits);   // mezi třemi pokusy jsou dvě čekání, po posledním už ne
    }
}

public class TimeoutTimeTests
{
    private readonly FakeTimeProvider _time = new();

    [Fact]
    public async Task Rates_NoAnswer_TimesOutAndCancelsTheFetch()
    {
        var fetchCancelled = false;
        var client = new RatesClient(async ct =>
        {
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, ct);   // závislost, která „visí navždy"
                return 0m;
            }
            catch (OperationCanceledException)
            {
                fetchCancelled = true;
                throw;
            }
        }, _time);

        var task = client.GetRateAsync();
        Assert.False(task.IsCompleted);                    // visí a čeká na čas

        _time.Advance(RatesClient.Timeout);                // časovač vystřelí synchronně uvnitř Advance

        var ex = await Assert.ThrowsAsync<TimeoutException>(() => task);
        Assert.Equal("rates did not answer within 2 s", ex.Message);
        Assert.True(fetchCancelled, "timeout má práci zrušit, ne jen přestat čekat");
    }

    [Fact]
    public async Task Rates_CallerCancels_IsNotReportedAsTimeout()
    {
        using var cts = new CancellationTokenSource();
        var client = new RatesClient(async ct =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, ct);
            return 0m;
        }, _time);

        var task = client.GetRateAsync(cts.Token);
        await cts.CancelAsync();

        // zrušení volajícím není timeout: ven jde OperationCanceledException (TaskCanceledException je podtřída)
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => task);
    }
}
