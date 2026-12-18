# Úlohy na čas — formát HackerRanku (C#)

Stejných osm úloh jako v [Go verzi](../../../hackerrank/tasks/README.md)
a [Python verzi](../../../py/hackerrank/tasks/README.md): zadání anglicky
(jak ho uvidíš), constraints, sample I/O, kostra s podpisem funkce a testy
psané jako skryté testy HackerRanku (hraniční případy + velký vstup na
timeout). Vzorové řešení je v `solution/` — **otevři až po vlastním pokusu**,
i neúspěšném.

Kostry mají tvar C# stubu z HackerRanku: `class Result` a v ní
`public static` metoda v **camelCase** (`countPairs`, ne `CountPairs`).
Nepřejmenovávej ji — na HackerRanku ji volá `Solution.Main`, na který nesaháš.

## Jak na to

1. Nastav stopky na limit úlohy. Přečti constraints dřív než sample.
2. Piš do `<Úloha>.cs` (např. `PairsWithDiff.cs`). Kostra hází
   `NotImplementedException("TODO")`. Testy pouštěj průběžně, ne až na konci.
3. Když čas vyprší, zapiš si do `PROGRESS.md`, kde ses zasekl, a **pak** otevři `solution/`.
4. Za pár dní úlohu smaž a napiš znovu. Máš-li ji hotovou v Go nebo Pythonu,
   porovnej řešení.

```bash
cd cs
dotnet test hackerrank/tasks/01-pairs-with-diff            # tvoje řešení
dotnet test hackerrank/tasks/01-pairs-with-diff/solution   # referenční (má projít vždy)
bin/test --solutions hackerrank                            # všechna vzorová řešení
```

## Pořadí (podle pravděpodobnosti výskytu a obtížnosti)

| # | Úloha | Vzor | C# past | Obtížnost | Limit |
|---|-------|------|---------|-----------|-------|
| 01 | [`01-pairs-with-diff`](01-pairs-with-diff/README.md) | `HashSet` | `x + k` přeteče, `List.Contains` je `O(n)` | Easy | 15 min |
| 02 | [`02-longest-unique-substring`](02-longest-unique-substring/README.md) | sliding window | `char` není znak (emoji = 2 chary), levý okraj nesmí couvat | Medium | 15 min |
| 03 | [`03-top-k-words`](03-top-k-words/README.md) | `Dictionary` + `OrderBy…ThenBy` | kulturní řazení a `ToLower()`, chybějící tie-break | Medium | 15 min |
| 04 | [`04-merge-intervals`](04-merge-intervals/README.md) | sort + průchod | `a[0] - b[0]` v compareru přeteče, aliasing vnitřních listů | Medium | 15 min |
| 05 | [`05-count-islands`](05-count-islands/README.md) | BFS na mřížce | rekurze → „Stack overflow.", neměnný `string` | Medium | 20 min |
| 06 | [`06-min-coins`](06-min-coins/README.md) | 1D DP | „nekonečno" `int.MaxValue` + 1 | Medium | 20 min |
| 07 | [`07-rest-api-pagination`](07-rest-api-pagination/README.md) | `HttpClient` + JSON + stránkování | `total_pages` tiše 0, góly jako stringy, `&` v URL | backend „REST API" | 20 min |
| 08 | [`08-full-program-range-sums`](08-full-program-range-sums/README.md) | I/O kostra + prefix sums | `Console.WriteLine` v cyklu, `int` součty | Easy, prázdný program | 15 min |

Úlohy 07 a 08 nejsou „algoritmické", ale na backendovém HackerRanku bývají
téměř vždy — a stojí body zbytečně, když nemáš kostru v prstech.

## Čím se liší od Go a Python verze

- **Přetečení je zpátky.** Python int nepřetéká; C# `int` přetéká tiše jako
  Go `int32` — a navíc v místech, kde to nevidíš: `long x = a + b`, comparer
  `a - b`, „nekonečno" `int.MaxValue + 1`. Testy na hranicích `int` jsou
  v úlohách 01, 04, 06 a 08 a bez `long` neprojdou.
- **Velké vstupy jsou větší než v Pythonu.** C# je rychlý, takže `O(n²)` se
  musí ukázat až na větším `n`: `List.Contains` je vektorizované (SIMD) a na
  `1,5·10^5` prvcích ještě stihne 1,2 s. Testy jsou nastavené tak, aby správné
  řešení běželo milisekundy a typické špatné jednotky až desítky vteřin. Limit v testu je 2 s.
- **Rekurze nepadá výjimkou, ale celým procesem.** „Stack overflow." nejde
  chytit; v `dotnet test` shodí test host a ohlásí, že proces skončil. Úlohy
  05 a 06 mají vstup, na kterém rekurzivní řešení spadne.
- **Přibyly testy na .NET specifika:** kultura (`tr-TR` a `ToLower`, `é` vs `f`
  v řazení) ve 03, surrogate pairs ve 02, `CancellationToken` a `GetAsync`,
  který na 500 nehází, v 07, počet zápisů na `Console.Out` v 08.
