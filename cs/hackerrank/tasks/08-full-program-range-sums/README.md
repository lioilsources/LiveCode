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

`RangeSums.cs` má `class Solution` s `public static void Main(string[] args)` —
přesně jako celý program na HackerRanku. Projekt má
`<GenerateProgramFile>false</GenerateProgramFile>`, jinak by test SDK
vygeneroval vlastní `Main`. Test podstrčí vstup a výstup přes
`Console.SetIn(new StringReader(...))` / `Console.SetOut(...)` a zavolá
`Solution.Main([])` — obdoba `Run(io.Reader, io.Writer)` z Go verze.
Proto čti z `Console.In` a piš do `Console.Out`.

```bash
cd cs
dotnet test hackerrank/tasks/08-full-program-range-sums
dotnet run --project hackerrank/tasks/08-full-program-range-sums < hackerrank/tasks/08-full-program-range-sums/input.txt
```

## Na co si dát pozor

- **Čtení:** `var t = Console.In.ReadToEnd().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);`
  a `int.Parse(t[k++])` — celý vstup naráz, token po tokenu, bez ohledu na
  řádky a `\r\n`. Přesná obdoba Go closure `next()` nad `bufio.Scanner`
  se `ScanWords`.
- 🧨 Stub HackerRanku čte `Console.ReadLine().TrimEnd().Split(' ')`.
  `ReadLine()` vrací `string?` (na konci vstupu `null`), takže s nullable
  warningy píšeš `Console.ReadLine()!` nebo `?? ""`. A `Split(' ')` na dvou
  mezerách za sebou vrátí prázdný token, na kterém `int.Parse` spadne.
- **Zápis:** odpovědi skládej do `StringBuilder` a vypiš **jednou**:
  `Console.Out.Write(sb)`. Test počítá volání `Write`, jako Go verze počítá
  `Write` a Python verze `write`: `Console.WriteLine` v cyklu neprojde.
- 🧨 **`Console.WriteLine` v cyklu je nejpomalejší, co můžeš napsat.**
  `Console.Out` má `AutoFlush = true`, takže každý řádek je samostatný
  syscall. Stejná úloha, `N = Q = 10^6`, stdin i stdout přesměrované do
  souboru (lokálně, .NET 10, Debug build, dvě měření):

  | Čtení | Zápis | `N = Q = 10^6` |
  |---|---|---|
  | `Console.ReadLine()` | `Console.WriteLine` v cyklu | 3,2–3,8 s |
  | `Console.ReadLine()` | `StringBuilder` + jeden `Write` | 0,46–0,55 s |
  | `Console.In.ReadToEnd().Split(...)` | `StringBuilder` + jeden `Write` | 0,46 s |
  | `StreamReader(Console.OpenStandardInput())` | `StreamWriter(Console.OpenStandardOutput())` | 0,29–0,32 s |

  Poslední řádek je nejrychlejší kostra pro HackerRank: vlastní bufferovaný
  `StreamWriter` bez autoflush (nezapomeň ho `using`/`Flush()`, jinak výstup
  zmizí — totéž jako zapomenutý `Flush` u Go `bufio.Writer`). Jde ale mimo
  `Console.SetIn/SetOut`, takže v tomhle repu by ho test neviděl.
- Součty jdou až k `2·10^14`. `int[] pre` tiše přeteče; prefixy vždy `long`.
- Indexy jsou 1-based v zadání, 0-based v poli. S `pre` o `N + 1` prvcích je
  dotaz rovnou `pre[r] - pre[l - 1]` a nic nepřepočítáváš.
- 🧨 `a.Skip(l - 1).Take(r - l + 1).Sum()` na každý dotaz je `O(N·Q)` a `Sum()`
  nad `int` navíc hodí `OverflowException` (LINQ `Sum` je `checked`).
- Debug výpisy jen na `Console.Error` — v tomhle režimu je stdout tvoje odpověď.

Vzorové řešení na `input.txt` vypíše:

```
15
5
4
```
