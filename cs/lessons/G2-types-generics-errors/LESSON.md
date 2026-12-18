# G2 — Typy, generika, chyby a LINQ

> Včera jsi viděl, že `class` je reference a `record` hodnota. Dnes ze stejného
> materiálu postavíš to, co napíšeš na každém C# live codingu: interface (tvůj Go
> interface, jen explicitní), generiku s `where` (tvoje `[T cmp.Ordered]`),
> vlastní výjimku s `InnerException` (tvoje `%w`), `using` (tvůj `defer`) a LINQ,
> který vypadá jako hotový výsledek, ale je to **recept, který se spustí až při výčtu**.

## 1. Interface vs abstract class

```csharp
interface INotifier                                   // Go: type Notifier interface { Send(to, text string) }
{
    void Send(string to, string text);

    void SendMany(IEnumerable<string> to, string text)    // default interface method (C# 8)
    {
        foreach (var user in to) Send(user, text);
    }
}

sealed class EmailNotifier : INotifier                // 🧨 explicitní: bez `: INotifier` to není INotifier
{
    public void Send(string to, string text) => Console.WriteLine($"{to}: {text}");
}

abstract class Storage                                // rodina tříd se sdíleným kódem a stavem
{
    public int Reads { get; private set; }
    protected abstract string? Read(string key);      // díra pro potomka
    public string ReadOr(string key, string fallback) => Read(key) ?? fallback;   // template method
}
```

| | `interface` | `abstract class` |
|---|---|---|
| Implementace | **explicitní** `class X : IFoo` (Go je implicitní) | dědění `class X : Base` |
| Kolik | libovolně mnoho | **jedna** základní třída |
| Stav (pole) | ❌ | ✅ |
| Sdílený kód | default metody, ale jen přes typ interfacu | ✅ běžné metody, `protected` |
| Instance | ❌ | ❌ `CS0144: Cannot create an instance of the abstract type or interface` |
| Typicky | DI závislost (`IClock`, `IOrderRepository`), fake v testu | base třída frameworku (`BackgroundService`, `DbContext`, `ControllerBase`) |

- **Default metoda** je vidět jen přes interface: `email.SendMany(...)` →
  `CS1061: 'EmailNotifier' does not contain a definition for 'SendMany'`;
  `((INotifier)email).SendMany(...)` projde. Slouží k rozšíření interfacu bez
  rozbití implementací, ne jako náhrada abstract class.
- **Explicitní implementace** `void IReader.Close()` řeší dva interfacy se stejným
  jménem metody, nebo schová člen, který na veřejném API třídy nechceš. Volá se jen
  přes interface. → `examples/01-interfaces-and-generics.cs`
- Go interface definuje **konzument**, v C# ho obvykle píše autor služby vedle
  implementace (`IOrderService` + `OrderService`) a registruje do DI. Fake v testu
  je obyčejná třída `FakeClock : IClock`; na Moq / NSubstitute se tě zeptají, ale
  ruční fake je kratší a čitelnější (G6).

**Kdy co:** závislost, kterou chceš vyměnit (hodiny, repozitář, HTTP klient) →
interface. Rodina tříd se společným kódem a stavem → abstract class. Raději
`sealed class` + interface než hluboká hierarchie. Jako v Go: „accept interfaces,
return concrete types".

> Věta na pohovor: **„Interface je kontrakt, který se v C# implementuje explicitně
> a dá se mít víc; abstract class přidá stav a sdílený kód, ale jen jednu. Závislosti
> beru přes interface, v testu podstrčím fake."**

## 2. Generika

| Go | C# | Poznámka |
|---|---|---|
| `func Max[T cmp.Ordered](xs []T) T` | `T Max<T>(IEnumerable<T> xs) where T : IComparable<T>` | porovnání přes `CompareTo`, ne `<` |
| `[K comparable]` (klíč mapy) | `where TKey : notnull` | `Dictionary` null klíč nepřijme |
| `[T ~int \| ~float64]` | `where T : INumber<T>` (generic math, .NET 7) | `T.Zero`, `+` na `T` |
| `var zero T` | `default(T)` | `0`, `false`, `null` |
| `new(T)` | `where T : new()` → `new T()` | |
| — | `where T : class` / `struct` | referenční / hodnotový typ |
| `type Stack[T any] struct{…}` | `class Stack<T>` | |
| metoda s vlastním type parametrem ❌ | ✅ `U Map<U>(Func<T, U> f)` | |

