# Cheatsheet — algoritmické vzory pro HackerRank v Pythonu

Python verze [`cheatsheet/ALGO_CHEATSHEET.md`](../../cheatsheet/ALGO_CHEATSHEET.md);
sekce 0–12 mají stejná čísla, ať si vzor porovnáš v obou jazycích. Každý vzor
odpovídá jednomu drillu v [`hackerrank/drills/`](../hackerrank/drills/README.md).

Psáno tak, aby to běželo i na **starém Pythonu (3.8)**, protože „Python 3" na
HackerRanku bývá starší než tvůj lokální. Snippety jsou bez type hintů: stub je
nemá a nikdo je nehodnotí.

| Na 3.8 není | Od verze | Místo toho |
|---|---|---|
| `match` / `case` | 3.10 | `if` / `elif` |
| `list[int]`, `dict[str, int]` v hintech | 3.9 | `from typing import List, Dict` (nebo hinty nepiš) |
| `int \| None` | 3.10 | `Optional[int]` |
| `functools.cache` | 3.9 | `lru_cache(maxsize=None)` |
| `math.lcm` | 3.9 | `a * b // math.gcd(a, b)` |
| `itertools.pairwise(a)` | 3.10 | `zip(a, a[1:])` |
| `bisect_left(a, x, key=…)` | 3.10 | hledej v předpočítaném listu klíčů |
| `s.removeprefix("x")` | 3.9 | `s[len("x"):] if s.startswith("x") else s` |
| `d1 \| d2` na dictech | 3.9 | `{**d1, **d2}` |
| `x.bit_count()` | 3.10 | `bin(x).count("1")` |

## 0. I/O kostra (režim „celý program")

```python
import sys


def main():
    data = sys.stdin.read().split()   # celý vstup naráz, tokeny bez ohledu na řádky (≈ ScanWords)
    it = iter(data)                   # next(it) = Go closure `next()`
    n = int(next(it))
    arr = [int(next(it)) for _ in range(n)]

    out = []                          # výstup sbírej do listu STRINGŮ…
    out.append(str(sum(arr)))
    print("\n".join(out))             # …a vypiš JEDNOU (≈ bufio.Writer + Flush)


main()
```

Když zadání chce číst **po řádcích** (řetězce s mezerami uvnitř):

```python
import sys

input = sys.stdin.readline            # přepiš builtin: stejný kód jako ve stubu, rychlejší čtení

n = int(input())                      # int() si "\n" i "\r" ořízne sám
arr = list(map(int, input().split()))
title = input().rstrip("\r\n")        # ⚠️ readline nechává konec řádku; u stringu ho ořež ty
```

- Všechny řádky naráz: `lines = sys.stdin.read().splitlines()`.
- Debug: `print("x =", x, file=sys.stderr)` — **nikdy** na stdout.
- 🧨 `input()` a `print()` ve stejném cyklu: `input()` před každým čtením
  flushne stdout, takže z každého `print` je syscall. Na 10^6 řádcích naměřeno
  3,1 s proti 0,5 s s kostrou nahoře (viz úloha 08).
- 🧨 `tokens.pop(0)` není `next()`: je O(n). Vždycky `iter` + `next`.

## 1. Čísla

```python
big = 2**31 * 10**9                   # int nepřetéká: žádný int32/int64, žádné přetypování
inf = float("inf")                    # nebo 10**18, když má „nekonečno" zůstat int

-7 // 2 == -4                         # ⚠️ // zaokrouhluje DOLŮ; v Go je -7 / 2 == -3 (k nule)
-7 % 2 == 1                           # ⚠️ % má znaménko dělitele; v Go je -7 % 2 == -1
int(-7 / 2) == -3                     # „jako v Go", ale přes float → jen pro čísla pod 2**53
divmod(17, 5) == (3, 2)
7 / 2 == 3.5                          # / je VŽDY float; celočíselně //
-(-7 // 2) == 4                       # ceil bez floatu: -(-a // b)
round(2.5) == 2                       # ⚠️ banker's rounding (k sudému); round(3.5) == 4
int(2.5 + 0.5) == 3                   # „školní" zaokrouhlení kladného čísla
0.1 + 0.2 != 0.3                      # float → peníze počítej v centech (int)
pow(2, 10, 1000) == 24                # mocnina modulo, rychle i pro obří exponent
```

`abs`, `min`, `max`, `sum` jsou builtiny — nic nepíšeš ručně. `max([], default=0)`,
jinak prázdný vstup hodí `ValueError`.

## 2. Řetězce

