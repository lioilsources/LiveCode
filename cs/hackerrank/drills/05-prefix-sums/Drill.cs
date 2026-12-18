// DRILL 05 — prefix sums
//
// Napiš:
//
//   public sealed class Prefix
//   {
//       public Prefix(IReadOnlyList<int> nums)        // O(n) předpočet
//       public long Sum(int left, int right)          // součet nums[left..right] včetně, O(1)
//   }
//
// Indexy jsou 0-based, left <= right, oba v rozsahu. Dotazů bude 5·10^4 nad
// polem o 2·10^5 prvcích, takže Sum nesmí iterovat (ani přes LINQ).
//
// Sval: `long[] pre = new long[nums.Count + 1]`, pre[i] = součet prvních i
// čísel, `pre[i + 1] = pre[i] + nums[i]`, Sum = `pre[right + 1] - pre[left]`.
// Ta +1 je celé kouzlo — pak nemusíš řešit left == 0.
// (Primary constructor `sealed class Prefix(IReadOnlyList<int> nums)` jde taky,
// pole pak inicializuješ v deklaraci.)
//
// 🧨 `int[] pre` přeteče: 3 × int.MaxValue se do int nevejde a C# to tiše
// zabalí do záporného čísla. Prefixy vždy long.
// 🧨 Bez té +1 napíšeš pre[left - 1] a pro left == 0 dostaneš
// IndexOutOfRangeException (Go panic; Python by tiše vrátil poslední prvek).
//
//   dotnet test hackerrank/drills/05-prefix-sums
