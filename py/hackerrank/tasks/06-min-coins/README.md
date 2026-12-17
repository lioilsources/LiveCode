# Task 06 — Minimum number of coins

**Časový limit: 20 minut** · HackerRank *Medium* · vzor: 1D dynamické programování ·
[Go verze](../../../../hackerrank/tasks/06-min-coins/README.md)

## Zadání

You are given coin denominations `coins` and a target `amount`. Return the
**minimum number of coins** needed to make exactly `amount`. You have an
unlimited supply of each coin. If it is impossible, return `-1`.

```python
def min_coins(coins: List[int], amount: int) -> int
```

### Constraints

- `1 ≤ len(coins) ≤ 50`, `1 ≤ coins[i] ≤ 10^4`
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
- `dp[x]` = min. počet mincí na částku `x`. `dp[0] = 0`, ostatní „nekonečno".
  `dp[x] = min(dp[x-c] + 1)` přes mince `c ≤ x`. Odpověď `dp[amount]`, nebo `-1`.
- Složitost `O(amount × len(coins))` = 5·10^6 kroků. V Go nic; v Pythonu 0,25 s
  (naměřeno na vzorovém řešení). Pořád v pohodě, o řád víc už ne.
- „Nekonečno": v Go hrozí, že `inf + 1` přeteče. V Pythonu ne — ale
  `float("inf")` ti z výsledku udělá float a vypíšeš `3.0`. Vezmi
  `inf = amount + 1` (víc než `amount` mincí nikdy nepotřebuješ) a zůstaň v intech.
- 🧨 Rekurze shora s `@lru_cache` má správnou složitost, jenže hloubka zanoření
  je až `amount / nejmenší mince`. Limit je 1000 → `RecursionError`. Piš tabulku zdola.
- Když test běží donekonečna, máš rekurzi **bez** cache (exponenciální). Ctrl+C.

```bash
uv run pytest hackerrank/tasks/06-min-coins            # tvoje řešení
uv run pytest hackerrank/tasks/06-min-coins/solution   # vzorové řešení
```
