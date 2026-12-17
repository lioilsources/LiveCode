# Task 08 — Range sums (celý program, stdin → stdout)

**Časový limit: 15 minut** · HackerRank *Easy*, ale v režimu **prázdný program** · vzor: I/O kostra + prefix sums ·
[Go verze](../../../../hackerrank/tasks/08-full-program-range-sums/README.md)

Tahle úloha je algoritmicky triviální. Cvičí to, co na HackerRanku bolí nejvíc,
když nedostaneš stub: rychle **přečíst velký vstup, spočítat, vypsat naráz**.

## Zadání

The first line contains an integer `N`. The second line contains `N` integers
`a_1 … a_N`. The third line contains an integer `Q`. Each of the next `Q` lines
contains two integers `l r` (`1 ≤ l ≤ r ≤ N`). For each query print the sum
`a_l + … + a_r` on its own line.

### Constraints

- `1 ≤ N, Q ≤ 2·10^5`
- `-10^9 ≤ a_i ≤ 10^9`

### Sample Input

```
5
1 2 3 4 5
3
1 5
2 3
4 4
```

### Sample Output

```
15
5
4
```

## Jak je to tady postavené

`main.py` má `run(inp, out)` a dole `run(sys.stdin, sys.stdout)`. Test volá
`run` s `io.StringIO` — na HackerRanku bys psal rovnou `sys.stdin` a `print`,
ale oddělit logiku od stdin je zvyk, který se hodí i jinde (stejně jako
`Run(io.Reader, io.Writer)` v Go verzi).

```bash
uv run pytest hackerrank/tasks/08-full-program-range-sums
uv run python hackerrank/tasks/08-full-program-range-sums/main.py < hackerrank/tasks/08-full-program-range-sums/input.txt
```

## Na co si dát pozor

- **Čtení:** `tokens = iter(inp.read().split())` a pak `int(next(tokens))` —
  celý vstup naráz, token po tokenu, bez ohledu na řádky a `\r\n`. Je to přesná
  obdoba Go closure `next()` nad `bufio.Scanner` se `ScanWords`.
- **Zápis:** odpovědi sbírej do listu stringů a zapiš je jedním
  `out.write("\n".join(answers) + "\n")` (nebo jedním `print("\n".join(answers), file=out)`).
  Test počítá volání `write`, jako Go verze počítá `Write`: `print(x, file=out)`
  v cyklu jsou dvě volání na řádek a neprojde.
- 🧨 **`input()` + `print()` v jednom cyklu** je nejpomalejší kombinace, jakou
  můžeš napsat: `input()` před každým čtením flushne stdout, takže z každého
  `print` je syscall. Stejná úloha jako celý program, stdin i stdout
  přesměrované do souboru (lokálně, Python 3.13, jedno měření):

  | Čtení | Zápis | N = Q = 2·10^5 | N = Q = 10^6 |
  |---|---|---|---|
  | `input()` | `print()` v cyklu | 0,61 s | 3,1 s |
  | `input()` | jeden `write` | 0,25 s | 1,2 s |
  | `sys.stdin.readline` | `print()` v cyklu | 0,14 s | 0,67 s |
  | `sys.stdin.readline` | jeden `write` | 0,12 s | 0,58 s |
  | `sys.stdin.read().split()` | jeden `write` | 0,11 s | 0,52 s |

  V Go je nebufferovaný výstup jistý timeout. V Pythonu „jen" pěti- až
  šestinásobek — který ti ale sebere rezervu, jakmile je pomalý i výpočet.
- Součty jdou až k 2·10^14. V Go by stub s `[]int32` přetekl; Python int ne.
- Indexy jsou 1-based v zadání, 0-based v poli. S `pre` o `N + 1` prvcích je
  dotaz rovnou `pre[r] - pre[l - 1]` a nic nepřepočítáváš.
- 🧨 `sum(a[l - 1 : r])` na každý dotaz je `O(N·Q)` — slice je kopie a `sum`
  nový průchod. Na to je prefix.
- Debug výpisy jen na `sys.stderr` — v tomhle režimu je stdout tvoje odpověď.

```bash
uv run pytest hackerrank/tasks/08-full-program-range-sums            # tvoje řešení
uv run pytest hackerrank/tasks/08-full-program-range-sums/solution   # vzorové řešení
```
