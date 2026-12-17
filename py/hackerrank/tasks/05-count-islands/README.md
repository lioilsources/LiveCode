# Task 05 — Number of islands

**Časový limit: 20 minut** · HackerRank *Medium* · vzor: BFS na mřížce ·
[Go verze](../../../../hackerrank/tasks/05-count-islands/README.md)

## Zadání

Given an `R × C` grid of characters where `'1'` is land and `'0'` is water,
count the number of islands. An island is a maximal group of land cells
connected **horizontally or vertically** (not diagonally).

```python
def count_islands(grid: List[str]) -> int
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
- 🧨 `grid` je list **stringů** a `str` je neměnný: Go trik „přepiš `'1'` na `'0'`"
  (`grid[r][c] = "0"`) je `TypeError`. Měj vlastní tabulku `seen`, nebo si na
  začátku udělej `cells = [list(row) for row in grid]` a označuj do ní.
- 🧨 `seen = [[False] * cols] * rows` je `rows`× **tentýž** řádek — odškrtneš
  buňku a je odškrtnutý celý sloupec. Správně `[[False] * cols for _ in range(rows)]`.
- 🧨 Rekurzivní DFS v Go nespadne (zásobník roste). V Pythonu je limit 1000
  zanoření a plná mřížka 200×200 je jeden ostrov o 40 000 buňkách →
  `RecursionError`. Piš BFS s `deque` a `popleft()`.
- Hranice kontroluj **před** přístupem `grid[nr][nc]`, a to podmínkou
  `0 <= nr < rows and 0 <= nc < cols`. `try/except IndexError` nestačí:
  `grid[-1]` je poslední řádek, takže by se protější okraje mřížky „spojily".
- Buňku označ **při vložení** do fronty, ne při vyjmutí — jinak ji tam máš až 4×.
  Mřížka 1000×1000 je 10^6 buněk a vzorové řešení na ní běží 0,6 s; rezerva na
  zbytečnou práci ve vnitřním cyklu tam není.

```bash
uv run pytest hackerrank/tasks/05-count-islands            # tvoje řešení
uv run pytest hackerrank/tasks/05-count-islands/solution   # vzorové řešení
```
