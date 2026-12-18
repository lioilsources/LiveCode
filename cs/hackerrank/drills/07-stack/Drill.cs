// DRILL 07 — zásobník (Stack<char>)
//
// Napiš:
//
//   public static class Brackets
//   {
//       public static bool Balanced(string s)
//   }
//
// s obsahuje jen znaky ()[]{}. Vrať true, když jsou závorky správně
// uzávorkované a vnořené: "([]{})" ano, "([)]" ne, "((" ne, ")" ne, "" ano.
//
// Sval: `var stack = new Stack<char>();` push = `Push(ch)`, peek = `Peek()`,
// pop přes `TryPop(out var top)` — prázdný stack pak nehází. Zavírací → otevírací
// jako switch expression: `char open = ch switch { ')' => '(', ']' => '[', _ => '{' };`
// Na konci `return stack.Count == 0;`.
//
// 🧨 `Pop()` na prázdném stacku hodí InvalidOperationException (≈ Go panic).
// 🧨 Trik `while (s.Contains("()")) s = s.Replace("()", "")` je O(n²) — test má
// vnoření do hloubky 10^5. Rekurze tam shodí celý proces na „Stack overflow."
// (nejde chytit try/catch).
//
//   dotnet test hackerrank/drills/07-stack
