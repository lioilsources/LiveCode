# Cheatsheet — algoritmické vzory pro HackerRank v C#

C# verze [`cheatsheet/ALGO_CHEATSHEET.md`](../../cheatsheet/ALGO_CHEATSHEET.md)
a [`py/cheatsheet/PY_ALGO_CHEATSHEET.md`](../../py/cheatsheet/PY_ALGO_CHEATSHEET.md);
sekce 0–14 mají stejná čísla, ať si vzor porovnáš ve všech jazycích. Každý vzor
odpovídá jednomu drillu v [`hackerrank/drills/`](../hackerrank/drills/README.md).

Psáno pro .NET 10 / C# 14 v metodách třídy `Result` (stub HackerRanku). Výsledky
v komentářích (`// == …`) jsou ověřené spuštěním.

## Verze

Verzi .NET na HackerRanku předem neznáš. Zjisti ji hned:
`Console.Error.WriteLine(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);`

| Když chybí | Od verze | Místo toho |
|---|---|---|
| `PriorityQueue<TElement, TPriority>` | .NET 6 | `SortedSet<(int Prio, int Id)>` s unikátním `Id` (duplicity set zahodí) |
| `CollectionsMarshal.GetValueRefOrAddDefault` | .NET 6 | `d[k] = d.GetValueOrDefault(k) + 1` |
| `MaxBy` / `MinBy`, `DistinctBy`, `Chunk` | .NET 6 | `OrderByDescending(...).First()`, `GroupBy(...).Select(g => g.First())` |
| `Order()` / `OrderDescending()` | .NET 7 | `OrderBy(x => x)` |
| `CountBy`, `Index()` | .NET 9 | `GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count())`, `Select((x, i) => …)` |
| collection expressions `[1, 2]`, primary constructors tříd | C# 12 / .NET 8 | `new List<int> { 1, 2 }`, `new[] { 1, 2 }`, klasický konstruktor |
| raw string literals `"""…"""`, `required` | C# 11 / .NET 7 | běžné stringy |
| `record struct`, `global using` | C# 10 / .NET 6 | `struct`, usings v souboru |
| `record`, `init`, `new()` bez typu | C# 9 / .NET 5 | `class` s konstruktorem, plný `new List<int>()` |

Indexy od konce `^1`, rozsahy `[1..]`, switch expression a `??=` jsou od C# 8
(.NET Core 3.0) — ty máš skoro jistě.

## 0. I/O kostra (režim „celý program")

```csharp
using System.Text;

class Solution
{
    public static void Main(string[] args)
    {
        // celý vstup naráz, tokeny přes libovolný whitespace (≈ ScanWords); \r\n nevadí
        var t = Console.In.ReadToEnd().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        int k = 0;                                   // t[k++] = Go closure next()
        int n = int.Parse(t[k++]);
        var arr = new int[n];
        for (int i = 0; i < n; i++) arr[i] = int.Parse(t[k++]);

        var sb = new StringBuilder();                // výstup skládej…
        sb.Append(arr.Sum(x => (long)x)).Append('\n');
        Console.Out.Write(sb);                       // …a vypiš JEDNOU (≈ bufio.Writer + Flush)
    }
}
```

Nejrychlejší varianta (vlastní buffery bez autoflush), když čteš po řádcích:

```csharp
using var reader = new StreamReader(Console.OpenStandardInput(), bufferSize: 1 << 16);
using var writer = new StreamWriter(Console.OpenStandardOutput(), bufferSize: 1 << 16);
int n = int.Parse(reader.ReadLine()!);               // ReadLine vrací string? — `!`, když řádek určitě je
var arr = reader.ReadLine()!.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
writer.WriteLine(arr.Length);                        // `using` na konci zavolá Flush; bez něj výstup zmizí
```

