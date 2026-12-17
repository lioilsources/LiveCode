# Drills — algoritmické vzory do prstů (Python)

> Stejných osm drillů jako v [Go verzi](../../../hackerrank/drills/README.md),
> stejná metodika: **na psaní, ne na pochopení**. Každý drill je jeden vzor
> z [`PY_ALGO_CHEATSHEET.md`](../../cheatsheet/PY_ALGO_CHEATSHEET.md), píše se
> z prázdné stránky a má test. Cíl: na HackerRanku neztrácet minuty nad tím,
> jestli se fronta jmenuje `deque` a jak se píše klíč do `sorted`.

## Jak drilovat

1. Otevři `drill.py` — je **prázdný** (jen zadání v komentáři). Napiš řešení
   **bez koukání** do cheatsheetu.
2. `uv run pytest hackerrank/drills/0N-…` — dokud tam funkce není, pytest hlásí
   `ImportError: cannot import name …`. To je záměr, obdoba hlášky kompilátoru v Go.
3. Zelená → další drill.
4. Po všech osmi **smaž obsah a projeď je znovu**. Třetí kolo se stopkami:
   cíl je každý drill do 3 minut, BFS do 5.

```bash
cd py
uv run pytest hackerrank/drills/01-read-ints     # jeden
uv run pytest hackerrank/drills                  # všechny
```

Testy na velkém vstupu mají limit 2 s; správné řešení v nich běží milisekundy,
typické špatné desítky vteřin. Když test „visí", zmáčkni Ctrl+C — to je timeout.

Hinty piš starým stylem (`from typing import List, Optional, Tuple`), ať ti
stejný kód projde i na starším Pythonu na HackerRanku.

## Pořadí

| # | Drill | Sval | Go obdoba | Cíl |
|---|-------|------|-----------|-----|
| 01 | `01-read-ints` | `stream.read().split()` + `map(int, …)` | `bufio.Scanner` + `ScanWords` + `Atoi` | 3 min |
| 02 | `02-count-freq` | `Counter` + `min(cnt, key=lambda v: (-cnt[v], v))` | `map[int]int` jako čítač, tie-break | 3 min |
| 03 | `03-two-pointers` | `i`, `j`, `while i < j`; vrací `Optional[Tuple[int, int]]` | totéž; `(i, j, ok)` | 3 min |
| 04 | `04-sliding-window` | `cur += a[i] - a[i - k]` | totéž; `(sum, ok)` | 3 min |
| 05 | `05-prefix-sums` | `pre[i + 1] = pre[i] + v`, dotaz `pre[r + 1] - pre[l]` | totéž | 3 min |
| 06 | `06-sort-multikey` | `sorted(xs, key=lambda p: (-p.score, p.name))` | `sort.Slice` se dvěma klíči + kopie | 4 min |
| 07 | `07-stack` | `append` / `pop()` / `stack[-1]`, `return not stack` | push/peek/pop na slice | 3 min |
| 08 | `08-bfs-grid` | `deque` + `popleft`, 4 směry, hranice, `dist` | fronta jako slice, `queue[1:]` | 5 min |

## 8 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```python
# 1) vstup: všechno naráz, tokeny; `next(it)` místo Go `next()`
it = iter(stream.read().split())
n = int(next(it))
nums = [int(next(it)) for _ in range(n)]

# 2) čítač + vítěz s tie-breakem
cnt = Counter(nums)
best = min(cnt, key=lambda v: (-cnt[v], v))

# 3) two pointers
i, j = 0, len(a) - 1
while i < j:
    s = a[i] + a[j]
    if s == target: return i, j
    if s < target: i += 1
    else: j -= 1

# 4) okno pevné šířky
cur = best = sum(a[:k])
for i in range(k, len(a)):
    cur += a[i] - a[i - k]
    best = max(best, cur)

# 5) prefix sums
pre = [0] * (len(a) + 1)
for i, v in enumerate(a): pre[i + 1] = pre[i] + v
total = pre[r + 1] - pre[l]

# 6) řazení se dvěma klíči, nový list
ranked = sorted(players, key=lambda p: (-p.score, p.name))

# 7) zásobník
if not stack or stack.pop() != pairs[ch]: return False

# 8) BFS
dist = [[-1] * cols for _ in range(rows)]
queue = deque([(sr, sc)]); dist[sr][sc] = 0
while queue:
    r, c = queue.popleft()
    for dr, dc in ((-1, 0), (1, 0), (0, -1), (0, 1)):
        nr, nc = r + dr, c + dc
        if 0 <= nr < rows and 0 <= nc < cols and grid[nr][nc] != "#" and dist[nr][nc] == -1:
            dist[nr][nc] = dist[r][c] + 1
            queue.append((nr, nc))
```

## Čtyři věci, které Go drilly neměly

- **`None` místo `ok`.** Go vrací `(i, j, ok)`, Python `Optional[...]`. Volající
  testuje `is None` — součet `0` je taky falsy (drill 04).
- **Záporný index nespadne.** `pre[-1]` a `grid[-1]` jsou platné a tiše vrátí
  poslední prvek (drilly 05 a 08).
- **`sorted` vs `sort`.** `sorted(xs)` vrací nový list, `xs.sort()` řadí na
  místě a vrací `None` (drill 06).
- **O(n) schované v jednom řádku.** `x in list`, `list.pop(0)`, `nums.count(x)`,
  `sum(a[i:i + k])`, `s.replace(...)` v cyklu — každé vypadá jako jedna operace
  (drilly 01–04, 07).
