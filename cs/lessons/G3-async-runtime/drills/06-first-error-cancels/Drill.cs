// DRILL 06 — první chyba zruší sourozence: linked CancellationTokenSource + WhenAll (≈ errgroup.WithContext)
//
// Napiš:
//
//   public static class Group
//   {
//       public static Task<T[]> RunAll<T>(
//           IReadOnlyList<Func<CancellationToken, Task<T>>> fns, CancellationToken ct = default)
//   }
//
//  - spusť všechny `fns` souběžně, vrať výsledky v pořadí vstupu
//  - první chyba ZRUŠÍ ostatní (jejich token) a POČKÁ, až po sobě uklidí
//  - ven vyletí ta původní výjimka — ne AggregateException, ne OperationCanceledException sourozenců
//  - zrušení volajícím (`ct`) zruší všechny a vyletí OperationCanceledException
//
// Sval: `using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);`
//       vnitřní `async Task<T> One(fn)`: `try { return await fn(cts.Token); } catch { cts.Cancel(); throw; }`
//       `return await Task.WhenAll(fns.Select(One));`
// Proč to vyhodí původní chybu: zrušené Tasky jsou Canceled, ne Faulted, a WhenAll pak
// nese jen výjimky Faulted Tasků — await vyhodí první z nich.
//
//   dotnet test lessons/G3-async-runtime/drills/06-first-error-cancels
