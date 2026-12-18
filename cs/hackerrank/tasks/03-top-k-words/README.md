# Task 03 — Top K frequent words

**Časový limit: 15 minut** · HackerRank *Medium* · vzor: `Dictionary` + řazení s víc klíči ·
[Go verze](../../../../hackerrank/tasks/03-top-k-words/README.md)

## Zadání

Given a text and an integer `k`, return the `k` most frequent words.
Words are separated by whitespace and compared **case-insensitively**
(return them in lowercase). Sort the result by frequency, highest first;
words with the same frequency are sorted lexicographically (ordinal comparison).
If there are fewer than `k` distinct words, return all of them.

```csharp
public static List<string> topKWords(string text, int k)
```

### Constraints

- `0 ≤ |text| ≤ 10^6`
- `1 ≤ k ≤ 10^5`

### Sample Input

```
the cat and The dog and the bird
2
```

### Sample Output

```
the
and
```

### Explanation

`the` appears 3 times, `and` 2 times, everything else once.

## Na co si dát pozor

- **Dělení na slova:** `text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)`.
  `null` separátor znamená „libovolný whitespace", `RemoveEmptyEntries` zahodí
  prázdné tokeny — dohromady `strings.Fields`. (Přetypování `(char[]?)` je
  nutné, holé `null` je mezi přetíženími nejednoznačné.)
  🧨 `Split(' ')` vrací prázdné stringy a tab ani `\r` nerozdělí.
- **Počítání:** `cnt[w] = cnt.GetValueOrDefault(w) + 1`, nebo jedním lookupem
  `CollectionsMarshal.GetValueRefOrAddDefault(cnt, w, out _)++`.
  🧨 `words.Count(x => x == w)` v cyklu je `O(n²)`; test na 10^5 slovech s ním
  běží přes 15 s.
- **Řazení:** `OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).Take(k)`.
  🧨 Bez `ThenBy` drží `OrderBy` (stabilní) pořadí, v jakém položky přišly —
  u `GroupBy` je to pořadí prvního výskytu, u `Dictionary` „většinou pořadí
  vložení", což není garantované. Sample projde, skrytý test ne.
  🧨 `ThenBy(kv => kv.Key)` bez comparera řadí **podle kultury**: `é` před `f`,
  `abe` před `Zed`. Go `<` a `string.CompareOrdinal` porovnávají kódy znaků.
- 🧨 **`ToLower()` závisí na kultuře.** V turečtině je `"I".ToLower() == "ı"`
  (bez tečky), takže `IRIS` a `iris` jsou dvě slova. `ToLowerInvariant()` to
  nedělá. Test si tureckou kulturu nastaví.
- Alternativa pro velké `n` a malé `k`: `PriorityQueue` velikosti `k`
  (`O(n log k)` místo `O(n log n)`). Na pohovoru stačí říct; na HackerRanku
  na 10^6 slov stačí i plné řazení.

```bash
dotnet test hackerrank/tasks/03-top-k-words            # tvoje řešení
dotnet test hackerrank/tasks/03-top-k-words/solution   # vzorové řešení
```
