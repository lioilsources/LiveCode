// DRILL 01 — sekvenčně vs souběžně: await ve smyčce vs Task.WhenAll
//
// Napiš (z prázdné stránky, bez koukání jinam):
//
//   public static class Fetcher
//   {
//       public static Task<string[]> FetchSequential(IReadOnlyList<int> ids, Func<int, Task<string>> fetch)
//       public static Task<string[]> FetchParallel(IReadOnlyList<int> ids, Func<int, Task<string>> fetch)
//   }
//
//  - FetchSequential: jeden po druhém (await ve smyčce); po chybě už další id nevolá
//  - FetchParallel: všechny naráz (Task.WhenAll), výsledky v pořadí vstupu, chyba vyletí ven
//
// Sval: `foreach (var id in ids) results.Add(await fetch(id));`
//       vs `await Task.WhenAll(ids.Select(fetch))`.
// Pozor: na rozdíl od Pythonu `ids.Select(fetch).ToList()` už VŠECHNO spustí — Task je hot.
//
//   dotnet test lessons/G3-async-runtime/drills/01-sequential-vs-whenall
