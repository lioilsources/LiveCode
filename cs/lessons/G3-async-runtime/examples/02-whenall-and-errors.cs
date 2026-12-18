// Example 02 — WhenAll a chyby: await vyhodí JEN první výjimku, všechny jsou v task.Exception;
//              WhenAll sourozence neruší; „settled" ručně; linked CTS ≈ errgroup.WithContext;
//              WhenAny a WhenEach (.NET 9+)
//
//   dotnet run lessons/G3-async-runtime/examples/02-whenall-and-errors.cs

using System.Collections.Concurrent;
using System.Diagnostics;

var sw = Stopwatch.StartNew();
var log = new ConcurrentQueue<string>();   // continuations běží na různých vláknech → thread-safe

// 1) await WhenAll → jedna výjimka. Ostatní jsou v AggregateException na Tasku.
Console.WriteLine("== 1) await Task.WhenAll s dvěma chybami");
var all = Task.WhenAll(Fail("a", 40), Fail("b", 5), Ok("c", 1));
try
{
    await all;
}
catch (Exception e)                         // await rozbalí AggregateException → dostaneš JEDNU
{                                           // („fail a“, ačkoli „b“ spadlo dřív: pořadí nespoléhej)
    Console.WriteLine($"catch:          {e.GetType().Name}: {e.Message}");
    Console.WriteLine($"all.Exception:  {all.Exception!.GetType().Name} s {all.Exception.InnerExceptions.Count} chybami: " +
                      string.Join(", ", all.Exception.InnerExceptions.Select(x => x.Message)));
}
// .Wait() / .Result by naopak hodily celou AggregateException (a navíc blokují vlákno)

// 2) WhenAll při chybě NIC NERUŠÍ: pomalý sourozenec doběhne a jeho výsledek se zahodí.
Console.WriteLine("\n== 2) WhenAll neruší sourozence");
log.Clear();
sw.Restart();
try
{
    await Task.WhenAll(Fail("fast", 5), Work("slow", 60, CancellationToken.None));
}
catch (Exception e)
{
    Console.WriteLine($"{sw.ElapsedMilliseconds,3} ms  catch {e.Message}");   // až po 60 ms — WhenAll čeká na všechny
}
Console.WriteLine($"       log: {string.Join(", ", log)}");

// 3) „allSettled" ručně: Tasky jsou hot, takže await jeden po druhém je pořád souběžné.
Console.WriteLine("\n== 3) settled: hodnoty i chyby v pořadí vstupu");
Task<string>[] tasks = [Ok("x", 15), Fail("y", 5), Ok("z", 1)];
foreach (var t in tasks)
{
    try { Console.WriteLine($"ok    {await t}"); }
    catch (Exception e) { Console.WriteLine($"error {e.GetType().Name}: {e.Message}"); }
}

// 4) První chyba zruší ostatní: linked CancellationTokenSource (≈ errgroup.WithContext).
Console.WriteLine("\n== 4) linked CTS: první chyba zruší sourozence");
log.Clear();
sw.Restart();
using (var cts = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken.None))
{
    async Task<string> Guard(Func<CancellationToken, Task<string>> fn)
    {
        try { return await fn(cts.Token); }
        catch { cts.Cancel(); throw; }      // první chyba → zruš ostatní, výjimku pusť dál
    }

    try
    {
        await Task.WhenAll(
            Guard(ct => Work("slow-1", 1000, ct)),
            Guard(async _ => { await Task.Delay(5); throw new InvalidOperationException("boom"); }),
            Guard(ct => Work("slow-2", 1000, ct)));
    }
    catch (Exception e)                      // zrušené Tasky jsou Canceled, ne Faulted → ven jde „boom"
    {
        Console.WriteLine($"{sw.ElapsedMilliseconds,3} ms  catch {e.GetType().Name}: {e.Message}");
    }
}
Console.WriteLine($"       log: {string.Join(", ", log.Order())}");

// 5) WhenAny: první hotový (i chybou). Ostatní běží dál — zruš je sám.
Console.WriteLine("\n== 5) WhenAny");
var winner = await Task.WhenAny(Ok("slow", 50), Ok("fast", 5));
Console.WriteLine($"vyhrál: {await winner}");

// 6) WhenEach (.NET 9+): IAsyncEnumerable, Tasky v pořadí DOBĚHNUTÍ (≈ for r := range results).
Console.WriteLine("\n== 6) Task.WhenEach");
await foreach (var done in Task.WhenEach(Ok("30ms", 30), Ok("10ms", 10), Ok("20ms", 20)))
    Console.WriteLine($"hotovo: {await done}");

static async Task<string> Ok(string name, int ms)
{
    await Task.Delay(ms);
    return name;
}

static async Task<string> Fail(string name, int ms)
{
    await Task.Delay(ms);
    throw new InvalidOperationException($"fail {name}");
}

async Task<string> Work(string name, int ms, CancellationToken ct)
{
    log.Enqueue($"start {name}");
    try
    {
        await Task.Delay(ms, ct);
        log.Enqueue($"done {name}");
        return name;
    }
    catch (OperationCanceledException)
    {
        log.Enqueue($"cancelled {name}");
        throw;                                // zrušení vždy propusť dál
    }
}

// Výstup (časy z jednoho běhu):
//
// == 1) await Task.WhenAll s dvěma chybami
// catch:          InvalidOperationException: fail a
// all.Exception:  AggregateException s 2 chybami: fail a, fail b
//
// == 2) WhenAll neruší sourozence
//  60 ms  catch fail fast
//        log: start slow, done slow
//
// == 3) settled: hodnoty i chyby v pořadí vstupu
// ok    x
// error InvalidOperationException: fail y
// ok    z
//
// == 4) linked CTS: první chyba zruší sourozence
//   8 ms  catch InvalidOperationException: boom
//        log: cancelled slow-1, cancelled slow-2, start slow-1, start slow-2
//
// == 5) WhenAny
// vyhrál: fast
//
// == 6) Task.WhenEach
// hotovo: 10ms
// hotovo: 20ms
// hotovo: 30ms