- Řádek s textem (mezery uvnitř): `string title = Console.ReadLine()!.TrimEnd('\r');`
- Debug: `Console.Error.WriteLine($"x = {x}");` — **nikdy** na stdout.
- 🧨 `Console.WriteLine` v cyklu: `Console.Out` má autoflush, každý řádek je
  syscall. `N = Q = 10^6` naměřeno 3,2–3,8 s proti 0,46 s se `StringBuilder`em
  (viz úloha 08).
- 🧨 `tokens.RemoveAt(0)` / `ToList()` + `First()` + odebrání není `next()`:
  je `O(n)`. Vždycky index `k++`.
- 🚀 `Span<T>` a `stackalloc` v jednom odstavci: `ReadOnlySpan<char>` je okno
  do stringu bez kopie (`line.AsSpan(start, len)`), `int.Parse` ho bere přímo,
  takže čtení čísel jde bez alokace podřetězců; `Span<int> buf = stackalloc int[64];`
  je malé pole na zásobníku. Na HackerRanku to skoro nikdy nerozhoduje —
  `Split` + `int.Parse` na 10^6 tokenech stihne pod půl vteřiny. Zmiň to na
  pohovoru jako „vím, kde bych ubral alokace", piš to jen když měříš.

## 1. Čísla a přetečení

```csharp
int big = int.MaxValue;
int wrapped = big + 1;                     // == int.MinValue — TICHÉ přetečení jako v Go
long wrong = big + big;                    // == -2 — sečte se v int, rozšíří se až výsledek!
long right = (long)big + big;              // == 4294967294 — přetypuj OPERAND
// checked { int x = big + 1; }            // → OverflowException; na ladění, nebo celý projekt <CheckForOverflowUnderflow>
long inf = long.MaxValue / 2;              // „nekonečno", ke kterému jde ještě přičítat

int q = -7 / 2;                            // == -3 (k nule, jako Go)
int r = -7 % 2;                            // == -1 (znaménko dělence, jako Go)
int mod = ((-7 % 3) + 3) % 3;              // == 2 — kladné modulo
var (quot, rem) = Math.DivRem(17, 5);      // (3, 2)
int ceil = (7 + 2 - 1) / 2;                // == 4 — ceil bez double (pro kladná čísla)
double half = 7 / 2.0;                     // == 3.5; 7 / 2 == 3 (celočíselně, když jsou oba int)
double rounded = Math.Round(2.5);          // == 2 ⚠️ banker's rounding (k sudému)
double school = Math.Round(2.5, MidpointRounding.AwayFromZero);   // == 3
bool eq = 0.1 + 0.2 == 0.3;                // false — peníze v centech (long) nebo decimal
int shifted = 1 << 32;                     // == 1 ⚠️ posun se bere modulo 32; 1L << 32 je 4294967296
// Math.Abs(int.MinValue)                  // → OverflowException
```

Velká čísla bez limitu: `System.Numerics.BigInteger` (`BigInteger.Pow(2, 100)`,
`BigInteger.ModPow(2, 10, 1000) == 24`). `Math.Pow` vrací `double` — na celá
čísla nad `2^53` nepoužívej.

## 2. Řetězce

```csharp
string s = "čočka";
int len = s.Length;                        // == 5 — UTF-16 code units; čeština se vejde do jednoho char
int bytes = Encoding.UTF8.GetByteCount(s); // == 7 (Go len(s))
int emoji = "a😀".Length;                  // == 3 ⚠️ emoji = surrogate pair = 2 chary
int runes = "a😀".EnumerateRunes().Count();// == 2 — Rune je Go rune (code point)
char c = s[0];                             // 'č' — char je hodnota, ne string
int code = 'a';                            // == 97 (implicitní převod char → int)
char next = (char)('a' + 2);               // == 'c' (int → char chce přetypování)
int digit = '7' - '0';                     // == 7
string rev = new string(s.Reverse().ToArray());   // "akčoč"

char[] chars = s.ToCharArray();            // string je NEMĚNNÝ (s[0] = 'k' je CS0200) → char[]…
chars[0] = 'k';
string back = new string(chars);           // …a zpátky: "kočka"
var sb = new StringBuilder();              // skládání v cyklu vždy StringBuilder, ne += (O(n²))
sb.Append("a").Append(42).Append('\n');

string[] f = "a b  c".Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);   // ["a","b","c"] (≈ strings.Fields)
string[] g = "1  2".Split(' ');            // ["1", "", "2"] ⚠️ prázdný token
string trimmed = " x \r\n".Trim();         // "x"
string lower = "GO".ToLowerInvariant();    // ⚠️ ne ToLower(): v tr-TR je "I".ToLower() == "ı"
string joined = string.Join('-', ["a", "b"]);     // "a-b"
string sub = "abc"[1..];                   // "bc"; "abc"[^1] == 'c'
int n = int.Parse(" 42\r");                // == 42 — okolní whitespace vadí jen uvnitř; int.Parse("") → FormatException
string anagramKey = string.Concat("listen".Order());   // "eilnst"
string money = 3.14159.ToString("F2", CultureInfo.InvariantCulture);  // "3.14" ⚠️ bez Invariant může být "3,14"
string padded = 5.ToString("D3");          // "005"
```