```csharp
public static T Max<T>(IEnumerable<T> items) where T : IComparable<T>
{
    using var e = items.GetEnumerator();              // jeden průchod, i pro líný vstup
    if (!e.MoveNext()) throw new InvalidOperationException("empty sequence");
    var best = e.Current;
    while (e.MoveNext())
        if (e.Current.CompareTo(best) > 0) best = e.Current;
    return best;
}
```

Pořadí constraints je pevné: `class`/`struct`/`notnull` první, pak base třída a
interfacy, `new()` poslední: `where T : class, IHasId, new()`.

**Reified generika.** V C# typ `T` existuje i za běhu: `typeof(T)`, `new T()`,
`x is List<int>`, a `List<int>` drží inty bez boxingu (runtime vygeneruje
specializovaný kód pro každý value type). Go generika jsou za běhu napůl
(GC shape stenciling + slovník), Java a TS typ smažou (erasure). Proto
`typeof(List<int>) == typeof(List<string>)` je `False` a `boxed is List<string>` se
dá zeptat. ⚠️ U neomezeného `T` znamená `T?` pro value type jen `T` (default `0`),
ne `Nullable<T>`; „nenalezeno" proto vracej s `where T : class`, nebo jako `bool TryX(out T)`.

**Variance jedním odstavcem.** `List<Dog>` není `List<Animal>` (`CS0029`), stejně
jako v Go `[]Dog` není `[]Animal`: metoda by do něj mohla přidat kočku.
`IEnumerable<out T>` je ale **kovariantní** (jen se z něj čte), takže `List<Dog>`
předáš do parametru `IEnumerable<Animal>`. Opačně `IComparer<in T>`
(kontravariance). Pravidlo: **parametry typuj `IEnumerable<T>` /
`IReadOnlyList<T>`, vracej konkrétní `List<T>`**. 🧨 Pole jsou kovariantní
z historických důvodů: `object[] arr = new string[1]; arr[0] = 42;` se přeloží a
za běhu hodí `ArrayTypeMismatchException`.

> Věta na pohovor: **„Constraints říkají, co s `T` smím dělat: `IComparable<T>`
> na porovnání, `notnull` na klíč, `new()` na vytvoření. Generika jsou v .NET
> reified, `T` existuje i za běhu, a `IEnumerable<T>` je kovariantní, proto ho beru
> jako parametr."**

## 3. Enumy — pojmenovaný int, nic víc

```csharp
enum Status { Open = 1, Paid = 2, Cancelled = 3 }

var s = (Status)42;                 // 🧨 projde: libovolný int je platná hodnota enumu
var known = Enum.IsDefined(s);      // False
var zero = default(Status);         // 0, i když žádný člen nemá hodnotu 0
Enum.TryParse<Status>("42", out var p);       // 🧨 True, p = 42
Enum.TryParse<Status>("paid", ignoreCase: true, out var q);   // True, Paid
var all = Enum.GetValues<Status>(); // Open, Paid, Cancelled

static string Label(Status s) => s switch
{
    Status.Open => "open",
    Status.Paid => "paid",
    Status.Cancelled => "cancelled",
    _ => throw new ArgumentOutOfRangeException(nameof(s), s, "unknown status"),
};
```

- Bez `_` kompilátor varuje i při všech pojmenovaných větvích: `CS8524: The switch
  expression does not handle some values of its input type … involving an unnamed
  enum value`. Ví, že `(Status)42` existuje. Go `const ( Open Status = iota … )`
  má stejný problém, jen ti to nikdo neřekne.
- Hodnota zvenku (DB, JSON, query string) → `Enum.IsDefined` nebo validace.
  System.Text.Json enum ve výchozím stavu zapíše i přečte **jako číslo**; řetězce
  zapneš `JsonStringEnumConverter` (G4).
- Nepojmenuj „neznámý" stav hodnotou `0` náhodou: `default(Status)` je `0`.

