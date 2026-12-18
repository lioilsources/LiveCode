// DRILL 03 — two pointers na seřazeném poli
//
// Napiš:
//
//   public static class TwoPointers
//   {
//       public static (int I, int J)? PairWithSum(IReadOnlyList<int> sortedNums, int target)
//   }
//
// sortedNums je vzestupně seřazené. Vrať indexy (i, j), i < j, tak, že
// sortedNums[i] + sortedNums[j] == target. Když je řešení víc, vrať to
// s NEJMENŠÍM i. Když neexistuje, vrať null (v Go to bylo `ok == false`).
// Hodnoty jsou libovolné inty, i int.MaxValue.
//
// Musí být O(n) — test to hlídá na 10^5 prvcích bez řešení, kde dva vnořené
// cykly běží přes 10 s.
//
// Sval: i zleva, j zprava, `while (i < j)`, součet počítej v long:
// `long s = (long)sortedNums[i] + sortedNums[j];` a posun podle toho, jestli je
// součet malý nebo velký. Nullable tuple: `return (i, j);` / `return null;`.
//
// 🧨 `int s = a[i] + a[j]` tiše přeteče (int.MaxValue + 1 == int.MinValue) a
// pointer jde špatným směrem. `long s = a[i] + a[j]` taky: sčítá se v int a
// teprve VÝSLEDEK se rozšíří. Přetypuj jeden operand.
//
//   dotnet test hackerrank/drills/03-two-pointers