🧨 **Porovnání stringů je ve výchozím stavu kulturní.** `CompareTo`,
`string.Compare`, `OrderBy(s => s)` a `List<string>.Sort()` dají
`a-b, ab, abe, bob, é, f, Zed`; ordinálně (Go `<`) je to
`Zed, a-b, ab, abe, bob, f, é`. Na HackerRanku chceš skoro vždy
`StringComparer.Ordinal` / `string.CompareOrdinal`. `==` a `Equals` jsou
ordinální, past je jen v řazení a `Compare`.

## 3. Dictionary / HashSet — počítání a deterministický výstup

```csharp
using System.Runtime.InteropServices;

string[] words = ["b", "a", "b", "c", "a", "b"];
var cnt = new Dictionary<string, int>();
foreach (var w in words)
    cnt[w] = cnt.GetValueOrDefault(w) + 1;            // dva lookupy; cnt[w]++ na novém klíči = KeyNotFoundException
foreach (var w in words)
    CollectionsMarshal.GetValueRefOrAddDefault(cnt, w, out _)++;   // jeden lookup, ref na hodnotu

if (cnt.TryGetValue("zzz", out var v)) { }            // „comma ok" z Go: v == 0, vrací false

var groups = new Dictionary<char, List<string>>();    // seskupování: klíč → list
foreach (var w in words)
{
    ref var list = ref CollectionsMarshal.GetValueRefOrAddDefault(groups, w[0], out _);
    list ??= [];
    list.Add(w);
}
var byFirst = words.GroupBy(w => w[0]).ToDictionary(gr => gr.Key, gr => gr.ToList());   // totéž přes LINQ
var counts = words.CountBy(w => w);                   // .NET 9: (klíč, počet) bez GroupBy

// pořadí Dictionary: „pořadí vložení", DOKUD nic nesmažeš — po Remove se díra zaplní novým klíčem.
// Negarantované dokumentací → pro výstup vždy řaď explicitně:
var ranked = cnt.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal).ToList();

var seen = new HashSet<int>();
if (seen.Add(5)) { }                                  // Add vrací false, když už tam byl — test + vložení v jednom
var cells = new HashSet<(int, int)> { (1, 2) };       // ValueTuple má rovnost i hash → jde jako klíč
```

🧨 `GroupBy(x => x).OrderByDescending(g => g.Count()).First()` při shodě
vrátí hodnotu, která byla v datech **první** (GroupBy drží pořadí výskytu,
OrderBy je stabilní). Tie-break musíš dopsat `ThenBy`.

## 4. Řazení s víc klíči

