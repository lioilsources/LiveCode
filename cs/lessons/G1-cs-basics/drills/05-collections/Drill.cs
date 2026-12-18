// DRILL 05 — kolekce: Dictionary bez KeyNotFoundException, HashSet, List (≈ map, map[T]struct{}, slice)
//
// Napiš (bez LINQ, ať máš v prstech smyčku a slovník; LINQ přijde v G2):
//
//   public static class Inventory
//   {
//       public static int StockOf(IReadOnlyDictionary<string, int> stock, string sku)
//           počet kusů; neznámé sku → 0 (žádná výjimka)
//       public static Dictionary<string, int> CountWords(IEnumerable<string> words)
//           počet výskytů; velikost písmen se ignoruje ("Go" a "go" je totéž slovo),
//           klíčem zůstane první viděný tvar; i výsledný slovník hledá bez ohledu na velikost
//       public static List<string> Unique(IEnumerable<string> items)
//           bez duplicit, v pořadí prvního výskytu
//       public static Dictionary<string, List<string>> GroupByDomain(IEnumerable<string> emails)
//           doména (za '@', malými písmeny) → e-maily v pořadí vstupu
//       public static List<int> Merge(IReadOnlyList<int> a, IReadOnlyList<int> b)
//           nový list: prvky a, pak prvky b; vstupy se nemění. Jeden řádek.
//   }
//
// Sval: `GetValueOrDefault`, `TryGetValue(k, out var v)`, `new Dictionary<…>(StringComparer.OrdinalIgnoreCase)`,
//       `HashSet.Add` vrací bool, `[.. a, .. b]`.
//
//   dotnet test lessons/G1-cs-basics/drills/05-collections
