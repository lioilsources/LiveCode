// Example 03 — concurrency limit: WhenAll bez limitu vs SemaphoreSlim vs Parallel.ForEachAsync
//              (≈ errgroup.SetLimit); race „check-then-act" přes await, SemaphoreSlim(1,1),
//              cache Tasků (singleflight), ConcurrentDictionary.GetOrAdd volá factory víckrát
//
//   dotnet run lessons/G3-async-runtime/examples/03-concurrency-limit.cs

using System.Collections.Concurrent;
using System.Diagnostics;

var ids = Enumerable.Range(0, 50).ToArray();
var api = new FakeApi();
var sw = Stopwatch.StartNew();

// 1) WhenAll přes všechno = 50 requestů naráz
await Task.WhenAll(ids.Select(id => api.Call(id, CancellationToken.None)));
Console.WriteLine($"WhenAll(map):              max souběžně = {api.Max,2}, {sw.ElapsedMilliseconds,3} ms");

// 2) SemaphoreSlim kolem volání UVNITŘ každého Tasku
api.Reset(); sw.Restart();
var users = await MapWithSemaphore(ids, 5, api.Call);
Console.WriteLine($"SemaphoreSlim(5)+WhenAll:  max souběžně = {api.Max,2}, {sw.ElapsedMilliseconds,3} ms");
Console.WriteLine($"pořadí zachováno: [{string.Join(", ", users.Take(4))}] …");

// 3) Parallel.ForEachAsync: vestavěný pool; výsledky zapisuj přes index
api.Reset(); sw.Restart();
var results = new string[ids.Length];
await Parallel.ForEachAsync(ids, new ParallelOptions { MaxDegreeOfParallelism = 5 },
    async (id, ct) => results[id] = await api.Call(id, ct));
Console.WriteLine($"Parallel.ForEachAsync(5):  max souběžně = {api.Max,2}, {sw.ElapsedMilliseconds,3} ms");

// 4) Race: check-then-act přes await. Vlákna jsou skutečná, takže i bez awaitu je
//    Dictionary z víc Tasků data race — tady ale stačí ten await mezi check a act.
Console.WriteLine();
var loads = 0;
async Task<string> Load(string key)
{
    Interlocked.Increment(ref loads);
    await Task.Delay(10);
    return key.ToUpperInvariant();
}

var naive = new ConcurrentDictionary<string, string>();
async Task<string> GetNaive(string key)
{
    if (naive.TryGetValue(key, out var hit)) return hit;   // check
    var value = await Load(key);                           // 🧨 await mezi check a act
    naive[key] = value;                                    // act
    return value;
}
await Task.WhenAll(GetNaive("x"), GetNaive("x"), GetNaive("x"));
Console.WriteLine($"naivní cache:          Load zavolán {loads}× (race přes await)");

// Fix 1: SemaphoreSlim(1, 1) jako async mutex — `lock` s await nejde (CS1996)
loads = 0;
var gate = new SemaphoreSlim(1, 1);
var locked = new Dictionary<string, string>();
async Task<string> GetLocked(string key)
{
    await gate.WaitAsync();
    try
    {
        if (!locked.TryGetValue(key, out var value))
            locked[key] = value = await Load(key);
        return value;
    }
    finally
    {
        gate.Release();                                    // vždy ve finally
    }
}
await Task.WhenAll(GetLocked("x"), GetLocked("x"), GetLocked("x"));
Console.WriteLine($"SemaphoreSlim(1,1):    Load zavolán {loads}×");

// Fix 2: ukládej Task, ne hodnotu (≈ singleflight). Lazy zaručí, že Load startuje jednou.
loads = 0;
var flights = new ConcurrentDictionary<string, Lazy<Task<string>>>();
Task<string> GetSingleflight(string key) =>
    flights.GetOrAdd(key, k => new Lazy<Task<string>>(() => Load(k))).Value;   // Task jde awaitovat opakovaně
await Task.WhenAll(GetSingleflight("x"), GetSingleflight("x"), GetSingleflight("x"));
Console.WriteLine($"cache Lazy<Task>:      Load zavolán {loads}×");

// 5) GetOrAdd je atomický pro ZÁPIS, ale factory může běžet víckrát souběžně.
var factoryCalls = 0;
var dict = new ConcurrentDictionary<string, int>();
using var barrier = new Barrier(4);                        // 4 vlákna vstoupí do factory naráz
Parallel.For(0, 4, _ => dict.GetOrAdd("k", _ =>
{
    Interlocked.Increment(ref factoryCalls);
    barrier.SignalAndWait(TimeSpan.FromMilliseconds(200));
    return 42;
}));
Console.WriteLine($"GetOrAdd(factory):     factory zavolána {factoryCalls}×, ve slovníku {dict.Count} hodnota");

static async Task<TOut[]> MapWithSemaphore<TIn, TOut>(
    IReadOnlyList<TIn> items, int limit, Func<TIn, CancellationToken, Task<TOut>> fn,
    CancellationToken ct = default)
{
    using var sem = new SemaphoreSlim(limit);

    async Task<TOut> One(TIn item)
    {
        await sem.WaitAsync(ct);               // nejdřív slot…
        try
        {
            ct.ThrowIfCancellationRequested(); // slot mohl uvolnit právě zrušený worker
            return await fn(item, ct);         // …teprve pak zavolej fn (Task je hot!)
        }
        finally { sem.Release(); }
    }

    return await Task.WhenAll(items.Select(One));   // pořadí drží WhenAll
}

sealed class FakeApi
{
    private int _inFlight;
    private int _max;
    public int Max => Volatile.Read(ref _max);

    public void Reset() { _inFlight = 0; _max = 0; }

    public async Task<string> Call(int id, CancellationToken ct)
    {
        var now = Interlocked.Increment(ref _inFlight);       // víc vláken naráz → Interlocked
        int seen;
        while (now > (seen = Volatile.Read(ref _max)) &&
               Interlocked.CompareExchange(ref _max, now, seen) != seen) { }
        try
        {
            await Task.Delay(10 + id % 3 * 10, ct);           // různě dlouhé requesty
            return $"user-{id}";
        }
        finally
        {
            Interlocked.Decrement(ref _inFlight);
        }
    }
}

// Výstup (časy z jednoho běhu):
//
// WhenAll(map):              max souběžně = 50,  34 ms
// SemaphoreSlim(5)+WhenAll:  max souběžně =  5, 240 ms
// pořadí zachováno: [user-0, user-1, user-2, user-3] …
// Parallel.ForEachAsync(5):  max souběžně =  5, 222 ms
//
// naivní cache:          Load zavolán 3× (race přes await)
// SemaphoreSlim(1,1):    Load zavolán 1×
// cache Lazy<Task>:      Load zavolán 1×
// GetOrAdd(factory):     factory zavolána 4×, ve slovníku 1 hodnota
