# Track C v Pythonu — HackerRank (online screening)

> Python verze [Tracku C](../../hackerrank/README.md): **stejných 8 drillů a
> 8 úloh, stejná zadání**, takže jednu úlohu vyřešíš v Go i v Pythonu a porovnáš.
> Algoritmy už umíš. Tady trénuješ, **co je v Pythonu jinak**: čím se čte vstup,
> co je pomalé, i když to vypadá nevinně, a co tiše vrátí nesmysl místo pádu.

**Jazyková úroveň:** „Python 3" na HackerRanku bývá starší než tvůj lokální 3.13.
Všechno v tomhle adresáři a v cheatsheetu proto běží na **Pythonu 3.8**: žádný
`match`, žádné `list[int]` ani `int | None` v hintech (místo nich
`from typing import List, Optional`), žádná PEP 695 generika. Zbytek Tracku F
píše moderní syntaxí — tohle je vědomá výjimka.

## 1. Jak test typicky vypadá

Formát je stejný jako v Go (60–90 minut, 2–3 úlohy, skryté testy, částečné
body, režim „doplň funkci" vs „celý program", REST API úloha, proctoring) —
přečti si [sekci 1 v Go README](../../hackerrank/README.md#1-jak-test-typicky-vypadá).
Liší se stub.

### Python stub, který dostaneš (režim „doplň funkci")

Zkrácená, okomentovaná verze toho, co HackerRank generuje:

```python
#!/bin/python3

import math
import os
import random
import re
import sys

#
# Complete the 'countPairs' function below.
#
# The function is expected to return an INTEGER.
# The function accepts INTEGER_ARRAY arr as parameter.
#

def countPairs(arr):                 # ← TVOJE práce je jen tohle
    # Write your code here

if __name__ == '__main__':
    fptr = open(os.environ['OUTPUT_PATH'], 'w')   # výstup jde do souboru, ne na stdout

    arr_count = int(input().strip())

    arr = []

    for _ in range(arr_count):
        arr_item = int(input().strip())
        arr.append(arr_item)

    result = countPairs(arr)

    fptr.write(str(result) + '\n')

    fptr.close()
```

Co z toho plyne:

- **Žádné typy, žádné `int32`.** `arr` je obyčejný `list` Python intů a ty
  **nepřetékají**. Největší Go past z Tracku C tu neexistuje; „INTEGER" a
  „LONG_INTEGER" v komentáři jsou pro tebe totéž.
- **Jméno funkce a parametry neměň** (`countPairs`, camelCase, bez hintů) — volá
  ji blok `__main__`, na který nesaháš. Pomocné funkce si piš vedle. Tady
  v repu jsou funkce `snake_case` a s hinty jen kvůli `mypy`.
- Tělo funkce je jen komentář, takže stub **nejde spustit**, dokud do něj něco
  nenapíšeš. Začni řádkem `return 0`, ať běží ukázkové testy.
- Importované je jen `math`, `os`, `random`, `re`, `sys`. Hned pod ně si dopiš
  `from collections import Counter, defaultdict, deque` — standardní knihovna je
  celá k dispozici.
- Debug vždycky na **stderr**: `print(x, file=sys.stderr)`. V režimu „celý
  program" je stdout tvoje odpověď a `print` navíc ti shodí testy.
- Stub čte přes `input()` řádek po řádku. Je to pomalé, ale je to jejich kód.
  V režimu „celý program" je čtení tvoje starost — viz úloha 08.
- **První věc v editoru:** napiš do funkce `print(sys.version, file=sys.stderr)`
  a dej *Run Code*. Verze pod 3.9 neumí `list[int]` v hintech, pod 3.10 neumí
  `match` ani `int | None`. Když hinty nepíšeš vůbec, nemáš co rozbít.
- V nabídce jazyků bývá i **PyPy 3**: tentýž kód, smyčky řádově rychlejší. Když
  ti správné řešení padá na *Terminated due to timeout*, přepni jazyk a odevzdej znovu.

## 2. Strategie na 90 minut

Šest kroků z [Go README](../../hackerrank/README.md#2-strategie-na-90-minut)
platí beze změny: přečti všechny úlohy, constraints dřív než příklady, nejdřív
správně a submit, vlastní testy na hranice, po 20 minutách jdi dál, na konci
zkontroluj submit u každé úlohy. V Pythonu k tomu přidej jedno pravidlo:

**Čistý Python udělá zhruba 10^7 jednoduchých operací za vteřinu.** Go jich
zvládne řádově desítkykrát víc, takže tam, kde v Go o konstantě nepřemýšlíš,
v Pythonu rozhoduje, kdo smyčku točí: ty, nebo vestavěná funkce psaná v C.

| n do | Cílová složitost | Typicky | V Pythonu |
|------|------------------|---------|-----------|
| 10–20 | `O(2^n)`, `O(n!)` | brute force, backtracking | 2^20 ≈ 10^6 kroků je OK, 12! už ne |
| 10³ | `O(n²)` | dva vnořené cykly | 10^6 kroků, OK |
| 10⁵ | `O(n log n)`, `O(n)` | sort, dict, two pointers, prefix sums | vlastní cyklus stačí |
| 10⁶ | `O(n log n)`, `O(n)` | totéž | práci musí odvést builtiny: `sorted`, `sum`, `Counter`, slicing, `"".join` |
| 10⁹+ | `O(log n)`, `O(1)` | matematika, binary search na odpovědi | |

Naměřeno lokálně na Pythonu 3.13 (server HackerRanku se starším Pythonem bývá
pomalejší): součet 10^7 čísel cyklem `for v in a: s += v` trvá 0,2 s, `sum(a)`
0,03 s. `sorted` na 10^6 číslech 0,16 s, `Counter` 0,07 s. Ruční BFS přes
mřížku 1000×1000 (10^6 buněk) 0,7 s — projde, ale rezervu nemá.

Časový limit pro Python bývá delší než pro Go (obvykle 10 s proti 4 s), jenže
skryté testy jsou stejné. `O(n²)` na `n = 10^5` neprojde v žádném jazyce.

## 3. Python pasti, které na HackerRanku stojí body

| Past | Projev | Fix |
|------|--------|-----|
| `input()` v cyklu 10⁵+ řádků | timeout v režimu „celý program" | `sys.stdin.read().split()`, nebo `input = sys.stdin.readline` |
| `print` v cyklu | pomalé; spolu s `input()` v témže cyklu je z každého řádku syscall (10^6 řádků: 3,1 s proti 0,5 s) | sbírej do listu, jednou `print("\n".join(out))` |
| rekurze hlubší než 1000 | `RecursionError` (DFS na mřížce, DP s `lru_cache`) | iterativně: BFS s `deque`, DP tabulkou |
| `list.pop(0)`, `insert(0, x)` | `O(n)` na operaci → timeout (10^5×: 0,8 s proti 4 ms) | `collections.deque`: `popleft`, `appendleft` |
| `x in list` | `O(n)` na dotaz → `O(n²)` | `set` / `dict` |
| `s += x` v cyklu | kvadratické kopírování (CPython to někdy zachrání, spoléhat se na to nedá) | `parts.append(x)`, pak `"".join(parts)` |
| `[[0] * m] * n` | `n`× tentýž řádek: zápis do jedné buňky změní celý sloupec | `[[0] * m for _ in range(n)]` |
| `//` a `%` se zápornými čísly | `-7 // 2 == -4`, `-7 % 2 == 1`; Go dá `-3` a `-1` | „k nule" jako v Go: `q = int(a / b)` (jen pod 2^53), zbytek `a - q * b` |
| `/` je vždy float | `7 / 2 == 3.5`, na výstupu `3.0` místo `3`, nad 2^53 nepřesné | celočíselně `//` |
| float a `round` | `round(2.5) == 2` (k sudému), `0.1 + 0.2 != 0.3` | peníze v centech (int); výpis `f"{x:.2f}"` |
| řazení s víc klíči | `reverse=True` otočí všechny klíče; `a.sort()` vrací `None` | `sorted(xs, key=lambda x: (-x.score, x.name))`; sort je stabilní |
| `heapq` je jen min-halda | „K největších" vrátí nejmenší | ukládej `-x`, nebo `heapq.nlargest(k, xs)` |
| mutable default argument | `def f(x, acc=[])` si list pamatuje mezi voláními → když stub volá funkci v cyklu pro `t` případů, druhý vidí data prvního | `acc=None` a uvnitř `if acc is None: acc = []` |
| `sorted(d)`, `for k in d` | dostaneš jen klíče | `d.items()`, `sorted(d.items(), key=…)` |
| pořadí dictu = pořadí vložení | deterministické, takže chybějící tie-break projde sample a spadne až na skrytém testu | tie-break explicitně v klíči řazení; `Counter.most_common` ho nedělá |
| záporný index | `a[-1]` nespadne, vrátí poslední prvek: BFS proteče přes okraj mřížky, `pre[l - 1]` pro `l == 0` vrátí nesmysl | hranice kontroluj podmínkou, ne `try/except IndexError` |
| `str` je neměnný | `s[i] = "x"` je `TypeError`; řádek mřížky nejde „odškrtnout" | `list(s)` … `"".join(chars)`; vlastní tabulka `seen` |
| `split(" ")` | prázdné tokeny při dvou mezerách, `\r` na konci řádku | `split()` bez argumentu |
| změněný podpis funkce ve stubu | spadnou všechny testy | jméno a parametry nech být |
| debug `print` na stdout | v režimu „celý program" špatná odpověď | `print(..., file=sys.stderr)` |

🧨 **`sys.setrecursionlimit(10**6)` není řešení.** Jen zvedne počítadlo. Na
Pythonu 3.8 bere každé zanoření i C zásobník: rekurze hloubky 10 000 tu při
zvednutém limitu skončila segfaultem (exit 139, žádná výjimka), na 3.13 prošel
i milion. Nevíš, která verze na testu běží — piš iterativně.

**Co z Go seznamu odpadá:** přetečení `int32` (int je libovolně velký), `len(s)`
v bajtech (`str` jsou znaky, `len("čočka") == 5`), náhodné pořadí iterace mapy,
zapomenutý `Flush` (`print` se na konci programu flushne sám), `s[i] == "a"`
(znak je prostě `str` délky 1).
**Co přibývá:** rychlost a tiché chyby. Go na špatný index spadne; Python na
záporný index vrátí jiný prvek a počítá dál.

> Věta na pohovor: **„V Pythonu nechávám smyčky na vestavěných funkcích — `sorted`,
> `sum`, `Counter`, `set` — a hlídám tři věci: `in` na listu, `pop(0)` a rekurzi
> přes tisíc úrovní."**

## 4. Jak trénovat (pořadí)

1. **[`cheatsheet/PY_ALGO_CHEATSHEET.md`](../cheatsheet/PY_ALGO_CHEATSHEET.md)** —
   přečti jednou. Zavři.
2. **[`hackerrank/drills/`](drills/README.md)** — 8 mikro-drillů na vzory, každý
   do 3–5 minut, z prázdné stránky. Napsat, smazat, napsat znovu.
3. **[`hackerrank/tasks/`](tasks/README.md)** — 8 úloh na čas ve formátu
   HackerRanku. Řeš se stopkami. Vzorové řešení v `solution/` otevři **až po pokusu**.
4. Úlohu, kterou máš hotovou v Go, napiš v Pythonu bez koukání do Go řešení a
   pak je porovnej: co zmizelo (typy, `err`, přetečení) a co přibylo (pasti nahoře).
5. Den před testem: drilly naslepo, jeden průchod. Nic nového neučit.

```bash
cd py
uv run pytest hackerrank/drills/01-read-ints           # jeden drill
uv run pytest hackerrank/tasks/01-pairs-with-diff       # jedna úloha (tvoje řešení)
uv run pytest hackerrank/tasks/01-pairs-with-diff/solution   # vzorové řešení
uv run pytest hackerrank                                # všechno (až bude hotovo)
```

Testy s velkým vstupem mají limit 2 s. Když test běží déle než pár vteřin,
zmáčkni Ctrl+C: to je tvůj *timeout* a složitost je špatně.

## 5. Checklist těsně před testem

- [ ] Umím napsat čtení `n` + `n` čísel ze stdin bez přemýšlení: `sys.stdin.read().split()`
      a `iter` / `next` (drill 01, úloha 08).
- [ ] Výstup sbírám do listu a tisknu jedním `"\n".join` (úloha 08).
- [ ] Vím, že `in` na listu a `pop(0)` jsou `O(n)` → `set`, `deque` (drill 08, úloha 01).
- [ ] Umím `sorted` s tuple klíčem `(-score, name)` naslepo (drill 06, úloha 03).
- [ ] Umím BFS na mřížce s `deque`, s kontrolou hranic a bez rekurze (drill 08, úloha 05).
- [ ] Umím stránkované volání REST API přes `urllib` + `json` (úloha 07).
- [ ] Vím, že `//` a `%` se u záporných čísel chovají jinak než v Go.
- [ ] První krok v editoru: `print(sys.version, file=sys.stderr)`. Debug jde na stderr.
- [ ] Podpis funkce ve stubu neměním. Submitnu každou úlohu, i nehotovou.