```python
s = "čočka"
len(s) == 5                           # str = znaky (code pointy), ne bajty; len(s.encode()) == 7
s[0] == "č"                           # „znak" je str délky 1 — žádný byte ani rune
ord("a") == 97
chr(97) == "a"
s[::-1] == "akčoč"                    # obrácení
chars = list(s)                       # str je NEMĚNNÝ (s[0] = "x" je TypeError) → list znaků…
chars[0] = "k"
"".join(chars) == "kočka"             # …a zpátky; skládání vždy list + join, ne += v cyklu

"a b  c".split() == ["a", "b", "c"]            # libovolný whitespace, bez prázdných (≈ strings.Fields)
"a b  c".split(" ") == ["a", "b", "", "c"]     # ⚠️ s argumentem vrací i prázdné tokeny
" x \n".strip() == "x"
"Go".lower() == "go"
"-".join(["a", "b"]) == "a-b"
str(42) == "42"                       # ≈ strconv.Itoa
int(" 42\n") == 42                    # ≈ Atoi; whitespace okolo nevadí, int("4.0") je ValueError
"".join(sorted("listen")) == "eilnst"          # anagram klíč
f"{3.14159:.2f}" == "3.14"
f"{5:03d}" == "005"
"10" < "9"                            # ⚠️ stringy se porovnávají lexikograficky → sorted(xs, key=int)
```

## 3. Dict / Counter — počítání a deterministický výstup

```python
from collections import Counter, defaultdict

words = ["b", "a", "b", "c", "a", "b"]
cnt = Counter(words)                  # b: 3, a: 2, c: 1; chybějící klíč = 0, žádný check
cnt["zzz"] == 0

manual = {}
for w in words:
    manual[w] = manual.get(w, 0) + 1  # ruční verze; manual[w] += 1 na novém klíči je KeyError

groups = defaultdict(list)            # seskupování: klíč → list
for w in words:
    groups[w[0]].append(w)

# dict drží pořadí VLOŽENÍ (ne náhodné jako Go mapa). Deterministické ≠ seřazené:
cnt.most_common(2) == [("b", 3), ("a", 2)]     # ⚠️ při shodě četností pořadí prvního výskytu
sorted(cnt) == ["a", "b", "c"]                 # sorted(dict) dává seřazené KLÍČE
sorted(cnt.items(), key=lambda kv: (-kv[1], kv[0])) == [("b", 3), ("a", 2), ("c", 1)]
min(cnt, key=lambda w: (-cnt[w], w)) == "b"    # nejčastější, při shodě nejmenší

seen = set()                          # set: `x in seen` je O(1); na listu je to O(n)
if "a" not in seen:
    seen.add("a")
```

## 4. Řazení s víc klíči

```python
players = [("bob", 50), ("alice", 70), ("abe", 50)]

ranked = sorted(players, key=lambda p: (-p[1], p[0]))    # skóre sestupně, jméno vzestupně
ranked == [("alice", 70), ("abe", 50), ("bob", 50)]      # sorted() vrací NOVÝ list

# klíč nejde znegovat (string sestupně)? Řazení je stabilní → dvě kola, sekundární klíč první:
by_name = sorted(players, key=lambda p: p[0])
sorted(by_name, key=lambda p: p[1], reverse=True) == ranked

players.sort(key=lambda p: p[1])      # ⚠️ řadí IN PLACE a vrací None (`x = a.sort()` → x je None)
sorted(["10", "9", "2"], key=int) == ["2", "9", "10"]
sorted(players, key=lambda p: -p[1])[:10] == [("alice", 70), ("bob", 50), ("abe", 50)]  # slice za koncem nevadí
```

⚠️ `reverse=True` s tuple klíčem otočí **všechny** složky, tedy i jména.

## 5. Two pointers (seřazené pole)

```python
def pair_with_sum(a, target):         # a je vzestupně seřazené
    i, j = 0, len(a) - 1
    while i < j:
        s = a[i] + a[j]
        if s == target:
            return i, j
        if s < target:
            i += 1
        else:
            j -= 1
    return None
```

## 6. Sliding window

```python
def max_window_sum(a, k):             # pevná šířka k
    if k <= 0 or k > len(a):
        return None
    cur = sum(a[:k])
    best = cur                        # ne 0 — pole může být celé záporné
    for i in range(k, len(a)):
        cur += a[i] - a[i - k]        # jeden vstoupí, jeden odejde
        best = max(best, cur)
    return best


def longest_unique(s):                # proměnná šířka: nejdelší úsek bez opakování
    last = {}                         # znak → poslední index
    best = left = 0
    for right, ch in enumerate(s):    # pravý okraj roste vždy
        if ch in last and last[ch] >= left:    # ⚠️ `>= left`: výskyt před oknem nepočítej ("abba")
            left = last[ch] + 1       # levý okraj jen doprava
        last[ch] = right
        best = max(best, right - left + 1)
    return best
```

