# Drills — algoritmické vzory do prstů (C#)

> Stejných osm drillů jako v [Go verzi](../../../hackerrank/drills/README.md)
> a [Python verzi](../../../py/hackerrank/drills/README.md), stejná metodika:
> **na psaní, ne na pochopení**. Každý drill je jeden vzor
> z [`CS_ALGO_CHEATSHEET.md`](../../cheatsheet/CS_ALGO_CHEATSHEET.md), píše se
> z prázdné stránky a má test. Cíl: na HackerRanku neztrácet minuty nad tím,
> jestli se to jmenuje `Dequeue` nebo `Pop` a kam patří `StringComparer.Ordinal`.

## Jak drilovat

1. Otevři `Drill.cs` — je **prázdný** (jen zadání v komentáři). Napiš řešení
   **bez koukání** do cheatsheetu.
2. `dotnet test hackerrank/drills/0N-…` — dokud tam typ není, kompilace hlásí
   `CS0103: The name 'Input' does not exist` (u drillu 06 `CS0246` pro `Player`).
   To je záměr, stejně jako v Go.
3. Zelená → další drill.
4. Po všech osmi **smaž obsah a projeď je znovu**. Třetí kolo se stopkami:
   cíl je každý drill do 3 minut, BFS do 5.

```bash
cd cs
dotnet test hackerrank/drills/01-read-ints     # jeden
bin/test hackerrank/drills                     # všechny najednou (neřešené ohlásí chybu kompilace)
```

Testy na velkém vstupu mají limit 2 s; správné řešení v nich běží milisekundy,
typické špatné jednotky až desítky vteřin (naměřeno lokálně 5–25 s). Když test „visí", zmáčkni Ctrl+C — to je timeout.

Drilly používají moderní C# (collection expressions `[1, 2]`, `^1`, `is ... or ...`).
Když na HackerRanku zjistíš starší kompilátor, viz tabulka v
[cheatsheetu](../../cheatsheet/CS_ALGO_CHEATSHEET.md).

## Pořadí

| # | Drill | Sval | Go obdoba | Cíl |
|---|-------|------|-----------|-----|
| 01 | `01-read-ints` | `ReadToEnd().Split((char[]?)null, RemoveEmptyEntries)` + `int.Parse(t[k++])` | `bufio.Scanner` + `ScanWords` + `Atoi` | 3 min |
| 02 | `02-count-freq` | `Dictionary` + `GetValueRefOrAddDefault(...)++`, tie-break v `if` | `map[int]int` jako čítač, tie-break | 3 min |
| 03 | `03-two-pointers` | `while (i < j)`, součet v `long`; vrací `(int I, int J)?` | totéž; `(i, j, ok)` | 3 min |
| 04 | `04-sliding-window` | `cur += a[i]; cur -= a[i - k];` v `long`; vrací `long?` | totéž; `(sum, ok)` | 3 min |
| 05 | `05-prefix-sums` | `long[] pre = new long[n + 1]`, dotaz `pre[r + 1] - pre[l]` | totéž | 3 min |
| 06 | `06-sort-multikey` | `OrderByDescending(...).ThenBy(..., StringComparer.Ordinal)` / `Sort` s `CompareTo` | `sort.Slice` se dvěma klíči + kopie | 4 min |
| 07 | `07-stack` | `Stack<char>`, `TryPop`, `switch` expression, `Count == 0` | push/peek/pop na slice | 3 min |
| 08 | `08-bfs-grid` | `Queue<(int, int)>`, `int[,] dist`, 4 směry, hranice | fronta jako slice, `queue[1:]` | 5 min |

## 8 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```csharp
// 1) vstup: všechno naráz, tokeny; index k++ místo Go next()
var t = reader.ReadToEnd().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
int k = 0, n = int.Parse(t[k++]);
var nums = new int[n];
for (int i = 0; i < n; i++) nums[i] = int.Parse(t[k++]);

// 2) čítač + vítěz s tie-breakem
var cnt = new Dictionary<int, int>();
foreach (var x in nums) CollectionsMarshal.GetValueRefOrAddDefault(cnt, x, out _)++;
int best = 0, bestCount = 0;
foreach (var (v, c) in cnt)
    if (c > bestCount || (c == bestCount && v < best)) (best, bestCount) = (v, c);

// 3) two pointers (součet v long!)
int i = 0, j = a.Length - 1;
while (i < j)
{
    long s = (long)a[i] + a[j];
    if (s == target) return (i, j);
    if (s < target) i++; else j--;
}
return null;

// 4) okno pevné šířky
long cur = 0;
for (int i = 0; i < k; i++) cur += a[i];
long best = cur;
for (int i = k; i < a.Length; i++) { cur += a[i]; cur -= a[i - k]; best = Math.Max(best, cur); }

// 5) prefix sums
var pre = new long[a.Length + 1];
for (int i = 0; i < a.Length; i++) pre[i + 1] = pre[i] + a[i];
long total = pre[r + 1] - pre[l];

// 6) řazení se dvěma klíči, nový list
var ranked = players.OrderByDescending(p => p.Score).ThenBy(p => p.Name, StringComparer.Ordinal).ToList();

// 7) zásobník
char open = ch switch { ')' => '(', ']' => '[', _ => '{' };
if (!stack.TryPop(out var top) || top != open) return false;

// 8) BFS
var dist = new int[rows, cols];                       // + vyplnit -1
var queue = new Queue<(int R, int C)>();
queue.Enqueue((sr, sc)); dist[sr, sc] = 0;
(int, int)[] dirs = [(-1, 0), (1, 0), (0, -1), (0, 1)];
while (queue.Count > 0)
{
    var (r, c) = queue.Dequeue();
    foreach (var (dr, dc) in dirs)
    {
        int nr = r + dr, nc = c + dc;
        if (nr < 0 || nr >= rows || nc < 0 || nc >= cols) continue;
        if (grid[nr][nc] == '#' || dist[nr, nc] != -1) continue;
        dist[nr, nc] = dist[r, c] + 1;
        queue.Enqueue((nr, nc));
    }
}
```

## Čtyři věci, které Go drilly neměly

- **`int + int` se počítá v `int`, i když výsledek přiřadíš do `long`.**
  `long s = a[i] + a[j];` přeteče stejně jako v Go `int32`. Přetypuj operand:
  `(long)a[i] + a[j]` (drilly 03, 04, 05).
- **Nullable místo `ok`.** Go vrací `(i, j, ok)`, C# `(int I, int J)?` nebo
  `long?`. Volající testuje `is null` / `HasValue`; `0` a `null` jsou různé hodnoty (drill 04).
- **Kultura v porovnání stringů.** `OrderBy(p => p.Name)`, `List<string>.Sort()`
  a `CompareTo` řadí podle kultury (`"abe" < "Zed"`). Go `<` je ordinální:
  `StringComparer.Ordinal`, `string.CompareOrdinal` (drill 06).
- **O(n) schované v jednom řádku.** `list.Contains`, `list.RemoveAt(0)`,
  `nums.Count(x => …)`, `Skip(i).Take(k).Sum()`, `s.Replace(...)` v cyklu —
  každé vypadá jako jedna operace (drilly 01–04, 07, 08).
