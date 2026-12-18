# GOTCHAS — „co to vypíše?" (C# / .NET)

> Mini programy, které se dávají na pohovoru ústně nebo jako „najdi bug".
> Nejdřív si odpověz nahlas, pak rozklikni. Každý snippet je kompletní program
> ověřený na .NET 10 (C# 14) — zkopíruj do souboru a pusť sám (z adresáře `cs/`):
>
> ```bash
> mkdir -p run/scratch            # run/ je v .gitignore
> dotnet run run/scratch/g.cs
> ```
>
> Go analogie jsou u každého — tam, kde Go dělá něco jinak, je past největší.
> Pořadí: 1–9 jazyk, 10–15 async a souběžnost.

---

## 1. Closure ve `for` vs `foreach`

```csharp
var fromFor = new List<Func<int>>();
for (var i = 0; i < 3; i++)
    fromFor.Add(() => i);

var fromForeach = new List<Func<int>>();
foreach (var n in new[] { 0, 1, 2 })
    fromForeach.Add(() => n);

Console.WriteLine(string.Join(" ", fromFor.Select(f => f())));
Console.WriteLine(string.Join(" ", fromForeach.Select(f => f())));
```

<details><summary>Odpověď</summary>

```
3 3 3
0 1 2
```

Lambda si pamatuje **proměnnou, ne hodnotu**. Ve `for` je `i` **jedna**
proměnná pro celou smyčku — lambdy se volají až po ní, kdy `i == 3` (hodnota,
na které smyčka skončila, ne poslední iterace). `foreach` od C# 5 zakládá pro
každou iteraci **novou** proměnnou, takže každá lambda má svoje `n`.

Fix pro `for`: zkopírovat do lokální proměnné uvnitř těla
(`var copy = i; fromFor.Add(() => copy);`). Typicky: tasky nebo callbacky
vyráběné ve smyčce přes index (`Task.Run(() => Process(items[i]))` → `i` je už za koncem a letí
`ArgumentOutOfRangeException`).

Go: přesně tahle past byla v Go do 1.21 pro **obě** smyčky; Go 1.22 dalo novou
proměnnou na iteraci i klasickému `for i := ...`. C# to udělal jen pro
`foreach` — `for` sdílí jednu proměnnou dodnes.
</details>

---

## 2. Struct je kopie

```csharp
var points = new List<Point> { new(1, 1) };
var p = points[0];
p.X = 10;
Console.WriteLine($"{p.X} {points[0].X}");

var arr = new[] { new Point(1, 1) };
arr[0].X = 10;
Console.WriteLine(arr[0].X);

var c = new Counter();
c.Bump();
c.Bump();
Console.WriteLine(c.Inner.Value);

struct Point(int x, int y)
{
    public int X = x;
    public int Y = y;
}

struct Inc
{
    public int Value;
    public void Add() => Value++;
}

class Counter
{
    public Inc Inner { get; } = new();
    public void Bump() => Inner.Add();
}
```

<details><summary>Odpověď</summary>

```
10 1
10
0
```

1. `var p = points[0]` je **kopie** structu — změna `p` se do listu nepropíše.
   Přímo `points[0].X = 10;` kompilátor odmítne, protože indexer `List<T>`
   vrací kopii:
   `error CS1612: Cannot modify the return value of 'List<Point>.this[int]' because it is not a variable`.
2. Pole je výjimka: `arr[0]` je **místo v paměti** (proměnná), ne návratová
   hodnota metody, takže `arr[0].X = 10` mění prvek pole.
3. Nejzákeřnější: property `Inner` vrací **kopii** structu a `Add()` zvýší
   `Value` na té kopii. Žádná chyba, žádné varování, počítadlo zůstane 0.
   Kompilátor tě nezastaví, protože volání metody na kopii je legální.

Fix: struct dělej **immutable** (`readonly struct`, `readonly record struct`)
a změnu vyjádři novou hodnotou (`points[0] = points[0] with { X = 10 }` u record
structu). Mutovatelný stav patří do `class`.

Go: stejné chování — `for _, p := range points { p.X = 10 }` mění kopii,
`m["a"].X = 1` se v Go taky nepřeloží. Rozdíl: v Go je hodnota vs pointer vidět
u každého použití, v C# rozhoduje deklarace typu, kterou z místa volání nevidíš.
</details>

---

## 3. LINQ je líný

```csharp
var prices = new List<int> { 10, 20, 30 };
var expensive = prices.Where(p => p > 15);
var snapshot = prices.Where(p => p > 15).ToList();

prices.Add(40);
prices.Remove(20);

Console.WriteLine(string.Join(",", expensive));
Console.WriteLine(string.Join(",", snapshot));
```

<details><summary>Odpověď</summary>

```
30,40
20,30
```

`Where` nic nefiltruje — vrátí objekt, který si pamatuje **zdroj a podmínku**.
Filtr proběhne až při výčtu (tady `string.Join`) nad tím, co v listu je
**v tu chvíli**: `20` už je pryč, `40` přibylo. `ToList()` dotaz vykoná hned
a uloží výsledek.

Stejně se chová `Select`, `OrderBy`, `GroupBy`, `Skip`/`Take`. Okamžitě běží
`ToList`, `ToArray`, `ToDictionary`, `Count`, `Sum`, `First`, `Any`.
Proměnné zachycené v lambdě se čtou taky až při výčtu (`Where(p => p > limit)`
a pak změníš `limit`).

Fix: materializuj (`ToList()`) tam, kde chceš snímek — typicky na konci metody,
která vrací data, a vždy před tím, než zdroj měníš.

Go: nejblíž je `iter.Seq` (Go 1.23) — funkce, která počítá až při `range`.
Kód s `for` a appendem do nového slice v Go počítá **hned**, a přesně tak
čte většina lidí i LINQ.
</details>

---

## 4. Dvojí výčet `IEnumerable`

```csharp
var users = LoadUsers();

Console.WriteLine($"count: {users.Count()}");
foreach (var u in users)
    Console.WriteLine(u);
Console.WriteLine($"any: {users.Any()}");

static IEnumerable<string> LoadUsers()
{
    Console.WriteLine("SELECT * FROM users");
    yield return "ann";
    yield return "bob";
}
```

<details><summary>Odpověď</summary>

```
SELECT * FROM users
count: 2
SELECT * FROM users
ann
bob
SELECT * FROM users
any: True
```

Metoda s `yield return` je **iterátor**: zavolání `LoadUsers()` nevykoná ani
první řádek těla. Každý výčet (`Count()`, `foreach`, `Any()`) ho spustí
**od začátku** — tři výčty, tři „dotazy". `Any()` skončí po prvním prvku, ale
začít musí taky.

V reálném kódu: `IEnumerable<T>` z repozitáře nad EF Core nebo HTTP
stránkováním, nad kterým zavoláš `Count()` do logu a pak `foreach` → dva dotazy
do DB. Rider / analyzéry hlásí „possible multiple enumeration".

Fix: `var users = LoadUsers().ToList();` a dál pracuj s listem. Z metod vracej
materializovaný `IReadOnlyList<T>`, líný `IEnumerable<T>` jen tam, kde je
streamování smysl (velká data, `IAsyncEnumerable` ze streamu).

Go: channel nebo iterátor, který při každém `range` znovu sahá do DB. Rozdíl
proti Python generátoru: ten je po prvním průchodu prázdný, C# iterátor
se spustí znovu.
</details>

---

## 5. `Dictionary` na chybějící klíč

```csharp
var stock = new Dictionary<string, int> { ["apple"] = 3 };

Console.WriteLine(stock.TryGetValue("pear", out var n) ? n : -1);
Console.WriteLine(stock.GetValueOrDefault("pear"));
stock["pear"] = 5;
Console.WriteLine(stock["pear"]);
try
{
    Console.WriteLine(stock["plum"]);
}
catch (Exception e)
{
    Console.WriteLine($"{e.GetType().Name}: {e.Message}");
}
```

<details><summary>Odpověď</summary>

```
-1
0
5
KeyNotFoundException: The given key 'plum' was not present in the dictionary.
```

Indexer pro **čtení** chybějícího klíče **hází** `KeyNotFoundException`;
indexer pro **zápis** klíč založí nebo přepíše (žádná chyba, na rozdíl od
`Add`, který na existující klíč hází `ArgumentException`).

- `TryGetValue(key, out var v)` — jeden lookup, idiom pro „možná tam je".
- `GetValueOrDefault(key)` — vrátí `default(T)`, u `int` tedy **0** — nerozlišíš
  „chybí" a „je tam nula".
- `ContainsKey` + indexer = dva lookupy a race, pokud slovník sdílí víc vláken
  (to je práce pro `ConcurrentDictionary`).

Go: `m["plum"]` vrátí zero value a `v, ok := m["plum"]` je `TryGetValue`.
V C# je „zero value bez ptaní" `GetValueOrDefault` — výchozí indexer místo toho
hází. Python dict se chová jako C# (`KeyError`).
</details>

---

## 6. Stringy: `==` vs reference

```csharp
var a = "hello";
var b = string.Concat("hel", "lo");
object oa = a;
object ob = b;

Console.WriteLine(a == b);
Console.WriteLine((object)a == (object)b);
Console.WriteLine(oa == ob);
Console.WriteLine(oa.Equals(ob));
Console.WriteLine(ReferenceEquals(a, "hello"));
```

<details><summary>Odpověď</summary>

```
True
False
False
True
True
```

- `string` přetěžuje `==` → porovnává **obsah**: `True`.
- Přetížení operátoru se vybírá podle **statického typu** v době kompilace.
  `(object)a == (object)b` a `oa == ob` jsou `object == object` → porovnání
  **referencí**. `b` vzniklo za běhu (`Concat`), je to jiný objekt: `False`.
- `Equals` je virtuální metoda — rozhoduje runtime typ, takže `oa.Equals(ob)`
  porovná obsah: `True`.
- `ReferenceEquals(a, "hello")` je `True`, protože literály se **internují**:
  stejný literál v programu je jeden objekt. Na to se nespoléhej.

Past v praxi: generická metoda nebo kolekce typovaná jako `object` / `T` bez
omezení — `==` tam znamená referenci. Používej `Equals` nebo
`EqualityComparer<T>.Default.Equals(x, y)`; pro text bez ohledu na velikost
písmen `string.Equals(a, b, StringComparison.OrdinalIgnoreCase)`.

Go: `==` na stringy porovnává vždy obsah, interface hodnoty porovná dynamicky
podle typu uvnitř. Operátor podle statického typu je C# (a Java) specialita.
</details>

---

## 7. Enum je jen číslo

```csharp
var s = (OrderStatus)42;
Console.WriteLine(s);
Console.WriteLine(Enum.IsDefined(s));
Console.WriteLine(default(OrderStatus));
Console.WriteLine(Enum.Parse<OrderStatus>("7"));
Console.WriteLine(Describe(s));

static string Describe(OrderStatus s) => s switch
{
    OrderStatus.New => "new",
    OrderStatus.Paid => "paid",
    _ => "???",
};

enum OrderStatus { New = 1, Paid = 2 }
```

<details><summary>Odpověď</summary>

```
42
False
0
7
???
```

Enum je pojmenovaný `int`: **přetypovat** se na něj dá jakékoli číslo
a `ToString()` pak vrátí číslo. `default(OrderStatus)` je `0`, i když žádný
člen s nulou neexistuje — přesně to dostaneš z neinicializovaného pole nebo
z JSONu bez té vlastnosti. `Enum.Parse` přijme i číselný string a nic
neověří.

Fix: na hranici (JSON, DB, query) kontrola `Enum.IsDefined(value)`, ve `switch`
větev `_` s výjimkou (`throw new UnreachableException()`), ne tichý default.
Člen pro nulu (`Unknown = 0`) dělá `default` čitelným. `System.Text.Json`
přijme `42` do enumu bez kontroly — i s `JsonStringEnumConverter`, který navíc
čte názvy (`"Paid"`), ale čísla ve výchozím stavu pouští dál (ověřeno).

Go: `type Status int` + `iota` — stejné: `Status(42)` projde a `String()` vrátí
`Status(42)`. Rozdíl je jen v tom, že C# enum *vypadá* jako uzavřený typ.
</details>

---

## 8. Čísla: overflow, dělení, zaokrouhlení, double

```csharp
int max = int.MaxValue;
Console.WriteLine(max + 1);
Console.WriteLine(-7 / 2 + " " + -7 % 2);
Console.WriteLine(Math.Round(2.5) + " " + Math.Round(3.5));
Console.WriteLine(0.1 + 0.2 == 0.3);
Console.WriteLine(0.1m + 0.2m == 0.3m);
try
{
    Console.WriteLine(checked(max + 1));
}
catch (OverflowException e)
{
    Console.WriteLine(e.Message);
}
```

<details><summary>Odpověď</summary>

```
-2147483648
-3 -1
2 4
False
True
Arithmetic operation resulted in an overflow.
```

- Celočíselná aritmetika je ve výchozím stavu **unchecked**: `int.MaxValue + 1`
  tiše přeteče na `int.MinValue`. `checked(...)` (nebo
  `<CheckForOverflowUnderflow>` v projektu) hodí `OverflowException`.
  Konstantní výraz `int.MaxValue + 1` by kompilátor odmítl (CS0220) — proto
  přes proměnnou.
- `/` u `int` dělí **k nule** a `%` má znaménko dělence: `-3`, `-1`.
- `Math.Round` zaokrouhluje půlky **k sudému** (banker's rounding): `2.5 → 2`.
  Obchodní zaokrouhlení: `Math.Round(x, MidpointRounding.AwayFromZero)`.
- `double` je IEEE 754 — `0.1 + 0.2 != 0.3`. `decimal` je desítkový typ
  (128 bitů, 28–29 číslic) → peníze v `decimal`, nebo v centech jako `long`.

Go: dělení a `%` stejné, přetečení taky tiché. Jinak: `math.Round(2.5) == 3`
(od nuly) a Go nemá `decimal` ani `checked`. Python naopak dělí dolů
(`-7 // 2 == -4`) a `int` nepřeteče — algoritmus přepsaný z Pythonu dá jiný výsledek.
</details>

---

## 9. `First` vs `Single` vs `FirstOrDefault`

```csharp
int[] ids = [3, 7, 7];

Console.WriteLine(ids.First(x => x == 7));
Console.WriteLine(ids.FirstOrDefault(x => x == 99));
Console.WriteLine(ids.SingleOrDefault(x => x == 3));
foreach (var f in new Func<int>[] { () => ids.Single(x => x == 7), () => ids.First(x => x == 99) })
{
    try { Console.WriteLine(f()); }
    catch (InvalidOperationException e) { Console.WriteLine(e.Message); }
}
```

<details><summary>Odpověď</summary>

```
7
0
3
Sequence contains more than one matching element
Sequence contains no matching element
```

- `First` vezme první shodu a **zbytek nekontroluje** — duplicitu tiše schová.
- `Single` tvrdí „existuje právě jeden" — při dvou shodách hází. Na hledání
  podle ID / unikátního klíče je to správná volba: duplicita je bug a chceš
  ho vidět.
- `FirstOrDefault` / `SingleOrDefault` bez shody vrátí `default(T)` — u `int`
  **0**, u referenčního typu `null`. „Nenalezeno" a „nalezena nula" splynou;
  u hodnotových typů použij overload s defaultem (`FirstOrDefault(pred, -1)`)
  nebo `int?`.
- `SingleOrDefault` hází, i když prvků je víc — „OrDefault" řeší jen prázdno.
- Obě varianty hází `InvalidOperationException`, ne `KeyNotFoundException`.

V EF Core: `Single` pošle `TOP(2)` / `LIMIT 2`, `First` `TOP(1)` — rozdíl
v ceně je zanedbatelný.

Go: žádná obdoba — smyčka s `break` je vždy „First". Testy na pohovoru často
schválně obsahují duplicitu, aby oddělily `First` od `Single`.
</details>

---

## 10. `async void`

```csharp
try
{
    SendEmail();
}
catch (Exception e)
{
    Console.WriteLine($"caught: {e.Message}");
}
Console.WriteLine("after call");
await Task.Delay(200);
Console.WriteLine("still alive");

static async void SendEmail()
{
    await Task.Delay(10);
    throw new InvalidOperationException("smtp down");
}
```

<details><summary>Odpověď</summary>

```
after call
Unhandled exception. System.InvalidOperationException: smtp down
```

(Druhý řádek jde na stderr, vynechán je stack trace. Proces skončí s exit
code 134 — `still alive` se nevypíše.)

`async void` metoda nevrací `Task`, takže výjimku **nemá kam uložit**.
`SendEmail()` doběhne synchronně do `await`, vrátí se a `try` je dávno pryč,
když výjimka vznikne. Runtime ji vyhodí na thread poolu jako neošetřenou
a **shodí celý proces** — v ASP.NET Core celý server, ne jeden request.

Fix: `async Task` a `await` (pak `try/catch` funguje). `async void` jen pro
event handlery (WinForms, WPF), kde to signatura vyžaduje. Fire-and-forget
v ASP.NET Core: fronta (`Channel<T>`) + `BackgroundService`, ne `async void`.

Go: panic v goroutině bez `recover` taky shodí proces — a `recover` v jiné
goroutině ho taky nechytí. Rozdíl: v C# to vypadá jako běžné volání metody
v `try`.
</details>

---

## 11. `Task` bez `await`

```csharp
var task = Handler();
Console.WriteLine(await task);
await Task.Delay(100);
Console.WriteLine("still alive");

static async Task<string> Handler()
{
    try
    {
        _ = SaveAuditAsync();
        return "201 Created";
    }
    catch (Exception e)
    {
        return $"500: {e.Message}";
    }
}

static async Task SaveAuditAsync()
{
    await Task.Delay(10);
    throw new InvalidOperationException("audit db down");
}
```

<details><summary>Odpověď</summary>

```
201 Created
still alive
```

Opačný extrém než #10: `async Task` výjimku **uloží do `Task`** — a ten
`Task` nikdo neawaitoval, takže se o ní nikdo nedozví. `try/catch` kolem
`_ = SaveAuditAsync()` nechytí nic (zachytil by jen výjimku ze synchronní části
před prvním `await`), klient dostane `201` a audit se nezapsal.
Proces nespadne ani při garbage collection: `TaskScheduler.UnobservedTaskException`
se jen vyvolá, výchozí chování je výjimku ignorovat (od .NET 4.5).

`_ =` je explicitní discard — kompilátor nevaruje. Bez něj hlásí
`CS4014: Because this call is not awaited…` (jen v `async` metodě).

Fix: `await SaveAuditAsync();`. Má-li to běžet po odpovědi: fronta +
`BackgroundService` s vlastním logováním chyb. Uložíš-li si `Task`, chyba v něm
zůstane: `t.Status` → `Faulted`, `t.Exception.InnerException` → `audit db down`.

Go: `go saveAudit()` bez kanálu na chybu — chyba se ztratí stejně. V Node by
unhandled rejection shodila proces (Track D), Python asyncio aspoň zaloguje
„Task exception was never retrieved" (Track F). .NET mlčí.
</details>

---

## 12. `await Task.WhenAll` při víc chybách

```csharp
var all = Task.WhenAll(Fail("a", 20), Fail("b", 10), Ok());
try
{
    await all;
}
catch (Exception e)
{
    Console.WriteLine($"caught: {e.Message}");
    Console.WriteLine($"all.Exception: {all.Exception!.InnerExceptions.Count}");
    foreach (var inner in all.Exception.InnerExceptions)
        Console.WriteLine($"  {inner.Message}");
}

static async Task Fail(string name, int ms)
{
    await Task.Delay(ms);
    throw new InvalidOperationException($"{name} failed");
}

static async Task Ok()
{
    await Task.Delay(30);
    Console.WriteLine("ok finished");
}
```

<details><summary>Odpověď</summary>

```
ok finished
caught: b failed
all.Exception: 2
  b failed
  a failed
```

`WhenAll` počká na **všechny** tasky — i po první chybě (`ok finished` se
vypíše dřív než `caught`). Výsledný task drží **všechny** výjimky
v `AggregateException`, ale `await` ho rozbalí a vyhodí **jen první**
z `InnerExceptions`. Zbytek najdeš jedině přes uložený task (`all.Exception`).
Pořadí `InnerExceptions` tady odpovídá pořadí selhání (b dřív než a), ne
pořadí v argumentech — nestav na něm.

Žádný task se neruší: `WhenAll` nemá jak — zrušení jde jen přes sdílený
`CancellationToken`, který při první chybě zrušíš sám.

Fix, když potřebuješ všechny chyby: ulož si `Task` z `WhenAll` a v `catch` čti
`all.Exception!.InnerExceptions`. Chceš-li „první chyba zruší ostatní":
`CancellationTokenSource` předaný všem a `cts.Cancel()` v `catch`.

Go: `errgroup.Wait()` taky vrátí jen první chybu — ale `errgroup.WithContext`
po ní zruší context. `WhenAll` je errgroup **bez** contextu; `errors.Join` je
`AggregateException`.
</details>

---

## 13. `await` uvnitř `lock`

```csharp
var gate = new object();
var balance = 100;

await Withdraw(30);
Console.WriteLine(balance);

async Task Withdraw(int amount)
{
    lock (gate)
    {
        if (balance >= amount)
        {
            await Task.Delay(10);
            balance -= amount;
        }
    }
}
```

<details><summary>Odpověď</summary>

Nepřeloží se:

```
g.cs(13,13): error CS1996: Cannot await in the body of a lock statement
```

(Kompilátor vypíše celou cestu k souboru a za chybou ještě
`The build failed. Fix the build errors and run again.`)

`lock` (`Monitor`) patří **vláknu**, které ho vzalo, a musí ho uvolnit totéž
vlákno. Po `await` může pokračování běžet na jiném vlákně z poolu — proto
kompilátor `await` v `lock` zakáže. Totéž platí pro nový typ
`System.Threading.Lock` (.NET 9).

Fix: `SemaphoreSlim(1, 1)` jako async mutex — nemá vlastníka a umí `WaitAsync`:

```csharp
var gate = new SemaphoreSlim(1, 1);
// …
await gate.WaitAsync();
try
{
    if (balance >= amount)
    {
        await Task.Delay(10);
        balance -= amount;
    }
}
finally
{
    gate.Release();
}
```

Se čtyřmi souběžnými `Withdraw(30)` ze 100 zůstane `10` (ověřeno) — bez zámku
by všechny čtyři prošly kontrolou. `Release` vždy ve `finally`. `lock` je
v pořádku tam, kde uvnitř žádný `await` není (krátká kritická sekce nad
pamětí).

Go: `sync.Mutex` taky nemá smysl držet přes blokující I/O, ale Go ho dovolí —
goroutina zůstane na místě. `SemaphoreSlim(1)` je `make(chan struct{}, 1)`.
</details>

---

## 14. `.Result` a deadlock

```csharp
var ctx = new SingleThreadContext();
var thread = new Thread(() =>
{
    SynchronizationContext.SetSynchronizationContext(ctx);
    ctx.Post(_ =>
    {
        // .Result = sync-over-async; Wait s timeoutem místo .Result, ať program skončí
        var finished = GetUserAsync().Wait(TimeSpan.FromSeconds(1));
        Console.WriteLine($"with context: finished={finished}");

        var finishedCaf = GetUserNoContextAsync().Wait(TimeSpan.FromSeconds(1));
        Console.WriteLine($"ConfigureAwait(false): finished={finishedCaf}");
        ctx.Complete();
    }, null);
    ctx.Run();
});
thread.Start();
thread.Join();
Console.WriteLine($"no context: {GetUserAsync().Result}");

static async Task<string> GetUserAsync()
{
    await Task.Delay(10); // pokračování se vrací do zachyceného kontextu
    return "ann";
}

static async Task<string> GetUserNoContextAsync()
{
    await Task.Delay(10).ConfigureAwait(false); // pokračování poběží na thread poolu
    return "ann";
}

// Jedno vlákno + fronta: jako UI vlákno (WPF, WinForms) nebo request v klasickém ASP.NET.
sealed class SingleThreadContext : SynchronizationContext
{
    private readonly System.Collections.Concurrent.BlockingCollection<(SendOrPostCallback, object?)> _queue = [];
    public override void Post(SendOrPostCallback d, object? state) => _queue.Add((d, state));
    public void Complete() => _queue.CompleteAdding();
    public void Run()
    {
        foreach (var (d, state) in _queue.GetConsumingEnumerable())
            d(state);
    }
}
```

<details><summary>Odpověď</summary>

```
with context: finished=False
ConfigureAwait(false): finished=True
no context: ann
```

(První řádek přijde až po 1 s timeoutu.)

`SingleThreadContext` simuluje UI vlákno nebo klasické ASP.NET: jedno vlákno
a fronta práce. `await Task.Delay(10)` si zachytí `SynchronizationContext`
a pokračování pošle do jeho fronty. Jenže jediné vlákno kontextu právě stojí
ve `Wait` (u `.Result` stejně) a čeká na task, který dokončí až to pokračování
→ **deadlock**. `Wait` s timeoutem je tu jen proto, aby program skončil;
`.Result` by visel navždy.

- `ConfigureAwait(false)` řekne „pokračuj kdekoli" → pokračování běží na
  thread poolu a `Wait` se dočká. Proto ho knihovny píšou ke každému `await`.
- Bez kontextu (konzole, **ASP.NET Core**) deadlock nevznikne — `no context: ann`.
  Blokování ale pořád drží vlákno z poolu → pod zátěží thread-pool starvation.

Fix: **async all the way** — `await` místo `.Result` / `.Wait()` až nahoru.
`ConfigureAwait(false)` deadlock jen obchází a stačí, aby ho jedna vnořená
metoda neměla.

Go: nic podobného — `<-done` zaparkuje goroutinu a ostatní běží dál. Deadlock
v Go znáš jako „all goroutines are asleep"; tady visí jen jedno vlákno a zbytek
procesu žije.
</details>

---

## 15. Check-then-act přes `await`

```csharp
using System.Collections.Concurrent;

var cache = new ConcurrentDictionary<string, string>();
var loads = 0;

var results = await Task.WhenAll(Get("user:1"), Get("user:1"), Get("user:1"));
Console.WriteLine($"{string.Join(",", results)} loads: {loads}");

async Task<string> Get(string key)
{
    if (!cache.TryGetValue(key, out var value))       // check
    {
        value = await Load(key);                       // await mezi check a act
        cache[key] = value;                            // act
    }
    return value;
}

async Task<string> Load(string key)
{
    Interlocked.Increment(ref loads);
    await Task.Delay(20); // DB / HTTP
    return key.ToUpperInvariant();
}
```

<details><summary>Odpověď</summary>

```
USER:1,USER:1,USER:1 loads: 3
```

`ConcurrentDictionary` chrání **jednotlivé operace** (`TryGetValue`, zápis),
ne sekvenci „zkontroluj, načti, ulož". Všechna tři volání projdou kontrolou
dřív, než první `Load` doběhne — mezi check a act je `await`. Tři dotazy místo
jednoho (cache stampede). `Interlocked.Increment` je tu proto, že tasky po
`await` běží paralelně na thread poolu — `loads++` by byl i datový race.

⚠️ `cache.GetOrAdd(key, k => Load(k).Result)` to nespraví: factory
`GetOrAdd` běží **mimo zámek** a při souběhu se může zavolat víckrát —
uloží se jen jeden výsledek, ale vedlejší efekty proběhnou všechny.

Fix: do cache ulož **rozběhnutou práci**, ne hodnotu, a zabal ji do
`Lazy<T>`, aby se vytvořila jednou:

```csharp
var cache = new ConcurrentDictionary<string, Lazy<Task<string>>>();

Task<string> Get(string key) =>
    cache.GetOrAdd(key, k => new Lazy<Task<string>>(() => Load(k))).Value;
```

→ `loads: 1` (ověřeno). Selhaný task z cache vyhoď, jinak cachuješ chybu.
Alternativa: `SemaphoreSlim` a kontrola znovu uvnitř. Na produkci
`HybridCache` (.NET 9), který stampede ochranu má vestavěnou.

Go: `singleflight.Group`. Race detector tohle nenajde ani v Go — je to
logický race, ne data race.
</details>

---

## Tahák: co si zapamatovat

| # | Pravidlo |
|---|---|
| 1 | `for` sdílí jednu proměnnou, `foreach` má novou na iteraci → ve `for` kopie do lokální proměnné |
| 2 | struct je kopie — dělej ho immutable, mutace přes indexer nebo property nejde / nic nezmění |
| 3 | LINQ běží až při výčtu → `ToList()`, když chceš snímek |
| 4 | `IEnumerable` z iterátoru se při každém výčtu spustí znovu → materializuj jednou |
| 5 | indexer `Dictionary` na chybějící klíč hází → `TryGetValue` |
| 6 | `==` se vybírá podle statického typu; přes `object` je to reference → `Equals` |
| 7 | enum přijme jakékoli číslo → `Enum.IsDefined` na hranici, `_ => throw` ve `switch` |
| 8 | `int` tiše přeteče, `Math.Round` k sudému, peníze v `decimal` |
| 9 | hledání podle klíče `Single`, ne `First`; `OrDefault` u `int` vrací 0 |
| 10 | `async void` jen pro event handlery — výjimka shodí proces |
| 11 | každý `Task` někdo awaituje, jinak se chyba ztratí |
| 12 | `await WhenAll` vyhodí jen první výjimku, všechny jsou v `task.Exception` |
| 13 | v `lock` nejde `await` → `SemaphoreSlim(1, 1)` + `Release` ve `finally` |
| 14 | žádné `.Result` / `.Wait()` — async all the way |
| 15 | check-then-act přes `await` není atomický → cachuj `Lazy<Task<T>>`, nebo zámek |
