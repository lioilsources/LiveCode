# Task 05 — Number of islands

**Časový limit: 20 minut** · HackerRank *Medium* · vzor: BFS na mřížce ·
[Go verze](../../../../hackerrank/tasks/05-count-islands/README.md)

## Zadání

Given an `R × C` grid of characters where `'1'` is land and `'0'` is water,
count the number of islands. An island is a maximal group of land cells
connected **horizontally or vertically** (not diagonally).

```csharp
public static int countIslands(List<string> grid)
```

### Constraints

- `0 ≤ R, C ≤ 1000`
- `grid[i][j]` is `'0'` or `'1'`

### Sample Input

```
4 5
11000
11000
00100
00011
```

### Sample Output

```
3
```

## Na co si dát pozor

- Pro každou nenavštívenou `'1'` spusť BFS, označ celou komponentu, přičti 1.
- `string` je neměnný: `grid[r][c] = '0'` je chyba kompilace (CS0200, indexer
  je jen pro čtení). Go trik „přepiš `'1'` na `'0'`" tedy nejde. Měj vlastní
  `var seen = new bool[rows, cols];`, nebo si na začátku udělej
  `char[][] cells = grid.Select(r => r.ToCharArray()).ToArray();` a označuj do ní.
- `bool[,]` (obdélníkové pole) vs `bool[][]` (pole polí, „jagged"): `[,]` se
  alokuje jedním `new` a indexuje `seen[r, c]`; `[][]` potřebuje alokovat
  každý řádek (`new bool[rows][]` dá řádky `null`). Na pohovoru `[,]`.
- 🧨 **Rekurzivní DFS** vypadá elegantně a v Go projde (goroutině zásobník
  roste). V .NET má vlákno pevný zásobník (testy běží na thread poolu, kde
  rekurze s triviálním rámcem skončí kolem 30–50 tisíc zanoření).
  Plná mřížka 1000×1000 je jeden ostrov o 10^6 buňkách → **„Stack overflow."**
  a proces skončí. Nejde to chytit `try/catch` a v testech to shodí celý test
  host. Piš BFS s `Queue<(int, int)>`.
- Hranice kontroluj **před** přístupem `grid[nr][nc]`:
  `if (nr < 0 || nr >= rows || nc < 0 || nc >= cols) continue;`. Na rozdíl od
  Pythonu tě C# na `-1` aspoň zastaví výjimkou.
- Buňku označ **při vložení** do fronty, ne při vyjmutí — jinak ji tam máš až 4×.
- Mřížka bez sloupců (`[""]`) a prázdný list: `grid[0]` na prázdném listu hodí
  `ArgumentOutOfRangeException`. Ohlídej na začátku.

```bash
dotnet test hackerrank/tasks/05-count-islands            # tvoje řešení
dotnet test hackerrank/tasks/05-count-islands/solution   # vzorové řešení
```