```csharp
[Flags]
enum Perm { None = 0, Read = 1, Write = 2, Exec = 4 }  // mocniny dvojky

var perm = Perm.Read | Perm.Write;  // ToString(): "Read, Write"
var canWrite = perm.HasFlag(Perm.Write);      // True
var canExec = (perm & Perm.Exec) != 0;        // False: bitová klasika
var readOnly = perm & ~Perm.Write;            // odebrání flagu
```

→ `examples/02-equality-and-enums.cs`

## 4. Rovnost

| Typ | `==` | `Equals` | Go obdoba |
|---|---|---|---|
| `class` | reference | reference (dokud nepřepíšeš) | porovnání pointerů |
| `record` | **hodnota** (vygenerované) | hodnota všech polí + typ | `==` na structu |
| `struct` | ❌ `CS0019`, dokud ho nenapíšeš | hodnota (🐢 výchozí přes reflexi) | `==` na structu |
| `record struct` | hodnota | hodnota, rychle | `==` na structu |
| `string` | hodnota (přetížený operátor) | hodnota, ordinálně | `==` na stringu |

- **`Equals` a `GetHashCode` vždy spolu.** Rovné objekty musí mít stejný hash,
  jinak je `HashSet` / `Dictionary` nenajdou. Přidej `IEquatable<T>` (bez boxingu,
  používá ho `EqualityComparer<T>.Default`).
- 🧨 **`==` je statický operátor**, vybírá se podle **typu při kompilaci**.
  `object o1 = r1, o2 = r2; o1 == o2` je `False` i pro rovné recordy a i pro dva
  stejné stringy; `o1.Equals(o2)` je `True` (virtuální). Přepsaný `Equals` bez
  `operator ==` znamená, že `==` porovnává pořád reference.
- 🧨 Record porovná pole jejich `Equals`: `List<string>` uvnitř recordu se porovná
  **referencí** a `ToString()` vypíše místo obsahu jen jméno typu listu.
  Record s kolekcí není hodnotový objekt. Record porovnává i typ: `Animal("x") == Dog("x")` je `False`.
- 🧨 **Mutable klíč.** Změníš-li pole, ze kterého se počítá hash, objekt v
  `HashSet` / `Dictionary` „zmizí": `Contains(key)` je `False` pro stejnou instanci
  i pro nový objekt s novou hodnotou. Klíče drž neměnné (record, `init`, string).
- Porovnání stringů vždy s `StringComparison` (`OrdinalIgnoreCase`), slovník bez
  ohledu na velikost písmen: `new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)`.

```csharp
public sealed class Money(decimal amount, string currency) : IEquatable<Money>
{
    public decimal Amount { get; } = amount;
    public string Currency { get; } = currency;

    public bool Equals(Money? other) =>
        other is not null && Amount == other.Amount
        && string.Equals(Currency, other.Currency, StringComparison.OrdinalIgnoreCase);
    public override bool Equals(object? obj) => Equals(obj as Money);
    public override int GetHashCode() =>     // stejná pravidla jako Equals
        HashCode.Combine(Amount, StringComparer.OrdinalIgnoreCase.GetHashCode(Currency));
    public static bool operator ==(Money? l, Money? r) => l is null ? r is null : l.Equals(r);
    public static bool operator !=(Money? l, Money? r) => !(l == r);
}
```

Ruční rovnost píšeš, jen když record nestačí (jiná pravidla než „všechna pole",
třeba měna bez ohledu na velikost písmen). Jinak `record` a hotovo. Kopie se
změnou: `price with { Amount = 80 }` (Go: kopie structu a přepsání pole).

> Věta na pohovor: **„Class se porovnává referencí, record a struct hodnotou.
> `Equals` a `GetHashCode` přepisuju vždy spolu a ze stejných polí, `==` je
> statický operátor podle typu při kompilaci, a klíč slovníku musí být neměnný."**

## 5. Výjimky

```
Exception
├── SystemException
│   ├── ArgumentException → ArgumentNullException, ArgumentOutOfRangeException
│   ├── InvalidOperationException → ObjectDisposedException
│   ├── KeyNotFoundException, FormatException, NullReferenceException
│   ├── IOException → FileNotFoundException
│   └── OperationCanceledException → TaskCanceledException   ← zrušení (G3)
├── HttpRequestException
└── AppException → NotFoundException, ConfigException, …        (tvoje hierarchie)
```