🧨 `max(sum(a[i:i + k]) for i in …)` je O(n·k): každý slice je kopie.

## 7. Prefix sums (dotazy na součet intervalu v O(1))

```python
from itertools import accumulate

a = [3, -1, 4, 1, 5]
pre = [0] * (len(a) + 1)              # pre[i] = součet a[0..i-1]
for i, v in enumerate(a):
    pre[i + 1] = pre[i] + v
pre == [0] + list(accumulate(a))      # totéž jedním řádkem

pre[3 + 1] - pre[1] == 4              # součet a[1..3] včetně, 0-based: pre[r + 1] - pre[l]
# 1-based dotaz [l, r] ze zadání: pre[r] - pre[l - 1]
```

🧨 Bez té `+ 1` sáhneš pro `l == 0` na `pre[-1]` — a to v Pythonu nespadne,
vrátí poslední prvek.

## 8. Zásobník

```python
def balanced(s):
    pairs = {")": "(", "]": "[", "}": "{"}
    stack = []
    for ch in s:
        if ch in pairs:
            if not stack or stack.pop() != pairs[ch]:   # ⚠️ pop z prázdného listu = IndexError
                return False
        else:
            stack.append(ch)          # push; peek je stack[-1]
    return not stack                  # prázdný list je falsy
```

## 9. Binary search (`bisect`)

```python
from bisect import bisect_left, bisect_right

a = [1, 3, 3, 5, 8]
bisect_left(a, 3) == 1                # první index s a[i] >= x (≈ sort.SearchInts)
bisect_right(a, 3) == 3               # první index s a[i] > x
bisect_right(a, 3) - bisect_left(a, 3) == 2     # počet výskytů x
i = bisect_left(a, 5)
found = i < len(a) and a[i] == 5      # „je tam x?" — bisect sám neříká


def first_true(lo, hi, ok):           # „binary search na odpovědi": nejmenší v z [lo, hi], kde ok(v)
    while lo < hi:
        mid = (lo + hi) // 2
        if ok(mid):
            hi = mid
        else:
            lo = mid + 1
    return lo
```

## 10. BFS na mřížce (nejkratší cesta, počet komponent)

```python
from collections import deque


def bfs(grid, start):                 # grid: list řádků (str), '#' je zeď; start = (r, c)
    rows, cols = len(grid), len(grid[0])
    dist = [[-1] * cols for _ in range(rows)]   # ⚠️ ne [[-1] * cols] * rows — to je rows× tentýž řádek
    dist[start[0]][start[1]] = 0
    queue = deque([start])
    while queue:
        r, c = queue.popleft()        # O(1); list.pop(0) je O(n)
        for dr, dc in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            nr, nc = r + dr, c + dc
            if not (0 <= nr < rows and 0 <= nc < cols):   # ⚠️ hranice PRVNÍ: grid[-1] nespadne
                continue
            if grid[nr][nc] == "#" or dist[nr][nc] != -1:
                continue
            dist[nr][nc] = dist[r][c] + 1
            queue.append((nr, nc))
    return dist                       # -1 = nedosažitelné
```

Počet ostrovů = pro každou nenavštívenou `'1'` spusť BFS a přičti 1.
🧨 Rekurzivní DFS: limit je 1000 zanoření, na mřížce 100×100 už nestačí.

## 11. DP (1D)

```python
from functools import lru_cache


def min_coins(coins, amount):         # dp[x] = min. počet mincí na částku x
    inf = amount + 1                  # „nekonečno", které zůstane int
    dp = [0] + [inf] * amount
    for x in range(1, amount + 1):
        for c in coins:
            if c <= x and dp[x - c] + 1 < dp[x]:
                dp[x] = dp[x - c] + 1
    return dp[amount] if dp[amount] != inf else -1


def kadane(a):                        # max součet souvislého podpole
    best = cur = a[0]
    for v in a[1:]:
        cur = max(v, cur + v)
        best = max(best, cur)
    return best


@lru_cache(maxsize=None)              # top-down: rekurze + cache (argumenty musí být hashovatelné)
def ways(n):                          # počet způsobů, jak vyjít n schodů po 1 nebo 2
    return 1 if n <= 1 else ways(n - 1) + ways(n - 2)
```

🧨 `lru_cache` nezruší limit rekurze: hloubka přes 1000 = `RecursionError`.
Velké `n` piš tabulkou zdola.