```csharp
record Player(string Name, int Score);

List<Player> players = [new("bob", 50), new("alice", 70), new("abe", 50)];

var ranked = players                                  // LINQ: NOVÝ list, stabilní řazení
    .OrderByDescending(p => p.Score)
    .ThenBy(p => p.Name, StringComparer.Ordinal)      // ⚠️ bez comparera kulturní řazení
    .ToList();                                        // alice, abe, bob

var copy = players.ToList();                          // List.Sort řadí NA MÍSTĚ → nejdřív kopie
copy.Sort((a, b) => a.Score != b.Score
    ? b.Score.CompareTo(a.Score)                      // sestupně: prohoď a a b
    : string.CompareOrdinal(a.Name, b.Name));

int[] arr = [5, 1, 4];
Array.Sort(arr);                                      // pole na místě; Array.Sort(arr, (a, b) => b.CompareTo(a)) sestupně
var top2 = arr.OrderDescending().Take(2).ToArray();   // Take za koncem nevadí
var byNum = new[] { "10", "9", "2" }.OrderBy(int.Parse);   // 2, 9, 10 (bez klíče: "10" < "2")
```

🧨 `(a, b) => a - b` jako comparer přeteče: `int.MaxValue - (-3)` je záporné.
Naměřeno: `[int.MinValue, 5, int.MaxValue, -3]` se seřadí na
`5, 2147483647, -2147483648, -3`. Vždy `a.CompareTo(b)`.
⚠️ `List<T>.Sort` a `Array.Sort` jsou **nestabilní**; `OrderBy` je stabilní.
⚠️ Tuple jako klíč `(-p.Score, p.Name)` porovná `Name` výchozím, tedy
**kulturním** comparerem.

## 5. Two pointers (seřazené pole)

```csharp
public static (int I, int J)? PairWithSum(int[] a, int target)   // a je vzestupně seřazené
{
    int i = 0, j = a.Length - 1;
    while (i < j)
    {
        long s = (long)a[i] + a[j];                   // ⚠️ int + int přeteče
        if (s == target) return (i, j);
        if (s < target) i++;
        else j--;
    }
    return null;
}
```

## 6. Sliding window

```csharp
public static long? MaxWindowSum(int[] a, int k)      // pevná šířka k
{
    if (k <= 0 || k > a.Length) return null;
    long cur = 0;
    for (int i = 0; i < k; i++) cur += a[i];
    long best = cur;                                  // ne 0 — pole může být celé záporné
    for (int i = k; i < a.Length; i++)
    {
        cur += a[i];                                  // jeden vstoupí…
        cur -= a[i - k];                              // …jeden odejde (a[i] - a[i - k] v int by přeteklo)
        best = Math.Max(best, cur);
    }
    return best;
}

public static int LongestUnique(string s)             // proměnná šířka: nejdelší úsek bez opakování
{
    var last = new Dictionary<Rune, int>();           // znak → poslední index (Rune: emoji je 1 znak)
    int best = 0, left = 0, right = 0;
    foreach (var ch in s.EnumerateRunes())            // pravý okraj roste vždy
    {
        if (last.TryGetValue(ch, out var prev) && prev >= left)   // ⚠️ `>= left`: výskyt před oknem nepočítej ("abba")
            left = prev + 1;                          // levý okraj jen doprava
        last[ch] = right;
        best = Math.Max(best, right - left + 1);
        right++;
    }
    return best;
}
```

🧨 `Enumerable.Range(0, n - k + 1).Max(i => a.Skip(i).Take(k).Sum())` je
`O(n·k)` — a `Sum()` nad `int` je `checked`, takže na velkých číslech hodí
`OverflowException`.

## 7. Prefix sums (dotazy na součet intervalu v O(1))

```csharp
int[] a = [3, -1, 4, 1, 5];
var pre = new long[a.Length + 1];                     // pre[i] = součet a[0..i-1]; long, ať nepřeteče
for (int i = 0; i < a.Length; i++) pre[i + 1] = pre[i] + a[i];

long s = pre[3 + 1] - pre[1];                         // == 4: součet a[1..3] včetně, 0-based: pre[r + 1] - pre[l]
// 1-based dotaz [l, r] ze zadání: pre[r] - pre[l - 1]
```

🧨 Bez té `+ 1` sáhneš pro `l == 0` na `pre[-1]` → `IndexOutOfRangeException`.

