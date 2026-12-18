// EXAMPLE 01 (pokračování) — životní cyklus v xUnit: instance na test, konstruktor + Dispose,
//                            IAsyncLifetime, IClassFixture, kolekce a paralelismus, výstup testu
//
//   dotnet test lessons/G6-testing-data/examples/01-xunit-basics --filter "FullyQualifiedName~PerTestInstanceTests"
//
// Žádné [SetUp] / beforeEach: setup je KONSTRUKTOR, úklid Dispose. xUnit vyrobí pro každý test
// novou instanci třídy, takže pole třídy test od testu nic nesdílí (≈ každý Go test má své lokály).

using Xunit.Abstractions;

public class PerTestInstanceTests : IDisposable
{
    private readonly List<string> _log = [];   // čerstvý list pro každý test
    private readonly ITestOutputHelper _output;

    // ITestOutputHelper = t.Log: výstup se ukáže u testu (Console.WriteLine se v xUnit ztratí)
    public PerTestInstanceTests(ITestOutputHelper output)
    {
        _output = output;
        _log.Add("setup");
    }

    [Fact]
    public void FirstTest_SeesOnlyItsOwnSetup()
    {
        _log.Add("first");
        Assert.Equal(["setup", "first"], _log);
    }

    [Fact]
    public void SecondTest_DoesNotSeeTheFirst()
    {
        _log.Add("second");
        Assert.Equal(["setup", "second"], _log);   // žádné "first": jiná instance
    }

    public void Dispose() => _output.WriteLine($"teardown after: {string.Join(", ", _log)}");   // ≈ t.Cleanup
}

// Async setup a úklid (otevřít spojení, nastartovat appku). V xUnit 2 vrací Task, ve v3 ValueTask.
public class AsyncSetupTests : IAsyncLifetime
{
    private Queue<int> _queue = null!;

    public async Task InitializeAsync()
    {
        await Task.Yield();          // tady by bylo `await app.StartAsync()` nebo otevření DB
        _queue = new Queue<int>([1, 2, 3]);
    }

    [Fact]
    public void Queue_IsReadyBeforeTheTestRuns() => Assert.Equal(1, _queue.Peek());

    public Task DisposeAsync() => Task.CompletedTask;
}

// --- IClassFixture: drahá věc JEDNOU pro všechny testy třídy -------------------

public sealed class PricingTableFixture : IDisposable
{
    public static int Created;                         // jen pro důkaz, že vznikla jednou
    public IReadOnlyDictionary<string, decimal> Prices { get; }

    public PricingTableFixture()
    {
        Interlocked.Increment(ref Created);
        Prices = new Dictionary<string, decimal> { ["pen"] = 25m, ["ink"] = 99.90m };   // read-only!
    }

    public void Dispose() { }                          // zavolá se po posledním testu třídy
}

public class SharedFixtureTests(PricingTableFixture table) : IClassFixture<PricingTableFixture>
{
    [Fact]
    public void Pen_HasPrice() => Assert.Equal(25m, table.Prices["pen"]);

    [Fact]
    public void Fixture_IsCreatedOncePerClass() => Assert.Equal(1, PricingTableFixture.Created);
    // 🧨 Sdílený objekt jen pro čtení. Kdyby do něj test zapisoval, výsledek závisí na pořadí testů.
}

// --- Kolekce: sdílení přes víc tříd a vypnutí paralelismu ---------------------
//
// Testy JEDNÉ třídy běží v xUnit postupně; různé třídy (= různé kolekce) paralelně.
// Třídy se stejným [Collection("…")] běží postupně a sdílí ICollectionFixture.
// DisableParallelization = true: kolekce neběží souběžně s ničím jiným (globální stav, port, soubor).

[CollectionDefinition("environment", DisableParallelization = true)]
public class EnvironmentCollection;

[Collection("environment")]
public class EnvironmentVariableTests
{
    [Fact]
    public void ReadsVariableSetByTheTest()
    {
        Environment.SetEnvironmentVariable("G6_DEMO", "on");   // proces-globální stav → vlastní kolekce
        try
        {
            Assert.Equal("on", Environment.GetEnvironmentVariable("G6_DEMO"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("G6_DEMO", null);   // úklid i při pádu
        }
    }
}
