# Track C v C# — HackerRank (online screening)

> C# verze [Tracku C](../../hackerrank/README.md): **stejných 8 drillů a
> 8 úloh, stejná zadání** jako v Go a [Pythonu](../../py/hackerrank/README.md),
> takže jednu úlohu vyřešíš ve třech jazycích a porovnáš. Algoritmy už umíš.
> Tady trénuješ, **co je v C# jinak**: jak vypadá stub, kde `int` tiše
> přeteče, kde rozhoduje kultura, a co je pomalé, i když to vypadá jako jeden řádek.

**Jazyková úroveň:** verzi .NET a C# na HackerRanku předem neznáš a liší se
podle platformy a doby (setkáš se se staršími i novými). Všechno tady je psané
pro **.NET 10 / C# 14**. Kde to záleží na verzi (`PriorityQueue`, collection
expressions `[1, 2]`, `CollectionsMarshal`), říká to tabulka v
[cheatsheetu](../cheatsheet/CS_ALGO_CHEATSHEET.md#verze). První věc v editoru je
proto zjistit verzi (viz níže).

## 1. Jak test typicky vypadá

Formát je stejný jako v Go (60–90 minut, 2–3 úlohy, skryté testy, částečné
body, režim „doplň funkci" vs „celý program", REST API úloha, proctoring) —
přečti si [sekci 1 v Go README](../../hackerrank/README.md#1-jak-test-typicky-vypadá).
Liší se stub.

### C# stub, který dostaneš (režim „doplň funkci")

Zkrácená, okomentovaná verze toho, co HackerRank typicky generuje (přesná
podoba se mezi úlohami liší):

```csharp
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using System;                                       // + pár dalších; implicitní usings nepočítej

class Result
{
    /*
     * Complete the 'countPairs' function below.
     *
     * The function is expected to return an INTEGER.
     * The function accepts following parameters:
     *  1. INTEGER_ARRAY arr
     *  2. INTEGER k
     */

    public static int countPairs(List<int> arr, int k)    // ← TVOJE práce je jen tohle
    {

    }
}

class Solution
{
    public static void Main(string[] args)
    {
        // výstup jde do souboru, ne na stdout
        TextWriter textWriter = new StreamWriter(@System.Environment.GetEnvironmentVariable("OUTPUT_PATH"), true);

        string[] firstMultipleInput = Console.ReadLine().TrimEnd().Split(' ');
        int n = Convert.ToInt32(firstMultipleInput[0]);
        int k = Convert.ToInt32(firstMultipleInput[1]);

        List<int> arr = Console.ReadLine().TrimEnd().Split(' ').ToList()
            .Select(arrTemp => Convert.ToInt32(arrTemp)).ToList();

        int result = Result.countPairs(arr, k);

        textWriter.WriteLine(result);
        textWriter.Flush();
        textWriter.Close();
    }
}
```

Co z toho plyne:

- **„INTEGER" = `int` (32 bitů).** Parametr i návratový typ jsou `int`, takže
  stejná past jako v Go: mezivýpočty, které přetečou, musíš sám vést v `long`.
  „LONG_INTEGER" v komentáři znamená `long` v podpisu.
- **Jméno metody a parametry neměň** (`countPairs`, camelCase, `List<int>`) —
  volá ji `Main`, na který nesaháš. Pomocné metody piš vedle do `Result`
  (`private static`), pomocné typy (record, třída) pod něj.
- Prázdné tělo metody **se nezkompiluje** (CS0161: not all code paths return
  a value). Začni řádkem `return 0;`, ať běží ukázkové testy.
- Stub vypíše usings ručně a na implicitní usings nespoléhej. Pro
  `CollectionsMarshal` si dopiš `using System.Runtime.InteropServices;`,
  pro `StringBuilder` je tam `System.Text`.
- **Nullable.** `Console.ReadLine()` vrací `string?` (na konci vstupu `null`).
  Se zapnutými nullable reference types dá stub sám warningy CS8602
  (dereference of a possibly null reference) a CS8604 — to jsou jen warningy,
  build projde. Ve vlastním kódu `Console.ReadLine()!` nebo `?? ""`.
- **`TrimEnd().Split(' ')`** zvládne `\r\n` (TrimEnd ořízne `\r`), ale ne dvě
  mezery za sebou: vznikne prázdný token a `Convert.ToInt32("")` hodí
  `FormatException`. Ve stubu je to jejich kód; ve vlastním čtení
  `Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)`.
- Debug vždycky na **stderr**: `Console.Error.WriteLine(x)`. V režimu „celý
  program" je stdout tvoje odpověď a `Console.WriteLine` navíc ti shodí testy.
- **První věc v editoru:** do metody napiš
  `Console.Error.WriteLine(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);`
  a dej *Run Code*. Pod .NET 6 nemáš `PriorityQueue` ani `GetValueRefOrAddDefault`,
  pod .NET 8 (C# 12) collection expressions.

## 2. Strategie na 90 minut

Šest kroků z [Go README](../../hackerrank/README.md#2-strategie-na-90-minut)
platí beze změny: přečti všechny úlohy, constraints dřív než příklady, nejdřív
správně a submit, vlastní testy na hranice, po 20 minutách jdi dál, na konci
zkontroluj submit u každé úlohy. V C# k tomu přidej dvě pravidla:

**C# je rychlý jako Go, takže tabulka složitostí platí jako v Go.** Lokálně
(Debug build) dva vnořené cykly udělají kolem `4·10^8` iterací za vteřinu.
Rozdíl dělá start: JIT a runtime spolknou desítky milisekund, na výsledku nic
nezmění.

| n do | Cílová složitost | Typicky | V C# |
|------|------------------|---------|------|
| 10–20 | `O(2^n)`, `O(n!)` | brute force, backtracking | rekurze je tu OK (hloubka n) |
| 10³ | `O(n²)` | dva vnořené cykly | 10^6 kroků, nic |
| 10⁵ | `O(n log n)`, `O(n)` | sort, `Dictionary`, two pointers, prefix sums | `O(n²)` = 10^10 → timeout (naměřeno: 10^5 vnořeně 12,8 s) |
| 10⁶ | `O(n log n)`, `O(n)` | totéž | pozor na I/O (`Console.WriteLine` v cyklu 3+ s) a LINQ v nejvnitřnějším cyklu |
| 10⁹+ | `O(log n)`, `O(1)` | matematika, binary search na odpovědi | výsledky v `long` |

**Druhé pravidlo: u každého `+` a `*` se zeptej, jestli se vejde do `int`.**
C# přetéká tiše (`int.MaxValue + 1 == int.MinValue`) a na rozdíl od Go tě
nachytá i tam, kde typ vidíš: `long x = a + b;` sečte v `int` a rozšíří až
výsledek.

## 3. C# pasti, které na HackerRanku stojí body

| Past | Projev | Fix |
|------|--------|-----|
| `int` přetečení | tichý špatný výsledek (součty, `x + k`, `a * b`) | `long` od začátku; `(long)a + b`; `checked { }` při ladění |
| `long x = a + b` s `int` operandy | přeteče **před** přiřazením | přetypuj operand: `(long)a + b` |
| comparer `(a, b) => a - b` | přeteče u velkých/záporných čísel → špatné pořadí nebo `InvalidOperationException` | `a.CompareTo(b)` |
| „nekonečno" `int.MaxValue` v DP | `inf + 1 == int.MinValue` vyhraje každé `min` | `inf = amount + 1`, nebo test před `+ 1` |
| `Console.WriteLine` v cyklu | `Console.Out` má autoflush → syscall na řádek; 10^6 řádků 3,2–3,8 s proti 0,46 s | `StringBuilder` + jeden `Console.Out.Write(sb)` |
| `Split(' ')` | prázdné tokeny na dvou mezerách, tab nerozdělí | `Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)` |
| `Console.ReadLine()` je `string?` | warning CS8602; `null` na konci vstupu | `!` když víš, že řádek je; `?? ""` |
| `List.Contains`, `IndexOf`, `Remove(x)`, `RemoveAt(0)` | `O(n)` na volání → `O(n²)` | `HashSet`, `Dictionary`, `Queue` |
| LINQ v cyklu (`Count(...)`, `Skip/Take/Sum`, `ToList()`) | `O(n)` na volání, alokace | počítej jednou předem (`Dictionary`, prefix) |
| `Enumerable.Sum()` nad `int` | `OverflowException` (LINQ `Sum` je `checked`) | `Sum(x => (long)x)` |
| `dict[key]` na chybějícím klíči | `KeyNotFoundException` (Go mapa vrátí 0) | `GetValueOrDefault`, `TryGetValue` |
| pořadí `Dictionary` | „pořadí vložení", dokud nic nesmažeš — negarantované; po `Remove` se díry plní novými klíči | řaď explicitně, tie-break v klíči |
| řazení stringů | `OrderBy(s => s)`, `List<string>.Sort()`, `CompareTo` jsou **kulturní** (`"abe" < "Zed"`) | `StringComparer.Ordinal`, `string.CompareOrdinal` |
| `ToLower()` / `ToUpper()` | závisí na kultuře (turecké `I` → `ı`) | `ToLowerInvariant()` |
| `char` není znak | emoji = 2 `char` (surrogate pair), `s.Length` počítá UTF-16 | `s.EnumerateRunes()`, `Rune` |
| `List<T>.Sort` | na místě (mění vstup) a **nestabilní** | kopie `ToList()`; stabilní `OrderBy().ThenBy()` |
| `Array.BinarySearch` s duplicitami | vrátí **libovolný** index shody, ne první; nenalezeno = záporné `~index` | vlastní lower bound (cheatsheet §9) |
| rekurze hloubky 10^4–10^5+ | „Stack overflow." = pád procesu, nejde chytit | iterativně: BFS s `Queue`, DP tabulkou, vlastní `Stack` |
| `-7 / 2`, `-7 % 2` | `-3` a `-1` jako v Go (k nule); `%` může být záporné | kladné modulo: `((a % m) + m) % m` |
| `Math.Round(2.5)` | `2` (banker's rounding, k sudému) | `Math.Round(x, MidpointRounding.AwayFromZero)` |
| `1 << 32` | `1` — posun se bere modulo 32 | `1L << 32` |
| `struct` v `List` | `list[i].X = 5` nejde (CS1612), indexer vrací kopii | `record`/`class`, nebo celý prvek přepiš |
| změněný podpis metody ve stubu | spadnou všechny testy | jméno a parametry nech být |
| debug `Console.WriteLine` | v režimu „celý program" špatná odpověď | `Console.Error.WriteLine` |

🧨 **„Stack overflow." nejde chytit ani obejít konfigurací v kódu.** Hlavní
vlákno má na Linuxu a macOS obvykle 8 MB, vlákna thread poolu (kde běží
i testy) kolem 1,5 MB: lokálně rekurze s triviálním rámcem prošla 30 000
zanořeními na thread poolu, 50 000 už ne. Zásobník jde zvětšit jen novým
vláknem (`new Thread(Run, 256 * 1024 * 1024)`) — funguje, ale na pohovoru to
vypadá jako záplata. Piš iterativně.

**Co z Python seznamu odpadá:** záporný index (C# hodí výjimku), `/` jako
float (`7 / 2 == 3` jako v Go), mutable default argumenty, `sorted` vs `sort`
vracející `None`. **Co přibývá proti Go:** kultura ve stringových operacích,
LINQ jako skrytá složitost, nullable warningy, pád procesu při hluboké rekurzi
(Go zásobník roste).

> Věta na pohovor: **„V C# hlídám tři věci: `int` přetečení — počítám v `long`,
> řazení stringů — vždy `StringComparer.Ordinal`, a výstup — jeden
> `StringBuilder` místo `Console.WriteLine` v cyklu."**

## 4. Jak trénovat (pořadí)

1. **[`cheatsheet/CS_ALGO_CHEATSHEET.md`](../cheatsheet/CS_ALGO_CHEATSHEET.md)** —
   přečti jednou. Zavři.
2. **[`hackerrank/drills/`](drills/README.md)** — 8 mikro-drillů na vzory, každý
   do 3–5 minut, z prázdné stránky. Napsat, smazat, napsat znovu.
3. **[`hackerrank/tasks/`](tasks/README.md)** — 8 úloh na čas ve formátu
   HackerRanku. Řeš se stopkami. Vzorové řešení v `solution/` otevři **až po pokusu**.
4. Úlohu, kterou máš hotovou v Go, napiš v C# bez koukání do Go řešení a
   pak je porovnej: co je stejné (`int` přetečení, typy, rychlost) a co
   přibylo (kultura, LINQ, nullable, `Rune`).
5. Den před testem: drilly naslepo, jeden průchod. Nic nového neučit.

```bash
cd cs
dotnet test hackerrank/drills/01-read-ints                # jeden drill
dotnet test hackerrank/tasks/01-pairs-with-diff           # jedna úloha (tvoje řešení)
dotnet test hackerrank/tasks/01-pairs-with-diff/solution  # vzorové řešení
bin/test hackerrank                                       # všechno (neřešené drilly ohlásí chybu kompilace)
```

Testy s velkým vstupem mají limit 2 s. Když test běží déle než pár vteřin,
zmáčkni Ctrl+C: to je tvůj *timeout* a složitost je špatně. Když `dotnet test`
ohlásí, že test host skončil („The active test run was aborted"), máš
hlubokou rekurzi.

## 5. Checklist těsně před testem

- [ ] Umím napsat čtení `n` + `n` čísel ze stdin bez přemýšlení:
      `Console.In.ReadToEnd().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)`
      a `int.Parse(t[k++])` (drill 01, úloha 08).
- [ ] Výstup skládám do `StringBuilder` a píšu jedním `Console.Out.Write(sb)` (úloha 08).
- [ ] Součty, rozdíly a součiny vedu v `long`; v compareru `CompareTo`, ne mínus
      (drilly 03–05, úlohy 01, 04, 06).
- [ ] Umím `OrderByDescending(...).ThenBy(..., StringComparer.Ordinal)` i
      `list.Sort((a, b) => ...)` naslepo (drill 06, úloha 03).
- [ ] Vím, že `List.Contains`, `RemoveAt(0)` a LINQ v cyklu jsou `O(n)` →
      `HashSet`, `Queue`, `Dictionary` (drilly 01, 02, 08, úloha 01).
- [ ] Umím BFS na mřížce s `Queue<(int, int)>` a `int[,]`, s kontrolou hranic a
      bez rekurze (drill 08, úloha 05).
- [ ] Umím stránkované volání REST API přes `HttpClient.GetFromJsonAsync` +
      `[JsonPropertyName]` + `Uri.EscapeDataString` (úloha 07).
- [ ] První krok v editoru: vypsat `RuntimeInformation.FrameworkDescription`
      na `Console.Error`. Debug jde na stderr.
- [ ] Podpis metody ve stubu neměním, začnu `return 0;`. Submitnu každou úlohu,
      i nehotovou.
