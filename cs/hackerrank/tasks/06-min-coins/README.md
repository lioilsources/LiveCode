# Task 06 — Minimum number of coins

**Časový limit: 20 minut** · HackerRank *Medium* · vzor: 1D dynamické programování ·
[Go verze](../../../../hackerrank/tasks/06-min-coins/README.md)

## Zadání

You are given coin denominations `coins` and a target `amount`. Return the
**minimum number of coins** needed to make exactly `amount`. You have an
unlimited supply of each coin. If it is impossible, return `-1`.

```csharp
public static int minCoins(List<int> coins, int amount)
```

### Constraints

- `1 ≤ coins.Count ≤ 50`, `1 ≤ coins[i] ≤ 10^4`
- `0 ≤ amount ≤ 10^5`

### Sample Input

```
3 11
1 2 5
```

### Sample Output

```
3
```

### Explanation

`11 = 5 + 5 + 1`.

## Na co si dát pozor

- Greedy (největší mince napřed) **nefunguje**: `coins = [1, 3, 4]`, `amount = 6`
  → greedy dá `4+1+1 = 3` mince, správně je `3+3 = 2`.
- `dp[x]` = min. počet mincí na částku `x`. `dp[0] = 0`, ostatní „nekonečno"
  (`Array.Fill(dp, inf)`). `dp[x] = min(dp[x-c] + 1)` přes mince `c ≤ x`.
  Odpověď `dp[amount]`, nebo `-1`.
- Složitost `O(amount × coins.Count)` = 5·10^6 kroků. V C# milisekundy.
- 🧨 **„Nekonečno" = `int.MaxValue`** je nejčastější chyba v C#: `dp[x - c] + 1`
  je pak `int.MinValue` (tiché přetečení) a to je menší než cokoli, takže
  nemožná částka „vyjde" záporným počtem mincí. Vezmi `inf = amount + 1`
  (víc než `amount` mincí nikdy nepotřebuješ), nebo před `+ 1` testuj
  `dp[x - c] != int.MaxValue`. Kdo chce mít jistotu, zabalí výpočet do
  `checked { … }` a přetečení hodí `OverflowException` místo nesmyslu.
- 🧨 **Rekurze shora s memoizací** (`Dictionary<int, int>` jako cache) má
  správnou složitost, jenže hloubka zanoření je až `amount / nejmenší mince`.
  Na `10^5 / 3` to na vlákně thread poolu skončí „Stack overflow." a pádem
  procesu. Piš tabulku zdola.
- Když test běží donekonečna, máš rekurzi **bez** cache (exponenciální). Ctrl+C.

```bash
dotnet test hackerrank/tasks/06-min-coins            # tvoje řešení
dotnet test hackerrank/tasks/06-min-coins/solution   # vzorové řešení
```
