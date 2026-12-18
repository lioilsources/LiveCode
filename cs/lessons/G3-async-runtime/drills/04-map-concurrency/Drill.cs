// DRILL 04 — MapWithConcurrency: worker pool s limitem (≈ errgroup.SetLimit)
//
// Napiš:
//
//   public static class Pool
//   {
//       public static Task<TOut[]> MapWithConcurrency<TIn, TOut>(
//           IReadOnlyList<TIn> items, int limit,
//           Func<TIn, CancellationToken, Task<TOut>> fn,
//           CancellationToken ct = default)
//   }
//
//  - nikdy víc než `limit` souběžně běžících fn
//  - limit VYUŽIJ (ne dávky po `limit` — jakmile jedna doběhne, startuje další)
//  - výsledky v pořadí vstupu; chyba ve fn → vyletí ven
//  - `ct` předej do fn i do čekání na slot: po zrušení už žádná další fn nestartuje
//
// Sval: `using var sem = new SemaphoreSlim(limit);`, vnitřní `async Task<TOut> One(TIn item)`:
//       `await sem.WaitAsync(ct);`
//       `try { ct.ThrowIfCancellationRequested(); return await fn(item, ct); } finally { sem.Release(); }`,
//       `return await Task.WhenAll(items.Select(One));`
// 🧨 `items.Select(x => fn(x, ct))` a semafor až kolem await je pozdě — Task je hot, už běží.
// 🧨 `WaitAsync(ct)` sám nestačí: zrušený worker v `finally` uvolní slot dřív, než se zruší
//    čekající, a ten slot vyhraje — proto ještě `ThrowIfCancellationRequested()` po získání slotu.
// (Jde to i přes `Parallel.ForEachAsync` s `MaxDegreeOfParallelism` a zápisem do pole přes index.)
//
//   dotnet test lessons/G3-async-runtime/drills/04-map-concurrency
