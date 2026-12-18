// DRILL 04 — sliding window pevné šířky
//
// Napiš:
//
//   public static class Window
//   {
//       public static long? MaxWindowSum(IReadOnlyList<int> nums, int k)
//   }
//
// Vrať největší součet k po sobě jdoucích prvků. Když k <= 0 nebo
// k > nums.Count, vrať null (v Go to bylo `(0, false)`). Součet se do int
// nevejde (prvky jsou až int.MaxValue), proto long.
//
// Musí být O(n): první okno sečti, další okna posouvej — jeden prvek přibude,
// jeden ubude. Žádné přepočítávání okna od nuly.
//
// Sval: `long cur = 0; for (i < k) cur += nums[i]; long best = cur;` a pak
// `for (int i = k; i < nums.Count; i++) { cur += nums[i] - nums[i - k]; ... }`.
//
// 🧨 `nums[i] - nums[i - k]` se počítá v int a přeteče (MaxValue - MinValue).
// Piš `cur += nums[i]; cur -= nums[i - k];` — každé sčítání je pak long + int.
// 🧨 `nums.Skip(i).Take(k).Sum()` je O(n·k) a `Sum()` nad int navíc hodí
// OverflowException (LINQ Sum je checked, na rozdíl od `+`).
// 🧨 best nezačínej na 0 — pole může být celé záporné.
//
//   dotnet test hackerrank/drills/04-sliding-window