## 8. Zásobník

```csharp
public static bool Balanced(string s)
{
    var stack = new Stack<char>();
    foreach (var ch in s)
    {
        if (ch is '(' or '[' or '{') { stack.Push(ch); continue; }   // peek je stack.Peek()
        char open = ch switch { ')' => '(', ']' => '[', _ => '{' };
        if (!stack.TryPop(out var top) || top != open)               // ⚠️ Pop() z prázdného = InvalidOperationException
            return false;
    }
    return stack.Count == 0;
}
```

## 9. Binary search

```csharp
int[] a = [1, 3, 3, 5, 8];
int i = Array.BinarySearch(a, 3);                     // == 2 ⚠️ LIBOVOLNÝ index shody, ne první
int j = Array.BinarySearch(a, 4);                     // == -4 → nenalezeno; ~j == 3 je místo pro vložení
// List<T>.BinarySearch se chová stejně.

static int LowerBound(int[] a, int x)                 // první index s a[i] >= x (≈ sort.SearchInts, bisect_left)
{
    int lo = 0, hi = a.Length;
    while (lo < hi)
    {
        int mid = lo + (hi - lo) / 2;                 // ne (lo + hi) / 2 — u velkých lo, hi přeteče
        if (a[mid] < x) lo = mid + 1;
        else hi = mid;
    }
    return lo;
}
// LowerBound(a, 3) == 1, LowerBound(a, 4) == 3, LowerBound(a, 9) == 5
// počet výskytů x: LowerBound(a, x + 1) - LowerBound(a, x)

static long FirstTrue(long lo, long hi, Func<long, bool> ok)   // „binary search na odpovědi": nejmenší v z [lo, hi], kde ok(v)
{
    while (lo < hi)
    {
        long mid = lo + (hi - lo) / 2;
        if (ok(mid)) hi = mid;
        else lo = mid + 1;
    }
    return lo;
}
```

Seřazená množina s dotazy „nejbližší větší": `SortedSet<int>` —
`set.GetViewBetween(lo, hi)`, `set.Min`, `set.Max`.

## 10. BFS na mřížce (nejkratší cesta, počet komponent)

```csharp
public static int[,] Bfs(string[] grid, (int R, int C) start)   // '#' je zeď
{
    int rows = grid.Length, cols = grid[0].Length;
    var dist = new int[rows, cols];                   // obdélníkové pole: jeden new, index dist[r, c]
    for (int r = 0; r < rows; r++)
        for (int c = 0; c < cols; c++) dist[r, c] = -1;
    dist[start.R, start.C] = 0;
    var queue = new Queue<(int R, int C)>();
    queue.Enqueue(start);
    (int, int)[] dirs = [(-1, 0), (1, 0), (0, -1), (0, 1)];
    while (queue.Count > 0)
    {
        var (r, c) = queue.Dequeue();                 // O(1); List.RemoveAt(0) je O(n)
        foreach (var (dr, dc) in dirs)
        {
            int nr = r + dr, nc = c + dc;
            if (nr < 0 || nr >= rows || nc < 0 || nc >= cols) continue;   // hranice PRVNÍ
            if (grid[nr][nc] == '#' || dist[nr, nc] != -1) continue;
            dist[nr, nc] = dist[r, c] + 1;
            queue.Enqueue((nr, nc));
        }
    }
    return dist;                                      // -1 = nedosažitelné
}
```

Počet ostrovů = pro každou nenavštívenou `'1'` spusť BFS a přičti 1.
`int[][]` (jagged) potřebuje `new int[rows][]` a pak každý řádek zvlášť.
🧨 Rekurzivní DFS: vlákna thread poolu mají ~1,5 MB zásobníku, lokálně
prošlo 30 000 zanoření, 50 000 skončilo „Stack overflow." a pádem procesu.
Mřížka 1000×1000 je 10^6.

## 11. DP (1D)