## 12. REST API se stránkováním (backend úlohy)

`urllib` + `json` jsou ve standardní knihovně, takže fungují vždycky:

```python
import json
import urllib.parse
import urllib.request


def get_json(url):
    with urllib.request.urlopen(url, timeout=10) as resp:   # 4xx/5xx → urllib.error.HTTPError
        return json.load(resp)


def total_goals(base, team, year):
    total = 0
    page = 1
    while True:
        query = urllib.parse.urlencode({"year": year, "team1": team, "page": page})  # escapuje mezery i &
        body = get_json(f"{base}/api/football_matches?{query}")
        for m in body["data"]:
            total += int(m["team1goals"])     # ⚠️ jsonmock vrací čísla jako STRINGY
        if page >= body["total_pages"]:       # `>=`, ne `==`: total_pages může být 0
            break
        page += 1
    return total
```

`requests` na HackerRanku často je, ale ve standardní knihovně ne — ověř
`import requests` hned na začátku. Jedna stránka s ním vypadá takhle:

```python
import requests

resp = requests.get(f"{base}/api/football_matches",
                    params={"year": year, "team1": team, "page": page}, timeout=10)
resp.raise_for_status()               # ⚠️ requests na 4xx/5xx NEHÁZÍ, dokud si neřekneš
body = resp.json()
```

## 13. Standardní knihovna, co ušetří minuty

| Potřebuju | Sáhnu po | Go obdoba |
|---|---|---|
| čítač, top-k | `collections.Counter` | `map[T]int` + ruční řazení |
| mapa se startovní hodnotou | `collections.defaultdict(list)` | `m[k] = append(m[k], v)` |
| fronta / oboustranná fronta | `collections.deque` | slice + `q[1:]` |
| prioritní fronta | `heapq` (min-halda v listu) | `container/heap` |
| binary search | `bisect` | `sort.Search` |
| kombinace, permutace, prefixy | `itertools` | ruční rekurze |
| memoizace | `functools.lru_cache` | mapa jako cache |
| gcd, odmocnina, kombinační číslo | `math` | ruční funkce |

```python
import heapq
import math
from collections import deque
from itertools import accumulate, combinations, permutations, product

h = [5, 1, 4]
heapq.heapify(h)                      # MIN-halda přímo v listu, O(n)
heapq.heappush(h, 2)
heapq.heappop(h) == 1                 # nejmenší ven
# max-halda není → ukládej -x; položky (priorita, hodnota) se porovnávají po složkách
heapq.nlargest(2, [5, 1, 4]) == [5, 4]         # top-k bez celého sortu
heapq.nsmallest(2, [5, 1, 4]) == [1, 4]

d = deque([1, 2, 3])                  # append / appendleft / pop / popleft, vše O(1)
d.appendleft(0)
d.pop() == 3

list(combinations([1, 2, 3], 2)) == [(1, 2), (1, 3), (2, 3)]
len(list(permutations([1, 2, 3]))) == 6
list(product("ab", repeat=2))[:2] == [("a", "a"), ("a", "b")]
list(accumulate([1, 2, 3])) == [1, 3, 6]
math.gcd(12, 18) == 6
math.isqrt(17) == 4                   # celočíselná odmocnina, bez floatu
math.comb(5, 2) == 10
list(zip("ab", [1, 2])) == [("a", 1), ("b", 2)]
list(enumerate("ab", start=1)) == [(1, "a"), (2, "b")]
any(x > 2 for x in [1, 2, 3])
sum(x > 1 for x in [1, 2, 3]) == 2    # počet prvků splňujících podmínku (True je 1)
```

## 14. Rozhodovací tabulka „co použít"

| Vidím v zadání | Sáhnu po |
|---|---|
| „počet dvojic", „existuje pár" | `set` / `dict`; seřazené pole → two pointers |
| „nejdelší/nejkratší podřetězec/podpole s vlastností" | sliding window |
| „součet na intervalu", mnoho dotazů | prefix sums |
| „top K", „seřaď podle … a pak podle …" | `Counter` + `sorted` s tuple klíčem |
| závorky, „poslední otevřený", undo | zásobník (`list`) |
| mřížka, „nejkratší cesta", „ostrovy", „sousedé" | BFS s `deque` |
| „minimální počet …", „počet způsobů …", volby se překrývají | DP (tabulka, ne rekurze) |
| „nejmenší hodnota, pro kterou to jde" | binary search na odpovědi |
| „v seřazeném poli najdi" | `bisect_left` |
| „K nejmenších průběžně", „další nejbližší" | `heapq` |
