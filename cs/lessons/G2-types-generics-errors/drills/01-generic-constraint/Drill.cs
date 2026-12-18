// DRILL 01 — generické metody s constraints (≈ Go [T cmp.Ordered], [K comparable])
//
// Napiš:
//
//   public static class Generic
//   {
//       public static T Max<T>(IEnumerable<T> items) where T : IComparable<T>
//       public static Dictionary<TKey, List<T>> GroupInto<T, TKey>(
//           IEnumerable<T> items, Func<T, TKey> key) where TKey : notnull
//       public static List<T> Fill<T>(int count) where T : class, new()
//   }
//
//  - Max: největší prvek podle CompareTo; při shodě vrať PRVNÍ; prázdný vstup
//    → InvalidOperationException; vstup projdi jen jednou (může být líný)
//  - GroupInto: klíče v pořadí prvního výskytu, prvky ve skupině v pořadí vstupu
//  - Fill: `count` RŮZNÝCH instancí vytvořených přes `new T()`;
//    záporný count → ArgumentOutOfRangeException
//
// Sval: `where T : IComparable<T>`, `where TKey : notnull`, `where T : class, new()`,
// `using var e = items.GetEnumerator()`, `TryGetValue` + založení skupiny.
//
//   dotnet test lessons/G2-types-generics-errors/drills/01-generic-constraint
