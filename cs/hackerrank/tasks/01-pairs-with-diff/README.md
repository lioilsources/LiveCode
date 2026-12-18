# Task 01 — Pairs with difference k

**Časový limit: 15 minut** · HackerRank *Easy* · vzor: hash set ·
[Go verze](../../../../hackerrank/tasks/01-pairs-with-diff/README.md) ·
[Python verze](../../../../py/hackerrank/tasks/01-pairs-with-diff/README.md)

## Zadání (ve stylu HackerRanku)

You are given an array of `n` **distinct** integers and a positive integer `k`.
Count the number of pairs `(a, b)` of elements from the array such that `a - b = k`.

Complete the function

```csharp
public static int countPairs(List<int> arr, int k)
```

### Constraints

- `2 ≤ n ≤ 10^5`
- `-2^31 ≤ arr[i] ≤ 2^31 - 1`, all values distinct
- `1 ≤ k ≤ 2^31 - 1`

### Sample Input

```
5 2
1 5 3 4 2
```

### Sample Output

```
3
```

### Explanation

Pairs with difference 2: `(3, 1)`, `(4, 2)`, `(5, 3)`.

## Na co si dát pozor

- `n ≤ 10^5` → `O(n²)` je 10^10 operací. Cíl je `O(n)`.
- 🧨 `arr.Contains(x + k)` na **listu** je lineární hledání. Je vektorizované
  (SIMD), takže na malém vstupu vypadá rychle: na `n = 1,5·10^5` jen 1,2 s.
  Test má `4·10^5` (kvadraticky ~7× víc práce, odhadem 8 s) a limit 2 s.
  `var seen = new HashSet<long>(...)` a `seen.Contains(...)` je `O(1)`.
- 🧨 **Přetečení.** Hodnoty jdou až k hranici `int`. `x + k` se počítá v `int`
  a tiše přeteče: `int.MaxValue + 1 == int.MinValue`. Když je `int.MinValue`
  v poli, započítáš falešnou dvojici. Stejná past jako v Go: přetypuj na
  `long` **před** sčítáním (`(long)x + k`). `long y = x + k;` nepomůže, sčítá
  se pořád v `int`.
- Každou dvojici počítej jednou: pro každé `x` se ptej jen na `x + k`, ne i na `x - k`.
- LINQ verze `arr.Count(x => seen.Contains((long)x + k))` je v pořádku — je
  `O(n)`, jen o něco pomalejší než `foreach`.

```bash
dotnet test hackerrank/tasks/01-pairs-with-diff            # tvoje řešení
dotnet test hackerrank/tasks/01-pairs-with-diff/solution   # vzorové řešení
```
