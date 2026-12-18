// Example 05 — System.Threading.Channels ≈ Go channel: bounded = backpressure, Complete = close(ch),
//              ReadAllAsync = for range ch; worker pool N čtenářů; chyba producenta přes Complete(ex)
//
//   dotnet run lessons/G3-async-runtime/examples/05-channels.cs

using System.Diagnostics;
using System.Threading.Channels;

var sw = Stopwatch.StartNew();
string T() => $"{sw.ElapsedMilliseconds,3} ms";

// 1) Bounded channel s kapacitou 2: producent čeká, dokud pomalý konzument neuvolní místo
Console.WriteLine("== 1) backpressure: kapacita 2, konzument 20 ms / položka");
var ch = Channel.CreateBounded<int>(new BoundedChannelOptions(2)
{
    FullMode = BoundedChannelFullMode.Wait,   // výchozí: WriteAsync čeká (≈ send do plného bufferu)
    SingleReader = true,                      // jen optimalizační nápověda
});

var producer = Task.Run(async () =>
{
    for (var i = 1; i <= 5; i++)
    {
        await ch.Writer.WriteAsync(i);        // ≈ ch <- i
        Console.WriteLine($"{T()}  zapsáno {i}");
    }
    ch.Writer.Complete();                     // ≈ close(ch) — bez toho čtenář visí navždy
});

await foreach (var item in ch.Reader.ReadAllAsync())   // ≈ for item := range ch
{
    await Task.Delay(20);
    Console.WriteLine($"{T()}  zpracováno {item}");
}
await producer;

// 2) Worker pool: N čtenářů nad jedním channelem (≈ N goroutin nad jobs)
Console.WriteLine("\n== 2) 3 workeři nad channelem, 9 jobů");
sw.Restart();
var jobs = Channel.CreateBounded<int>(10);
var results = Channel.CreateUnbounded<string>();

var workers = Enumerable.Range(1, 3).Select(w => Task.Run(async () =>
{
    await foreach (var job in jobs.Reader.ReadAllAsync())
    {
        await Task.Delay(10);
        await results.Writer.WriteAsync($"w{w}:job{job}");
    }
})).ToArray();

for (var i = 1; i <= 9; i++) await jobs.Writer.WriteAsync(i);
jobs.Writer.Complete();                       // workeři dočtou, co zbylo, a skončí

await Task.WhenAll(workers);                  // ≈ wg.Wait()
results.Writer.Complete();                    // ≈ close(results) až po wg.Wait()
var collected = new List<string>();
await foreach (var r in results.Reader.ReadAllAsync()) collected.Add(r);
Console.WriteLine($"{T()}  {collected.Count} výsledků, např. {string.Join(", ", collected.Order().Take(3))} …");

// 3) Chyba producenta: Complete(ex) → čtenáři ji dostanou na konci čtení
Console.WriteLine("\n== 3) Complete(exception)");
var failing = Channel.CreateUnbounded<int>();
await failing.Writer.WriteAsync(1);
failing.Writer.Complete(new InvalidOperationException("upstream died"));
try
{
    await foreach (var item in failing.Reader.ReadAllAsync())
        Console.WriteLine($"čtu {item}");
}
catch (Exception e)
{
    Console.WriteLine($"čtenář dostal {e.GetType().Name}: {e.Message}");
}

// 4) TryWrite na plném channelu: neblokuje, vrátí false (≈ select s default)
Console.WriteLine("\n== 4) TryWrite / TryRead");
var small = Channel.CreateBounded<int>(1);
Console.WriteLine($"TryWrite(1) = {small.Writer.TryWrite(1)}, TryWrite(2) = {small.Writer.TryWrite(2)}");
Console.WriteLine($"TryRead → {small.Reader.TryRead(out var x)} ({x}), TryRead → {small.Reader.TryRead(out _)}");

// Výstup (časy z jednoho běhu; „zapsáno 3" hned, protože 1 už si vzal konzument a 2, 3 leží v bufferu):
//
// == 1) backpressure: kapacita 2, konzument 20 ms / položka
//   7 ms  zapsáno 1
//   7 ms  zapsáno 2
//   7 ms  zapsáno 3
//  29 ms  zpracováno 1
//  29 ms  zapsáno 4
//  51 ms  zpracováno 2
//  51 ms  zapsáno 5
//  73 ms  zpracováno 3
//  95 ms  zpracováno 4
// 117 ms  zpracováno 5
//
// == 2) 3 workeři nad channelem, 9 jobů
//  37 ms  9 výsledků, např. w1:job3, w1:job4, w1:job9 …
//
// == 3) Complete(exception)
// čtu 1
// čtenář dostal InvalidOperationException: upstream died
//
// == 4) TryWrite / TryRead
// TryWrite(1) = True, TryWrite(2) = False
// TryRead → True (1), TryRead → False
