// Example 01 — Task je HOT: běží od zavolání, ne od await; continuation na jiném vlákně
//              z thread poolu; sekvenčně vs WhenAll; zapomenutý await
//
//   dotnet run lessons/G3-async-runtime/examples/01-task-is-hot.cs

using System.Diagnostics;

var startThread = Environment.CurrentManagedThreadId;   // hlavní vlákno programu
var startIsPool = Thread.CurrentThread.IsThreadPoolThread;

// 1) Async metoda běží SYNCHRONNĚ až do prvního await, který opravdu čeká.
//    Teprve tam vrátí volajícímu nehotový Task. (Python: nic neběží; Go: `go f()` naplánuje.)
Console.WriteLine("== 1) co to vypíše");
var a = Child("A");                         // A1 se vypíše HNED, ještě před M1
Console.WriteLine("M1");
await a;
Console.WriteLine("M2");

// 2) Po await pokračuje kód na libovolném vlákně z thread poolu (konzole ani ASP.NET Core
//    nemají SynchronizationContext). Žádný event loop, žádné „jedno vlákno".
Console.WriteLine("\n== 2) continuation na thread poolu");
Console.WriteLine($"start programu: thread {startThread}, pool={startIsPool}");
await Task.Delay(10);
Console.WriteLine($"po await:       thread {Environment.CurrentManagedThreadId}, pool={Thread.CurrentThread.IsThreadPoolThread}");

// 3) Sekvenčně vs souběžně. Pozor na bod (c): v C# stačí Task vytvořit — už běží.
Console.WriteLine("\n== 3) sekvenčně vs souběžně (3 × 50 ms)");
var sw = Stopwatch.StartNew();
var seq = new List<string>();
foreach (var id in new[] { 1, 2, 3 })
    seq.Add(await GetUser(id));             // (a) await ve smyčce = jeden po druhém
Console.WriteLine($"(a) await ve smyčce:      {sw.ElapsedMilliseconds,3} ms  [{string.Join(", ", seq)}]");

sw.Restart();
var all = await Task.WhenAll(new[] { 1, 2, 3 }.Select(GetUser));   // (b) všechny naráz
Console.WriteLine($"(b) Task.WhenAll:         {sw.ElapsedMilliseconds,3} ms  [{string.Join(", ", all)}]");

sw.Restart();
var t1 = GetUser(1);                        // (c) oba už běží…
var t2 = GetUser(2);
var u1 = await t1;                          //     …takže dva await za sebou NEJSOU sekvenční
var u2 = await t2;                          //     (v Pythonu by byly — korutina je líná)
Console.WriteLine($"(c) dva Tasky, pak await: {sw.ElapsedMilliseconds,3} ms  [{u1}, {u2}]");

// 4) Zapomenutý await: práce běží dál „někde vzadu" a výjimka se ztratí.
//    Kompilátor varuje CS4014 — v reálném kódu ho ber jako chybu.
Console.WriteLine("\n== 4) zapomenutý await");
#pragma warning disable CS4014 // záměrně: ukázka, co se stane bez await
Save("order-1");
#pragma warning restore CS4014
Console.WriteLine("main: pokračuju, Save ještě běží");
await Task.Delay(50);
Console.WriteLine("main: výjimka ze Save nikam nedoletěla");

// 5) Lazy práce v C# = delegát Func<Task<T>>. Proto pool / retry berou funkci, ne Task.
Console.WriteLine("\n== 5) Func<Task> je „korutina“ — dokud ji nezavoláš, neběží");
Func<Task<string>> lazy = () => GetUser(9);
Console.WriteLine("lazy vytvořen, nic neběží");
Console.WriteLine($"zavoláno: {await lazy()}");

static async Task<string> Child(string name)
{
    Console.WriteLine($"{name}1");
    await Task.Yield();                     // skutečné přerušení: zbytek jde do fronty thread poolu
    Console.WriteLine($"{name}2");
    return name;
}

static async Task<string> GetUser(int id)
{
    await Task.Delay(50);
    return $"user-{id}";
}

static async Task Save(string order)
{
    await Task.Delay(10);
    Console.WriteLine($"Save: {order} padá…");
    throw new InvalidOperationException("db down");
}

// Výstup (časy a čísla vláken z jednoho běhu):
//
// == 1) co to vypíše
// A1
// M1
// A2
// M2
//
// == 2) continuation na thread poolu
// start programu: thread 1, pool=False
// po await:       thread 4, pool=True
//
// == 3) sekvenčně vs souběžně (3 × 50 ms)
// (a) await ve smyčce:      156 ms  [user-1, user-2, user-3]
// (b) Task.WhenAll:          51 ms  [user-1, user-2, user-3]
// (c) dva Tasky, pak await:  50 ms  [user-1, user-2]
//
// == 4) zapomenutý await
// main: pokračuju, Save ještě běží
// Save: order-1 padá…
// main: výjimka ze Save nikam nedoletěla
//
// == 5) Func<Task> je „korutina“ — dokud ji nezavoláš, neběží
// lazy vytvořen, nic neběží
// zavoláno: user-9
