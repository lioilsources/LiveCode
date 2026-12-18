# Task 04 — Merge intervals

**Časový limit: 15 minut** · HackerRank *Medium* · vzor: sort + jeden průchod ·
[Go verze](../../../../hackerrank/tasks/04-merge-intervals/README.md)

## Zadání

Given a list of closed intervals `[start, end]`, merge all overlapping or
touching intervals and return the result sorted by `start`.

```csharp
public static List<List<int>> mergeIntervals(List<List<int>> intervals)
```

(HackerRank předává 2D pole jako `List<List<int>>`; každý vnitřní list má 2 prvky.)

### Constraints

- `0 ≤ n ≤ 10^5`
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

- Nejdřív seřaď podle `start`, pak drž poslední interval ve výsledku a buď ho
  prodluž (`merged[^1][1] = Math.Max(merged[^1][1], end)`), nebo přidej nový.
  `merged[^1]` je poslední prvek (index from end).
- „Touching" = `[1,3]` a `[3,5]` se slučují na `[1,5]`. Podmínka je `start <= merged[^1][1]`.
- Vnořený interval `[1,10]`, `[2,3]` — `end` se **nesmí zmenšit**, proto `Math.Max`.
- 🧨 **Comparison s mínusem.** `Sort((a, b) => a[0] - b[0])` je klasika z Javy
  a C# tutoriálů. Pro `10^9` a `-10^9` je rozdíl `2·10^9`, to se do `int`
  nevejde, přeteče do záporných čísel a řazení je nesmysl (nebo `Sort` hodí
  `InvalidOperationException` kvůli nekonzistentnímu compareru).
  Vždy `a[0].CompareTo(b[0])`.
- 🧨 **Aliasing.** `List<int>` je reference. Po `merged.Add(iv)` ukazuje
  výsledek i vstup na **tentýž** vnitřní list a `merged[^1][1] = …` přepíše
  data volajícího. V Go je `[2]int` hodnota a tohle se nestane. Do výsledku
  dávej nový list: `merged.Add([iv[0], iv[1]])`.
- 🧨 `intervals.Sort(...)` přeháže vstup volajícímu. Nejdřív kopie
  (`intervals.ToList()`), nebo LINQ `intervals.OrderBy(iv => iv[0])`, který
  vrací novou sekvenci. Test hlídá, že vstup zůstal, jak byl — HackerRank to
  nekontroluje, interviewer ano.
- `List<T>.Sort` je **nestabilní** (introsort), `OrderBy` stabilní. Tady na
  tom nezáleží, u řazení podle víc klíčů ano.

```bash
dotnet test hackerrank/tasks/04-merge-intervals            # tvoje řešení
dotnet test hackerrank/tasks/04-merge-intervals/solution   # vzorové řešení
```
