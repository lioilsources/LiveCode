public class DrillTests
{
    static async Task<int> Ok(int value, int ms = 5)
    {
        await Task.Delay(ms);
        return value;
    }

    static async Task<int> Fail(string message, int ms = 5)
    {
        await Task.Delay(ms);
        throw new InvalidOperationException(message);
    }

    [Fact]
    public async Task SplitsValuesAndErrors_KeepingInputOrder()
    {
        var (values, errors) = await Settled.WhenAllSettled([Ok(1, 30), Fail("a"), Ok(2), Fail("b", 20), Ok(3, 1)]);
        Assert.Equal([1, 2, 3], values);
        Assert.Equal(["InvalidOperationException: a", "InvalidOperationException: b"], errors);
    }

    [Fact]
    public async Task DoesNotFailFast()
    {
        // rychlá chyba nesmí zahodit pomalý úspěch (holé `await Task.WhenAll` by tady vyhodilo)
        var (values, errors) = await Settled.WhenAllSettled([Fail("fast", 1), Ok(7, 30)]);
        Assert.Equal([7], values);
        Assert.Equal(["InvalidOperationException: fast"], errors);
    }

    [Fact]
    public async Task NeverThrows_EvenWhenEverythingFails()
    {
        var (values, errors) = await Settled.WhenAllSettled([Fail("x"), Fail("y")]);
        Assert.Empty(values);
        Assert.Equal(["InvalidOperationException: x", "InvalidOperationException: y"], errors);
    }

    [Fact]
    public async Task ErrorCarriesTheRealExceptionType_NotAggregateException()
    {
        static async Task<int> NotFound() { await Task.Yield(); throw new KeyNotFoundException("no such user"); }
        static async Task<int> Crash() { await Task.Yield(); throw new DivideByZeroException("division by zero"); }

        // t.Exception!.Message by dalo "One or more errors occurred. (…)" — chceš InnerException / await
        var (_, errors) = await Settled.WhenAllSettled([NotFound(), Crash()]);
        Assert.Equal(["KeyNotFoundException: no such user", "DivideByZeroException: division by zero"], errors);
    }

    [Fact]
    public async Task CanceledTask_IsAnErrorItem()
    {
        var canceled = Task.FromCanceled<int>(new CancellationToken(canceled: true));
        var (values, errors) = await Settled.WhenAllSettled([Ok(1), canceled]);
        Assert.Equal([1], values);
        Assert.Equal(["TaskCanceledException: A task was canceled."], errors);
    }

    [Fact]
    public async Task LazySelect_IsEnumeratedOnce_AndEverythingRunsConcurrently()
    {
        var gate = new Lock();
        int calls = 0, inFlight = 0, maxInFlight = 0;

        async Task<int> Tracked(int value)
        {
            lock (gate) { calls++; maxInFlight = Math.Max(maxInFlight, ++inFlight); }
            await Task.Delay(10);
            lock (gate) inFlight--;
            if (value == 2) throw new InvalidOperationException("two");
            return value;
        }

        // Select je líný: Task vznikne (a rozběhne se) až při vyčíslení.
        var (values, errors) = await Settled.WhenAllSettled(Enumerable.Range(1, 3).Select(Tracked));
        Assert.Equal([1, 3], values);
        Assert.Equal(["InvalidOperationException: two"], errors);
        Assert.True(calls == 3, $"vyčísleno víckrát → každá položka spuštěná {calls / 3.0:0.#}× (Count() + foreach, WhenAll + foreach…)");
        Assert.True(maxInFlight == 3, $"foreach + await přímo nad líným Select je SEKVENČNÍ (běželo {maxInFlight} naráz) — nejdřív ToList()");
    }

    [Fact]
    public async Task DefaultValues_AreStillValues()
    {
        var (values, errors) = await Settled.WhenAllSettled([Ok(0), Ok(1)]);
        Assert.Equal([0, 1], values);
        Assert.Empty(errors);
    }

    [Fact]
    public async Task EmptyInput()
    {
        var (values, errors) = await Settled.WhenAllSettled(Array.Empty<Task<string>>());
        Assert.Empty(values);
        Assert.Empty(errors);
    }
}
