# Task 01 — Pairs with difference k

**Časový limit: 15 minut** · HackerRank *Easy* · vzor: hash set ·
[Go verze](../../../../hackerrank/tasks/01-pairs-with-diff/README.md)

## Zadání (ve stylu HackerRanku)

You are given an array of `n` **distinct** integers and a positive integer `k`.
Count the number of pairs `(a, b)` of elements from the array such that `a - b = k`.

Complete the function

```python
def count_pairs(arr: List[int], k: int) -> int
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

- Constraints říkají `n ≤ 10^5` → `O(n²)` je 10^10 operací. V Go timeout,
  v Pythonu minuty. Cíl je `O(n)`.
- 🧨 `x + k in arr` na **listu** je lineární hledání. Vypadá jako jedna operace,
  a celé řešení je s ním `O(n²)`. Nejdřív `seen = set(arr)`, pak `x + k in seen`.
  Naměřeno na `n = 10^5`: 18 s proti 4 ms.
- Hodnoty jdou až k hranici `int32`. V Go tady `x + k` **přeteče** a skrytý test
  na to čeká. Python int nepřetéká — tuhle past řešit nemusíš. Oba testy na
  hranici `int32` v sadě zůstaly a projdou samy.
- Každou dvojici počítej jednou: pro každé `x` se ptej jen na `x + k`, ne i na `x - k`.

```bash
uv run pytest hackerrank/tasks/01-pairs-with-diff            # tvoje řešení
uv run pytest hackerrank/tasks/01-pairs-with-diff/solution   # vzorové řešení
```