| Go | C# |
|---|---|
| sentinel `ErrNotFound`, typ `*NotFoundError` | třída `NotFoundException : AppException` |
| `fmt.Errorf("load %s: %w", id, err)` | `throw new NotFoundException("order", id, e)` → `InnerException` |
| `errors.As(err, &nf)` | `catch (NotFoundException nf)` a pak `nf.Id` |
| `errors.Unwrap(err)` | `e.InnerException` |
| `if err != nil { return err }` | nic: výjimka letí sama |
| zalogovat a `return err` | `catch (X e) { log…; throw; }` |

```csharp
public class AppException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class NotFoundException(string entity, string id, Exception? inner = null)
    : AppException($"{entity} {id} not found", inner)
{
    public string Entity { get; } = entity;
    public string Id { get; } = id;
}

try { return _totals[id]; }
catch (KeyNotFoundException e) { throw new NotFoundException("order", id, e); }  // %w
```

- **`throw;` vs `throw ex;`**: `throw;` pošle dál tutéž výjimku s **původním**
  stack trace. `throw ex;` ho přepíše: vrchní rámec je pak tvoje `catch`, ne místo
  chyby (analyzátor hlásí `CA2200`). Novou výjimku házej vždy s příčinou:
  `throw new X("…", e)`.
- 🧨 Jako `except` v Pythonu i `catch` vidí jen **vrchní** typ. Zabalíš-li
  `NotFoundException` do `StorageException`, `catch (NotFoundException)` už nezabere
  (Go `errors.As` prochází celý řetěz). Bal tam, kde měníš úroveň abstrakce.
- `catch` bloky se zkouší **shora dolů**, specifický typ dej nad obecný.
- `finally` běží vždy, i po `return` (až po vyhodnocení návratové hodnoty);
  `return` uvnitř `finally` je `CS0157`.
- `catch (Exception)` jen na **hranici** (middleware, smyčka workeru) a s logem.
  Chytí i `OperationCanceledException`, takže spolkne zrušení (G3).

### Filtry `when`

```csharp
try { await client.GetAsync(url); }
catch (ApiException e) when (e.Status == 404) { return null; }
catch (ApiException e) when (e.Status >= 500) { /* retry */ }

catch (Exception e) when (e is FormatException or OverflowException)   // víc typů jedním catch
{
    throw new ConfigException(key, "not an integer", e);
}
```

Filtr se vyhodnotí **před** rozbalením zásobníku: `finally` ve volaných metodách
ještě neproběhly a výjimka, kterou filtr nepustí (`false`), letí dál netknutá,
jako by `catch` neexistoval. Proto je filtr lepší než `catch { if (…) …; else throw; }`.
Trik na logování bez chycení: `catch (Exception e) when (Log(e))`, kde `Log` vrací `false`.

### Výjimky vs Result

„Výjimky pro výjimečné stavy": nedostupná DB, porušený invariant, bug. Očekávaný
výsledek (uživatel nenalezen, neplatný vstup, nedostatek peněz) je běžná větev a
spousta týmů ho vrací jako hodnotu. Výjimka je navíc řádově dražší než `return`
(sbírá stack trace), v horké smyčce nehraje.

```csharp
readonly record struct Result<T>(bool IsOk, T? Value, string? Error)
{
    public static Result<T> Ok(T value) => new(true, value, null);
    public static Result<T> Fail(string error) => new(false, default, error);
}
// volající: ParsePort(raw) switch { { IsOk: true, Value: var p } => …, { Error: var e } => … }
```

Kde ho uvidíš: validace sbírající víc chyb, doménové služby v „clean architecture"
týmech (knihovny FluentResults, ErrorOr, OneOf), `TryParse` / `TryGetValue` vzor
v samotném .NET (`bool` + `out`). V ASP.NET se běžně kombinuje obojí: služba hodí
`NotFoundException` a exception handler ji převede na 404 ProblemDetails (G5), nebo
služba vrátí `null` / Result a endpoint vrátí `TypedResults.NotFound()` (G4).
→ `examples/03-exceptions-and-using.cs`

