/// <summary>Injektovaný fetch. Počítá, kolik volání běží zároveň — čas neměříme.</summary>
sealed class FakeApi(int? failOn = null)
{
    private readonly Lock _gate = new();
    private int _inFlight;
    public List<int> Called { get; } = [];
    public int MaxInFlight { get; private set; }

    public async Task<string> Fetch(int id)
    {
        lock (_gate)   // continuations běží na různých vláknech z poolu → zámek
        {
            Called.Add(id);
            MaxInFlight = Math.Max(MaxInFlight, ++_inFlight);
        }
        try
        {
            await Task.Delay(10 * (4 - id));   // id 3 doběhne první, id 1 poslední
            if (id == failOn) throw new InvalidOperationException($"boom {id}");
            return $"user-{id}";
        }
        finally
        {
            lock (_gate) _inFlight--;
        }
    }
}

public class DrillTests
{
    [Fact]
    public async Task Sequential_KeepsOrder_AndRunsOneAtATime()
    {
        var api = new FakeApi();
        Assert.Equal(["user-1", "user-2", "user-3"], await Fetcher.FetchSequential([1, 2, 3], api.Fetch));
        Assert.True(api.MaxInFlight == 1, $"sekvenčně = další fetch startuje až po doběhnutí předchozího (běželo {api.MaxInFlight} naráz)");
    }

    [Fact]
    public async Task Parallel_KeepsInputOrder_EvenWhenLastFinishesFirst()
    {
        var api = new FakeApi();
        Assert.Equal(["user-1", "user-2", "user-3"], await Fetcher.FetchParallel([1, 2, 3], api.Fetch));
    }

    [Fact]
    public async Task Parallel_RunsEverythingAtOnce()
    {
        var api = new FakeApi();
        await Fetcher.FetchParallel([1, 2, 3], api.Fetch);
        Assert.True(api.MaxInFlight == 3, $"await ve smyčce je pořád sekvenční (běželo {api.MaxInFlight} naráz)");
    }

    [Fact]
    public async Task Parallel_FirstError_Throws_AndEverythingWasStarted()
    {
        var api = new FakeApi(failOn: 2);
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => Fetcher.FetchParallel([1, 2, 3], api.Fetch));
        Assert.Equal("boom 2", e.Message);   // await rozbalí AggregateException — ven jde původní výjimka
        Assert.Equal([1, 2, 3], api.Called.Order());
    }

    [Fact]
    public async Task Sequential_StopsCallingAfterError()
    {
        var api = new FakeApi(failOn: 2);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Fetcher.FetchSequential([1, 2, 3], api.Fetch));
        Assert.Equal([1, 2], api.Called);
    }

    [Fact]
    public async Task EmptyInput_ReturnsEmptyArray()
    {
        var api = new FakeApi();
        Assert.Empty(await Fetcher.FetchSequential([], api.Fetch));
        Assert.Empty(await Fetcher.FetchParallel([], api.Fetch));
        Assert.Empty(api.Called);
    }

    [Fact]
    public async Task AcceptsAnyReadOnlyList_NotJustArrays()
    {
        var api = new FakeApi();
        Assert.Equal(["user-3", "user-1"], await Fetcher.FetchParallel(new List<int> { 3, 1 }, api.Fetch));
        Assert.Equal(["user-1", "user-2"], await Fetcher.FetchSequential(Enumerable.Range(1, 2).ToList(), api.Fetch));
    }
}
