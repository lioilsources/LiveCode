# Task 04 — Merge intervals

**Časový limit: 15 minut** · HackerRank *Medium* · vzor: sort + jeden průchod ·
[Go verze](../../../../hackerrank/tasks/04-merge-intervals/README.md)

## Zadání

Given a list of closed intervals `[start, end]`, merge all overlapping or
touching intervals and return the result sorted by `start`.

```python
def merge_intervals(intervals: List[List[int]]) -> List[List[int]]
```

### Constraints

- `0 ≤ len(intervals) ≤ 10^5`
- `-10^9 ≤ start ≤ end ≤ 10^9`
- Input is **not** sorted.

### Sample Input

```
4
1 3
8 10
2 6
15 18
```

### Sample Output

```
1 6
8 10
15 18
```

### Explanation

`[1,3]` and `[2,6]` overlap, so they become `[1,6]`.

## Na co si dát pozor

- Nejdřív seřaď podle `start`: `sorted(intervals)` stačí, listy se porovnávají
  po složkách. Pak drž poslední interval ve výsledku a buď ho prodluž
  (`merged[-1][1] = max(merged[-1][1], end)`), nebo přidej nový.
- „Touching" = `[1,3]` a `[3,5]` se slučují na `[1,5]`. Podmínka je `start <= merged[-1][1]`.
- Vnořený interval `[1,10]`, `[2,3]` — `end` se **nesmí zmenšit**, proto `max`.
- 🧨 **Aliasing.** V Go je `[2]int` hodnota a `append` ji zkopíruje. V Pythonu je
  vnitřní `[1, 3]` objekt, na který ukazuje vstup i tvůj výsledek: po
  `merged.append(interval)` přepíše `merged[-1][1] = …` i list volajícího.
  Do výsledku dávej **nový** list `[start, end]`.
- 🧨 `intervals.sort()` přeháže vstup volajícímu (a vrací `None`). `sorted(intervals)`
  vrací nový list. Test hlídá, že vstup zůstal, jak byl — HackerRank to
  nekontroluje, interviewer ano.

```bash
uv run pytest hackerrank/tasks/04-merge-intervals            # tvoje řešení
uv run pytest hackerrank/tasks/04-merge-intervals/solution   # vzorové řešení
```