> Věta na pohovor: **„Chyby jsou třídy pod jedním kořenem s daty ve vlastnostech.
> Příčinu balím do `InnerException`, to je `%w`. Dál posílám `throw;`, nikdy
> `throw ex;`, a podmíněné chytání píšu filtrem `when`. Očekávané stavy vracím jako
> hodnotu, výjimky nechávám na opravdové chyby."**

## 6. `IDisposable` a `using` — C# `defer`

```csharp
using var stream = File.OpenRead(path);           // using declaration: Dispose na konci bloku
using var reader = new StreamReader(stream);      // uklízí se pozpátku: reader, pak stream
await using var output = File.Create(outPath);    // IAsyncDisposable → await DisposeAsync()

using (var tx = new Transaction(log))             // using block: Dispose na konci závorky
{
    tx.Commit();
}
```

| Go | C# |
|---|---|
| `defer f.Close()` | `using var f = …` |
| `defer` běží na konci **funkce** | `using var` na konci **bloku**, `using (…) {}` na konci závorky |
| úklid volá volající | úklid je v typu (`Dispose`), volající jen napíše `using` |
| `defer tx.Rollback()` + `tx.Commit()` | `Dispose` dělá rollback, pokud nebyl `Commit` |

`using` je cukr pro `try { … } finally { x?.Dispose(); }`, takže běží i po výjimce.
Vlastní `Dispose` má být **idempotentní** a po něm metody házejí
`ObjectDisposedException`. Finalizer a plný „dispose pattern" jen pro nespravované
prostředky, v aplikačním kódu skoro nikdy. ⚠️ `HttpClient` je `IDisposable`, ale
`using` na něj per request je klasická chyba (vyčerpané sockety): bere se z DI přes
`IHttpClientFactory` (G4).

## 7. LINQ

| Go (smyčka) | Python | C# LINQ |
|---|---|---|
| `if cond { out = append(out, x) }` | `[x for x in xs if c]` | `Where(x => c)` |
| `out = append(out, f(x))` | `map`, comprehension | `Select(f)` |
| `slices.ContainsFunc` | `any(…)` | `Any(pred)` / `All(pred)` |
| `m[k] = append(m[k], x)` | `defaultdict(list)` | `GroupBy(key)` / `ToLookup(key)` |
| `sort.SliceStable` | `sorted(key=…)` | `OrderBy(k).ThenBy(k2)` |
| `slices.Chunk` | `batched(xs, n)` | `Chunk(n)` |
| ruční `map[k]int` | `Counter` | `CountBy(key)` (.NET 9) |
| ruční reduce | `functools.reduce` | `Aggregate(seed, f)` / `AggregateBy` (.NET 9) |
| `iter.Seq` | generátor | `IEnumerable<T>` + `yield return` |

Query syntaxi (`from o in orders where … select …`) uvidíš ve starším kódu; piš method syntax.

### 🧨 Deferred execution

```csharp
var calls = 0;                    // orders = 6 objednávek z examples/04
var expensive = orders.Where(o => { calls++; return o.Total > 60; });
// calls == 0: Where jen postavil recept
expensive.Count();        // projde všech 6 → calls = 6
expensive.Any();          // znovu od začátku, zastaví na první shodě → calls = 7
var list = expensive.ToList();   // potřetí; dál už čteš z listu
```

- `Where`, `Select`, `OrderBy`, `GroupBy`, `Skip`, `Take` jsou **líné**: vrací
  `IEnumerable<T>`, který se počítá při každém `foreach`. `ToList`, `ToArray`,
  `ToDictionary`, `Count`, `Sum`, `First`, `Any` výčet **spustí**.
