# Úlohy na čas — formát HackerRanku (Python)

Stejných osm úloh jako v [Go verzi](../../../hackerrank/tasks/README.md):
zadání anglicky (jak ho uvidíš), constraints, sample I/O, kostra s podpisem
funkce a testy psané jako skryté testy HackerRanku (hraniční případy + velký
vstup na timeout). Vzorové řešení je v `solution/` — **otevři až po vlastním
pokusu**, i neúspěšném.

## Jak na to

1. Nastav stopky na limit úlohy. Přečti constraints dřív než sample.
2. Piš do `task.py` (u 08 do `main.py`). Kostra hází `NotImplementedError("TODO")`.
   Testy pouštěj průběžně, ne až na konci.
3. Když čas vyprší, zapiš si do `PROGRESS.md`, kde ses zasekl, a **pak** otevři `solution/`.
4. Za pár dní úlohu smaž a napiš znovu. Máš-li ji hotovou i v Go, porovnej obě řešení.

```bash
cd py
uv run pytest hackerrank/tasks/01-pairs-with-diff            # tvoje řešení
uv run pytest hackerrank/tasks/01-pairs-with-diff/solution   # referenční (má projít vždy)
```

## Pořadí (podle pravděpodobnosti výskytu a obtížnosti)

| # | Úloha | Vzor | Python past | Obtížnost | Limit |
|---|-------|------|-------------|-----------|-------|
| 01 | [`01-pairs-with-diff`](01-pairs-with-diff/README.md) | hash set | `x in list` je `O(n)` | Easy | 15 min |
| 02 | [`02-longest-unique-substring`](02-longest-unique-substring/README.md) | sliding window | levý okraj nesmí couvat | Medium | 15 min |
| 03 | [`03-top-k-words`](03-top-k-words/README.md) | `Counter` + `sorted` s tuple klíčem | `most_common` nedělá tie-break | Medium | 15 min |
| 04 | [`04-merge-intervals`](04-merge-intervals/README.md) | sort + průchod | aliasing vnitřních listů | Medium | 15 min |
| 05 | [`05-count-islands`](05-count-islands/README.md) | BFS na mřížce | limit rekurze, neměnný `str` | Medium | 20 min |
| 06 | [`06-min-coins`](06-min-coins/README.md) | 1D DP | `lru_cache` + hluboká rekurze | Medium | 20 min |
| 07 | [`07-rest-api-pagination`](07-rest-api-pagination/README.md) | HTTP + JSON + stránkování | góly jako stringy, escapování URL | backend „REST API" | 20 min |
| 08 | [`08-full-program-range-sums`](08-full-program-range-sums/README.md) | I/O kostra + prefix sums | `input()` + `print()` v cyklu | Easy, prázdný program | 15 min |

Úlohy 07 a 08 nejsou „algoritmické", ale na backendovém HackerRanku bývají
téměř vždy — a stojí body zbytečně, když nemáš kostru v prstech.

## Čím se liší od Go verze

- **Velké vstupy bývají menší než constraints.** Jsou nastavené tak, aby na
  nich správné řešení běželo milisekundy a typické špatné desítky vteřin — ne
  déle, ať nečekáš. Limit v testu je 2 s. Když test běží déle než pár vteřin,
  zmáčkni Ctrl+C: to je tvůj *timeout*.
- **Hraniční testy na `int32`** (úloha 01) zůstaly, ale projdou samy: Python
  int nepřetéká. Uvidíš, co řešit nemusíš.
- **Přibyly testy na to, co Go nedovolí nebo hlídá jinak:** neměněný vstup
  (04), záporný index místo pádu (05), `RecursionError` (05, 06), tie-break,
  který bez řazení „náhodou" vyjde (03).
- Kód je psaný pro **Python 3.8** (`typing.List`, žádný `match`) — viz
  [README tracku](../README.md).