```csharp
public static int MinCoins(int[] coins, int amount)  // dp[x] = min. počet mincí na částku x
{
    int inf = amount + 1;                             // „nekonečno", které nepřeteče (int.MaxValue + 1 by přeteklo)
    var dp = new int[amount + 1];
    Array.Fill(dp, inf);
    dp[0] = 0;
    for (int x = 1; x <= amount; x++)
        foreach (var c in coins)
            if (c <= x && dp[x - c] + 1 < dp[x])
                dp[x] = dp[x - c] + 1;
    return dp[amount] == inf ? -1 : dp[amount];
}

public static long Kadane(int[] a)                    // max součet souvislého podpole
{
    long best = a[0], cur = a[0];
    for (int i = 1; i < a.Length; i++)
    {
        cur = Math.Max(a[i], cur + a[i]);
        best = Math.Max(best, cur);
    }
    return best;
}

static readonly Dictionary<int, long> Memo = [];      // top-down: rekurze + cache
static long Ways(int n) =>                            // počet způsobů, jak vyjít n schodů po 1 nebo 2
    n <= 1 ? 1 : Memo.TryGetValue(n, out var v) ? v : Memo[n] = Ways(n - 1) + Ways(n - 2);
```

🧨 Memoizace nezruší hloubku rekurze: `Ways(100_000)` je 10^5 zanoření →
„Stack overflow.". Velké `n` piš tabulkou zdola. A `static` cache si pamatuje
data mezi voláními — když stub volá metodu pro `t` testovacích případů
s jinými vstupy, vyčisti ji.

## 12. REST API se stránkováním (backend úlohy)

```csharp
using System.Net.Http.Json;
using System.Text.Json.Serialization;

static readonly HttpClient Http = new();              // jeden na program, ne new v cyklu

public static async Task<int> TotalGoals(string baseUrl, string team, int year)
{
    int total = 0;
    for (int page = 1; ; page++)
    {
        var url = $"{baseUrl}/api/football_matches?year={year}&team1={Uri.EscapeDataString(team)}&page={page}";
        var body = await Http.GetFromJsonAsync<MatchPage>(url)    // 4xx/5xx → HttpRequestException
            ?? throw new InvalidOperationException("null body");
        foreach (var m in body.Data) total += m.Team1Goals;
        if (page >= body.TotalPages) break;           // `>=`, ne `==`: total_pages může být 0
    }
    return total;
}

record MatchPage(int Page, [property: JsonPropertyName("total_pages")] int TotalPages, List<FootballMatch> Data);
record FootballMatch(string Team1, int Team1Goals);    // JSON má "team1goals": "2" — GetFromJsonAsync to přečte
```

- `GetFromJsonAsync` / `ReadFromJsonAsync` používají `JsonSerializerOptions.Web`:
  case-insensitive názvy a čísla i ze stringů. `JsonSerializer.Deserialize<T>(json)`
  bez options je case-sensitive (nespáruje nic) a na `"2"` do `int` hodí `JsonException`.
- 🧨 Chybějící/nespárovaná vlastnost není chyba, jen výchozí hodnota:
  `total_pages` bez `[JsonPropertyName]` tiše zůstane 0.
- 🧨 `GetAsync` na 500 **nehází** — `resp.EnsureSuccessStatusCode()`.
- 🧨 `Uri` sám escapuje mezeru, `&` ne → `Uri.EscapeDataString(team)`.
- Synchronní stub: `TotalGoals(...).GetAwaiter().GetResult()` — v konzoli bez
  deadlocku a bez `AggregateException`, kterou by přinesl `.Result`.
- Bez typů: `using var doc = JsonDocument.Parse(json);`
  `doc.RootElement.GetProperty("data")[0].GetProperty("team1goals").GetString()`.

## 13. Standardní knihovna, co ušetří minuty