- 🧨 **Vícenásobný výčet**: proměnnou s dotazem projdeš dvakrát = dvakrát
  predikát, dvakrát dotaz do DB, nebo výjimka u streamu, který jde přečíst jen
  jednou. Rider to podtrhne („Possible multiple enumeration"), analyzátor `CA1851`.
- 🧨 Dotaz vidí stav zdroje **při výčtu**: `source.Select(x => x * 2)` a pak
  `source.Add(4)` → výsledek obsahuje i `8`. Ven ze služby vracej `ToList()`, ne
  líný dotaz nad vnitřním stavem.
- Pravidlo: v metodě materializuj **jednou**, tam kde potřebuješ výsledek; parametr
  `IEnumerable<T>` projdi jen jednou.

### `First` / `Single` / `…OrDefault`

| | 0 prvků | 1 prvek | víc prvků |
|---|---|---|---|
| `First` | 🧨 `InvalidOperationException` | prvek | první |
| `FirstOrDefault` | `default` (`null`, 🧨 `0` u `int`) | prvek | první |
| `Single` | `InvalidOperationException` | prvek | `InvalidOperationException` |
| `SingleOrDefault` | `default` | prvek | 🧨 `InvalidOperationException` |

Hlášky: `Sequence contains no matching element`, `Sequence contains more than one
matching element`. `Single` použij, když víc výsledků znamená poškozená data
(hledání podle Id): `First` by chybu tiše schoval. `Max` / `Min` / `MaxBy` na
prázdné sekvenci hodí u value typů (`int`, `decimal`) a vrátí `null` u referenčních
a nullable typů; `Average` hází vždy.

### Seskupení, slovníky, řazení

```csharp
var revenue = orders
    .Where(o => o.Status == "paid")
    .GroupBy(o => o.Customer)                         // skupiny v pořadí prvního výskytu klíče
    .ToDictionary(g => g.Key, g => g.Sum(o => o.Total));

var top = revenue
    .OrderByDescending(kv => kv.Value)
    .ThenBy(kv => kv.Key, StringComparer.Ordinal)     // druhý klíč: ThenBy, ne další OrderBy
    .Take(3)
    .ToList();
```

- 🧨 `ToDictionary` při duplicitním klíči hodí `ArgumentException: An item with
  the same key has already been added. Key: ann`. Víc hodnot na klíč → `GroupBy`
  nebo `ToLookup` (chybějící klíč vrátí prázdnou sekvenci, ne výjimku).
- 🧨 Indexer `dict[k]` na chybějícím klíči hází `KeyNotFoundException` (Go vrátí
  zero value). Čti přes `TryGetValue` nebo `GetValueOrDefault`.
- `OrderBy` je **stabilní**, `OrderByDescending` taky (shody zůstanou v pořadí
  vstupu). 🧨 `OrderBy(…).Reverse()` otočí i shody. 🧨 `OrderBy(a).OrderBy(b)`
  řadí primárně podle `b`, `a` přepíše; správně `OrderBy(a).ThenBy(b)`.
- 🧨 Výchozí řazení stringů je **kulturní**: `["dan", "Zed", "ann", "Bob"]` dá
  `ann, Bob, dan, Zed`. Go a `StringComparer.Ordinal` dají `Bob, Zed, ann, dan`.
  Pro deterministické klíče předávej `StringComparer.Ordinal`.
- `Dictionary` pořadí **nezaručuje**: po `Remove` + `Add` nový klíč obsadí volný
  slot. Pořadí vložení drží `OrderedDictionary<TKey, TValue>` (.NET 9).

### Další operátory, které se hodí

```csharp
orders.Aggregate(0m, (acc, o) => acc + o.Total);           // reduce se seedem
orders.Chunk(100);                                         // dávky po 100 (poslední kratší)
orders.DistinctBy(o => o.Customer);                        // první objednávka každého zákazníka
orders.CountBy(o => o.Status);                             // .NET 9: KeyValuePair<status, počet>
orders.AggregateBy(o => o.Customer, 0m, (acc, o) => acc + o.Total);   // .NET 9: suma po klíči bez GroupBy
orders.Index();                                            // .NET 9: (Index, Item)
orders.MaxBy(o => o.Total);                                // prvek s maximem (ne maximum samotné)
```

`CountBy` a `AggregateBy` (.NET 9) nestaví skupiny v paměti jako `GroupBy`. Ve
starších codebasech uvidíš `GroupBy(k).Select(g => (g.Key, g.Count()))`.
→ `examples/04-linq-deferred-execution.cs`

### `IEnumerable<T>` vs `IQueryable<T>`

`IEnumerable<T>` + lambdy = **LINQ to Objects**: kód běží v paměti tvého procesu.
`IQueryable<T>` (EF Core `DbSet<T>`) + stejně vypadající lambdy = **expression
tree**, který EF přeloží do SQL a pošle do DB až při výčtu (`ToListAsync`).
Jakmile zavoláš `AsEnumerable()` nebo `ToList()`, zbytek dotazu běží v paměti:
`db.Orders.ToList().Where(…)` stáhne celou tabulku. Metoda, kterou EF neumí
přeložit, hodí `InvalidOperationException … could not be translated`. Víc v G6.

### `yield return` — líný iterátor

```csharp
static IEnumerable<string> Ids(string prefix, int count)
{
    if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));   // 🧨 až při prvním výčtu
    for (var i = 1; i <= count; i++)
        yield return $"{prefix}{i}";
}

var ids = Ids("a", -1);           // nic se nestane, tělo neběží; ids.ToList() teprve hodí
```

Iterátor je Go `iter.Seq[T]` / Python generátor: volající si tahá hodnoty po
jedné a `Take(2)` vyrobí jen dvě. 🧨 Celé tělo včetně validace argumentů běží až
při prvním `MoveNext`, takže chyba vyletí daleko od volání. Oprava: veřejná metoda
bez `yield` zkontroluje argumenty (`ArgumentOutOfRangeException.ThrowIfNegative(count)`)
a vrátí lokální iterátorovou funkci.

> Věta na pohovor: **„LINQ je líný: `Where` a `Select` staví recept, který se
> spustí až při výčtu, a každý další výčet ho spustí znovu. Proto materializuju
> jednou přes `ToList`, druhý klíč řadím `ThenBy`, a `Single` beru tam, kde víc
> výsledků znamená chybu v datech."**

## 8. Shrnutí — pravidla do kapsy

| Past | Správně |
|---|---|
| třída „splňuje" interface tvarem jako v Go | explicitně `class X : IFoo` |
| `List<Animal>` jako parametr | `IEnumerable<Animal>` / `IReadOnlyList<Animal>` |
| `(Status)42`, `Enum.TryParse("42")` | `Enum.IsDefined`, `_ => throw` ve `switch` |
| `Equals` bez `GetHashCode` (nebo bez `==`) | všechno ze stejných polí + `IEquatable<T>` |
| `object a == object b` | `Equals`, nebo konkrétní typ |
| record s `List<T>` jako hodnotový objekt | vlastní `Equals` se `SequenceEqual` (i `ImmutableArray` porovná referenci) |
| změna pole, ze kterého se počítá hash klíče | neměnné klíče (record, `init`) |
| `throw ex;` | `throw;`, nebo `throw new X("…", ex)` |
| `catch { if (…) … else throw; }` | `catch (X e) when (…)` |
| `catch (Exception)` hluboko v kódu | nejužší typ; `Exception` jen na hranici s logem |
| dvakrát projitý `IEnumerable` | jeden průchod nebo `ToList()` jednou |
| `First` při hledání podle Id | `Single` / `SingleOrDefault` |
| `ToDictionary` s možnými duplicitami | `GroupBy` / `ToLookup` |
| `OrderBy(a).OrderBy(b)`, `OrderBy().Reverse()` | `OrderBy(a).ThenBy(b)`, `OrderByDescending` |
| `Skip(-1)` / `Take(-1)` „to ošetří" | `ArgumentOutOfRangeException.ThrowIfNegative` |
| validace v metodě s `yield` | obal bez `yield` + lokální iterátor |

## Kontrolní otázky

1. Čím se liší interface od abstract class (stav, počet, sdílený kód)? Proč
   `email.SendMany(...)` na proměnné typu `EmailNotifier` neprojde, když
   `INotifier` má `SendMany` jako default metodu, a proč jde `List<Dog>` předat
   do parametru `IEnumerable<Animal>`, ale ne `List<Animal>`?
2. Napiš z hlavy C# obdobu Go `fmt.Errorf("load order %s: %w", id, err)` a
   `errors.As`. Co se stane se stack trace u `throw ex;` proti `throw;`, kdy
   proběhne filtr `when` vůči `finally` ve volané metodě, a proč `catch
   (NotFoundException)` nezabere, když ji někdo zabalil do `StorageException`?
3. Co vypíše `var q = list.Where(x => { n++; return x > 1; }); q.Count(); q.Count();`
   pro `list = [1, 2, 3]` (hodnota `n`)? Kdy hodí `First`, `Single` a
   `SingleOrDefault`, a jak napíšeš řazení zákazníků podle tržby sestupně a při
   shodě podle jména (ordinálně) vzestupně?
