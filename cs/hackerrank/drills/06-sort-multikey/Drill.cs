// DRILL 06 — řazení podle víc klíčů (≈ sort.Slice se dvěma klíči)
//
// Napiš:
//
//   public sealed record Player(string Name, int Score);
//
//   public static class Ranking
//   {
//       public static List<Player> Rank(IReadOnlyList<Player> players)
//   }
//
// Vrať NOVÝ list seřazený podle Score sestupně; při stejném Score podle Name
// vzestupně ORDINÁLNĚ (podle kódů znaků jako Go `<` na stringu: "Zed" < "abe").
// Vstupní list zůstane nezměněný.
//
// Sval (dvě cesty, umět obě):
//   LINQ:  `players.OrderByDescending(p => p.Score).ThenBy(p => p.Name, StringComparer.Ordinal).ToList()`
//   Sort:  `var res = players.ToList();` (kopie!) a
//          `res.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : string.CompareOrdinal(a.Name, b.Name));`
//
// 🧨 `ThenBy(p => p.Name)` bez comparera a `string.Compare`/`CompareTo` řadí
// podle KULTURY: "abe" < "Zed", "é" < "f". Ordinal je `StringComparer.Ordinal`
// / `string.CompareOrdinal`.
// 🧨 Comparison `(a, b) => b.Score - a.Score` přeteče pro skóre blízko
// int.MinValue/MaxValue a řazení je pak nesmysl. Vždy `CompareTo`.
// 🧨 `List<T>.Sort` řadí na místě (a je nestabilní); na vstupním listu by
// přeházel data volajícímu.
//
//   dotnet test hackerrank/drills/06-sort-multikey