| Potřebuju | Sáhnu po | Go obdoba |
|---|---|---|
| čítač, top-k | `Dictionary<K, int>` + `GetValueRefOrAddDefault`, `CountBy` | `map[T]int` + ruční řazení |
| množina | `HashSet<T>` (`Add` vrací bool) | `map[T]struct{}` |
| fronta / oboustranná fronta | `Queue<T>` / `LinkedList<T>` | slice + `q[1:]` |
| zásobník | `Stack<T>` | slice |
| prioritní fronta | `PriorityQueue<TElement, TPriority>` (min-halda) | `container/heap` |
| seřazená mapa / množina | `SortedDictionary<K, V>` / `SortedSet<T>` | — (ručně) |
| binary search | `Array.BinarySearch` (ne lower bound!) / vlastní | `sort.Search` |
| velká čísla | `System.Numerics.BigInteger` | `math/big` |
| bitové operace | `int.PopCount`, `BitOperations.Log2` | `math/bits` |

```csharp
var pq = new PriorityQueue<string, int>();            // MIN-halda podle priority
pq.Enqueue("five", 5);
pq.Enqueue("one", 1);
string first = pq.Dequeue();                          // == "one"
bool any = pq.TryDequeue(out var el, out var prio);   // bez výjimky na prázdné frontě
var maxPq = new PriorityQueue<string, int>(Comparer<int>.Create((a, b) => b.CompareTo(a)));   // max-halda
// …nebo jednodušeji priorita -x. Pořadí prvků se stejnou prioritou NENÍ FIFO.
// Top-k největších: min-halda velikosti k — Enqueue, a když Count > k, Dequeue → O(n log k).

var sset = new SortedSet<int> { 5, 1, 3 };            // sset.Min == 1, sset.Max == 5
var between = sset.GetViewBetween(2, 5);              // 3, 5
var sdict = new SortedDictionary<string, int>(StringComparer.Ordinal);   // klíče seřazené ordinálně

var deque = new LinkedList<int>();                    // AddFirst / AddLast / RemoveFirst / RemoveLast, vše O(1)
deque.AddFirst(1);
deque.AddLast(2);

int[] filled = new int[4];
Array.Fill(filled, -1);                               // [-1, -1, -1, -1]
var zipped = Enumerable.Range(1, 3).Zip("ab");        // (1, a), (2, b)
var indexed = new[] { 1, 2, 3 }.Select((v, i) => v * i);   // 0, 2, 6
int bits = int.PopCount(7);                           // == 3
var gcd = System.Numerics.BigInteger.GreatestCommonDivisor(12, 18);   // == 6 (pro int si napiš Euklida)
```

🐢 **LINQ na hot path.** Každé `Where/Select/ToList` alokuje enumerátor nebo
kolekci a volá delegát na prvek. Jednorázově (načíst, seřadit, vypsat) je to
v pohodě. Ve vnitřním cyklu, který běží 10^5×, je `list.Count(x => …)` nebo
`list.Where(…).ToList()` skryté `O(n)` navíc — tam piš `for`/`foreach`.

## 14. Rozhodovací tabulka „co použít"

| Vidím v zadání | Sáhnu po |
|---|---|
| „počet dvojic", „existuje pár" | `HashSet` / `Dictionary`; seřazené pole → two pointers |
| „nejdelší/nejkratší podřetězec/podpole s vlastností" | sliding window |
| „součet na intervalu", mnoho dotazů | prefix sums v `long[]` |
| „top K", „seřaď podle … a pak podle …" | `Dictionary` + `OrderBy…ThenBy(…, StringComparer.Ordinal)` |
| závorky, „poslední otevřený", undo | `Stack<T>` |
| mřížka, „nejkratší cesta", „ostrovy", „sousedé" | BFS s `Queue<(int, int)>` |
| „minimální počet …", „počet způsobů …", volby se překrývají | DP (tabulka, ne rekurze) |
| „nejmenší hodnota, pro kterou to jde" | binary search na odpovědi |
| „v seřazeném poli najdi" | vlastní lower bound (ne `Array.BinarySearch` s duplicitami) |
| „K nejmenších průběžně", „další nejbližší" | `PriorityQueue` |
| „výsledek může být velký", „modulo 10^9+7" | `long` všude, `%` po každém kroku |
