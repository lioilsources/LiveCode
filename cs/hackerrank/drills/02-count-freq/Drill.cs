// DRILL 02 — Dictionary jako čítač (≈ map[int]int)
//
// Napiš:
//
//   public static class Freq
//   {
//       public static int MostFrequent(IReadOnlyList<int> nums)
//   }
//
// Vrať hodnotu, která se v nums vyskytuje nejčastěji. Při shodě četností
// vrať NEJMENŠÍ takovou hodnotu. nums je neprázdné.
//
// Sval: `var cnt = new Dictionary<int, int>();` a v cyklu
// `cnt[x] = cnt.GetValueOrDefault(x) + 1;` (nebo jedním lookupem
// `CollectionsMarshal.GetValueRefOrAddDefault(cnt, x, out _)++;`).
// Vítěz jedním průchodem přes `foreach (var (v, c) in cnt)`:
// `if (c > bestCount || (c == bestCount && v < best))`.
//
// 🧨 `cnt[x]++` na chybějícím klíči hodí KeyNotFoundException (Go mapa vrátí 0).
// 🧨 `nums.GroupBy(x => x).OrderByDescending(g => g.Count()).First().Key`
// tie-break NEDĚLÁ: při shodě vyhraje hodnota, která byla v nums dřív
// (GroupBy drží pořadí prvního výskytu, OrderBy je stabilní). Projde sample,
// spadne skrytý test. Dopiš `.ThenBy(g => g.Key)`.
// 🧨 `nums.Count(y => y == x)` v cyklu je O(n) na každé volání, dohromady O(n²).
//
//   dotnet test hackerrank/drills/02-count-freq
