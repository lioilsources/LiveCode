// DRILL 02 — WhenAllSettled: sesbírej úspěchy i chyby (≈ WaitGroup + slice chyb, Promise.allSettled)
//
// Napiš:
//
//   public static class Settled
//   {
//       public static Task<(List<T> Values, List<string> Errors)> WhenAllSettled<T>(IEnumerable<Task<T>> tasks)
//   }
//
//  - všechny Tasky běží SOUČASNĚ — i když `tasks` je líný `Select` (vyčísli ho jednou, hned)
//  - Values = hodnoty úspěšných v pořadí vstupu
//  - Errors = chyby neúspěšných v pořadí vstupu, formát $"{e.GetType().Name}: {e.Message}"
//    — skutečný typ výjimky, ne AggregateException
//  - nikdy nevyhodí: chyba jedné položky není chyba celku
//
// Sval: `var all = tasks.ToList();` a pak
//       `foreach (var t in all) { try { values.Add(await t); } catch (Exception e) { errors.Add(…); } }`.
// Tasky jsou hot, takže await jeden po druhém je pořád souběžné — pokud už všechny existují.
//
//   dotnet test lessons/G3-async-runtime/drills/02-whenall-settled
