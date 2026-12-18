// Example 04 — CancellationToken ≈ Go ctx: CancelAfter, linked token, timeout vs zrušení volajícím,
//              WaitAsync práci NEZRUŠÍ 🧨, spolknuté zrušení, CPU smyčka s ThrowIfCancellationRequested,
//              .Wait() a hladovění thread poolu
//
//   dotnet run lessons/G3-async-runtime/examples/04-cancellation-and-timeout.cs

using System.Collections.Concurrent;
using System.Diagnostics;

var sw = Stopwatch.StartNew();
var log = new ConcurrentQueue<string>();

// 1) Timeout přes token, který jde až dolů (≈ context.WithTimeout)
Console.WriteLine("== 1) CancelAfter + token předaný dolů");
using (var cts = new CancellationTokenSource())
{
    cts.CancelAfter(TimeSpan.FromMilliseconds(20));
    try
    {
        await Download("a", 1000, cts.Token);
    }
    catch (OperationCanceledException e)      // chytej OCE, ne TaskCanceledException (to je jen podtřída)
    {
        Console.WriteLine($"{sw.ElapsedMilliseconds,3} ms  {e.GetType().Name}, náš token: {e.CancellationToken == cts.Token}");
    }
}
Console.WriteLine($"       log: {string.Join(", ", log)}");

// 2) WaitAsync(timeout) přestane ČEKAT, ale práci nezruší — ta běží dál (≈ Promise.race)
Console.WriteLine("\n== 2) WaitAsync bez tokenu dolů 🧨");
log.Clear(); sw.Restart();
try
{
    await Download("b", 60, CancellationToken.None).WaitAsync(TimeSpan.FromMilliseconds(20));
}
catch (TimeoutException e)
{
    Console.WriteLine($"{sw.ElapsedMilliseconds,3} ms  {e.GetType().Name}: {e.Message}");
}
await Task.Delay(80);
Console.WriteLine($"{sw.ElapsedMilliseconds,3} ms  log: {string.Join(", ", log)}   ← request doběhl, nikdo ho nechce");

// 3) Linked token: zrušení volajícím (klient odešel) + vlastní timeout. Kdo to byl?
Console.WriteLine("\n== 3) linked token: timeout vs zrušení volajícím");
using (var request = new CancellationTokenSource())
{
    Console.WriteLine($"timeout:     {await Classify(request.Token, timeoutMs: 20)}");
    request.CancelAfter(10);                  // „klient zavřel spojení" dřív, než vyprší timeout
    Console.WriteLine($"klient pryč: {await Classify(request.Token, timeoutMs: 500)}");
}

// 4) Spolknuté zrušení: catch (Exception) v cyklu zrušení „přežije" a cyklus jede dál 🧨
Console.WriteLine("\n== 4) catch (Exception) spolkne zrušení");
using (var cts = new CancellationTokenSource(25))
{
    var rounds = 0;
    sw.Restart();
    while (sw.ElapsedMilliseconds < 100)      // pojistka, aby ukázka skončila
    {
        try { await Task.Delay(10, cts.Token); rounds++; }
        catch (Exception) { rounds++; }       // 🧨 OCE je taky Exception
    }
    Console.WriteLine($"špatně: cyklus jel {sw.ElapsedMilliseconds} ms a udělal {rounds:N0} kol — zrušený Delay hází hned, točí se naprázdno");
}
using (var cts = new CancellationTokenSource(25))
{
    sw.Restart();
    try
    {
        while (true)
        {
            try { await Task.Delay(10, cts.Token); }
            catch (Exception e) when (e is not OperationCanceledException) { /* log a jedeme dál */ }
        }
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine($"správně: skončil po {sw.ElapsedMilliseconds} ms (filtr `when` pustil OCE ven)");
    }
}

// 5) CPU práce bez await zrušit nejde — musí se sama ptát (≈ select { case <-ctx.Done(): })
Console.WriteLine("\n== 5) CPU smyčka + ThrowIfCancellationRequested");
using (var cts = new CancellationTokenSource(20))
{
    sw.Restart();
    long i = 0;
    try
    {
        await Task.Run(() =>
        {
            while (true)
            {
                if (++i % 100_000 == 0) cts.Token.ThrowIfCancellationRequested();
            }
        }, cts.Token);
    }
    catch (OperationCanceledException e)
    {
        Console.WriteLine($"{sw.ElapsedMilliseconds,3} ms  {e.GetType().Name} po {i:N0} iteracích");
    }
}

// 6) Sync-over-async: .Wait() drží vlákno z poolu po celou dobu čekání.
//    Malý pool (jako pod zátěží) → requesty čekají na volné vlákno, ne na I/O.
Console.WriteLine("\n== 6) 32 × čekání 50 ms: await vs .Wait() na malém poolu");
ThreadPool.GetMinThreads(out var minWorkers, out var minIo);
ThreadPool.SetMinThreads(4, minIo);
sw.Restart();
await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(async () => await Task.Delay(50))));
Console.WriteLine($"await:  {sw.ElapsedMilliseconds,4} ms");
sw.Restart();
await Task.WhenAll(Enumerable.Range(0, 32).Select(_ => Task.Run(() => Task.Delay(50).Wait())));
Console.WriteLine($".Wait(): {sw.ElapsedMilliseconds,4} ms  ← thread pool starvation");
ThreadPool.SetMinThreads(minWorkers, minIo);

async Task<string> Download(string name, int ms, CancellationToken ct)
{
    log.Enqueue($"start {name}");
    try
    {
        await Task.Delay(ms, ct);             // token jde až do I/O — jinak zrušení nic nezastaví
        log.Enqueue($"done {name}");
        return name;
    }
    catch (OperationCanceledException)
    {
        log.Enqueue($"cancelled {name}");
        throw;
    }
}

async Task<string> Classify(CancellationToken requestToken, int timeoutMs)
{
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(requestToken);
    cts.CancelAfter(timeoutMs);
    try
    {
        return await Download("c", 200, cts.Token);
    }
    catch (OperationCanceledException) when (!requestToken.IsCancellationRequested)
    {
        return "timeout → 504 / TimeoutException";            // zrušil to NÁŠ timeout
    }
    catch (OperationCanceledException)
    {
        return "zrušeno volajícím → propusť OCE dál";          // tady jen pro výpis
    }
}

// Výstup (časy a počty z jednoho běhu):
//
// == 1) CancelAfter + token předaný dolů
//  32 ms  TaskCanceledException, náš token: True
//        log: start a, cancelled a
//
// == 2) WaitAsync bez tokenu dolů 🧨
//  22 ms  TimeoutException: The operation has timed out.
// 104 ms  log: start b, done b   ← request doběhl, nikdo ho nechce
//
// == 3) linked token: timeout vs zrušení volajícím
// timeout:     timeout → 504 / TimeoutException
// klient pryč: zrušeno volajícím → propusť OCE dál
//
// == 4) catch (Exception) spolkne zrušení
// špatně: cyklus jel 100 ms a udělal 17,596 kol — zrušený Delay hází hned, točí se naprázdno
// správně: skončil po 26 ms (filtr `when` pustil OCE ven)
//
// == 5) CPU smyčka + ThrowIfCancellationRequested
//  22 ms  OperationCanceledException po 6,700,000 iteracích
//
// == 6) 32 × čekání 50 ms: await vs .Wait() na malém poolu
// await:    53 ms
// .Wait(): 1015 ms  ← thread pool starvation
