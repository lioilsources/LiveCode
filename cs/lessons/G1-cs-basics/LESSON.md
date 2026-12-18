# G1 — C# pro Go vývojáře

> C# je ti po Go bližší, než vypadá: statické typy, kompilátor, `struct` jako
> hodnota. Dvě věci tě ale první den kousnou. Za prvé **`class` je reference**:
> `b = a` nekopíruje objekt, jen odkaz, a `==` se ptá „je to tentýž objekt?".
> Za druhé **nullable reference types jsou jen varování**: `string` bez otazníku
> za běhu klidně obsahuje `null`, stejně jako Python type hint nebo TS typ po
> `JSON.parse`. Když si tyhle dvě věci srovnáš, většina „co to vypíše" přestane
> být chyták a bude ti jasné, proč ASP.NET validuje vstup na hranici.

## 1. Model běhu: IL, JIT, CLR

`dotnet build` přeloží C# do **IL** (bytecode nezávislý na CPU) v `.dll` a za běhu
ho **CLR** (runtime s GC a thread poolem) metodu po metodě JIT-kompiluje do
nativního kódu, napoprvé rychle, horké metody pak znovu a lépe (tiered compilation).
Go dělá native binárku předem; .NET to umí taky (Native AOT), ale backend běží
typicky na JIT.

| | Go | C# / .NET |
|---|---|---|
| výstup buildu | jedna nativní binárka | `.dll` s IL + runtime (nebo self-contained / AOT) |
| typy za běhu | žádná reflexe navíc | **reflexe všude**: typy, atributy, generika jsou skutečná (DI, JSON, ASP.NET na tom stojí) |
| balíček | `go.mod` | `.csproj` (`<PackageReference>`), NuGet |
| `go run main.go` | | `dotnet run app.cs` (soubor, .NET 10) nebo `dotnet run` v projektu |

Kompilátor hlídá typy **před spuštěním** jako v Go, ale navíc má dědičnost,
výjimky, přetěžování operátorů a `null`. Viditelnost nedělá velké písmeno, ale
klíčová slova: `public`, `internal` (celé assembly, ≈ Go package-private, jen
širší), `private` (default pro členy třídy), `protected`.

> Věta na pohovor: **„C# se překládá do IL a za běhu ho JIT v CLR kompiluje do
> nativního kódu. Runtime nese plnou typovou informaci, na které stojí reflexe,
> DI kontejner i serializace."**

## 2. Value vs reference typy

Tohle je **ta** kapitola. V Go rozhoduješ ty, jestli předáš `T` nebo `*T`. V C#
o tom rozhoduje **deklarace typu**:

| Deklarace | Druh | `b = a` | `==` | Go obdoba |
|---|---|---|---|---|
| `struct` | value | **kopie** | jen když ho definuješ | `T` |
| `class` | reference | **sdílený objekt** | **reference** (identita) | `*T` |
| `record` (= `record class`) | reference | sdílený objekt | **hodnota** (všechna pole) | `*T`, ale `==` jako u `T` |
| `record struct` | value | kopie | hodnota | `T` s `==` |

```csharp
var c1 = new PointClass { X = 1, Y = 2 };
var c2 = c1;                    // druhý odkaz na TENTÝŽ objekt
c2.X = 99;                      // c1.X == 99

var r1 = new PointRecord(1, 2);
var r2 = new PointRecord(1, 2);
r1 == r2;                       // True: record porovnává hodnotu
new PointClass() == new PointClass();   // False: class porovnává reference

record PointRecord(int X, int Y);       // positional record: ctor, init properties,
                                        // Equals, GetHashCode, ToString, Deconstruct
```

**Analogie:** `struct` je **papír**, `b = a` ho okopíruje. `class` je **adresa
na papírku**, `b = a` okopíruje adresu a oba papírky vedou do stejného domu.
`record` je adresa, u které se `==` nejde podívat na adresu, ale **do domu**.

Co dělá record navíc:

- `with` = kopie se změnou: `var moved = r1 with { X = 10 };` (originál zůstává,
  ≈ `{...obj, x: 10}` v TS). Funguje na recordu a structu, na obyčejné class ne
  (`CS8858`).
- `ToString()` vypíše obsah: `PointRecord { X = 1, Y = 2 }`; obyčejná class
  vypíše jen jméno typu.
- `Equals` a `GetHashCode` ze stejných polí → jde rovnou do `HashSet` a jako klíč
  `Dictionary`. 🧨 Class bez nich dva „stejné" objekty v `HashSet` nesloučí.

⚠️ `with` dělá **mělkou** kopii: record s `List<string>` uvnitř sdílí tentýž list.
A hodnotová rovnost u listu porovná **referenci listu**, ne prvky.

Metoda dostane **kopii structu, ale odkaz na class** (`examples/01`, bod 5).
Chceš-li struct měnit uvnitř metody, předej ho `ref` (≈ `*T`). V praxi: `struct`
jen na malé immutable hodnoty (`readonly record struct Money`), jinak `class`
nebo `record`. DTO a události = `record`, služby = `class`.

**Boxing.** Když value type (`int`, struct) uložíš do `object` nebo do proměnné
typu interface, runtime vyrobí na haldě objekt s **kopií** hodnoty. Změna
originálu se v boxu neprojeví, každý box je alokace (pro GC) a `==` mezi dvěma
`object` porovná reference: `object o1 = 5, o2 = 5; o1 == o2` je `False`,
`o1.Equals(o2)` je `True`. Generika (`List<int>`) boxing nedělají, staré
`ArrayList` ano.

> Věta na pohovor: **„`class` je reference type, přiřazení sdílí objekt a `==`
> porovnává identitu. `struct` se kopíruje. `record` je class s hodnotovou
> rovností a `with`, ideální na DTO a immutable data."**

Spusť `dotnet run lessons/G1-cs-basics/examples/01-values-and-references.cs`.

## 3. Properties, `init`, `required`, primary constructors

V C# se pole ven nevystavují; veřejné API třídy jsou **properties** (getter/setter,
které se čtou jako pole). Go má jen pole a metody `Name()`.

```csharp
public class Order
{
    public required string Id { get; init; }      // musí se nastavit při vytvoření, pak už ne
    public string? Note { get; set; }             // klasická čtecí/zápisová
    public OrderStatus Status { get; private set; } = OrderStatus.New;   // zvenku jen čtení
    public List<OrderLine> Lines { get; } = [];   // get-only: referenci nezměníš, obsah ano ⚠️
    public long Total => Lines.Sum(l => l.Quantity * l.UnitPrice);      // počítaná, bez úložiště

    public int DiscountPercent                    // C# 14 `field` = skryté úložiště property
    {
        get;
        set => field = value is >= 0 and <= 100
            ? value
            : throw new ArgumentOutOfRangeException(nameof(value), value, "0..100");
    }
}

var order = new Order { Id = "o-1", Note = "fragile" };   // object initializer
order.Id = "o-2";        // ❌ CS8852: Init-only property … can only be assigned in an object initializer …
new Order();             // ❌ CS9035: Required member 'Order.Id' must be set in the object initializer …
```

| Zápis | Kdo smí zapsat | Kdy |
|---|---|---|
| `{ get; set; }` | kdokoli | kdykoli |
| `{ get; private set; }` | jen třída sama | kdykoli (metody `Pay()`, `Cancel()`) |
| `{ get; init; }` | kdokoli | jen v initializeru / konstruktoru / `with` |
| `required … { get; init; }` | kdokoli a **musí** | při vytvoření, jinak chyba kompilace |
| `{ get; }` | jen konstruktor | při vytvoření |
| `=> výraz` | nikdo | počítá se při každém čtení |

**Primary constructor** (C# 12) dá parametry konstruktoru rovnou do hlavičky
třídy. Tvar každé služby:

```csharp
public sealed class SessionService(IClock clock, TimeSpan ttl)   // ≈ func NewSessionService(clock Clock, ttl time.Duration)
{
    private readonly Dictionary<string, DateTimeOffset> _expiresAt = [];

    public DateTimeOffset Start(string userId) => _expiresAt[userId] = clock.UtcNow + ttl;
}
```

⚠️ Parametr primary constructoru **není `readonly` pole**: uvnitř třídy jde
přepsat (`clock = null!` se zkompiluje). Kdo chce jistotu, napíše
`private readonly IClock _clock = clock;`. U **recordu** dělá primary constructor
něco jiného: vyrobí veřejné `init` properties (`record Money(long Amount, string Currency)`).

> Věta na pohovor: **„Na DTO používám `record` nebo `required init` properties,
> takže objekt po vytvoření nejde rozbít. Stav, který se mění, má `private set`
> a mění ho jen metoda třídy, která hlídá pravidla."**

## 4. Nullable reference types: jen varování 🧨

Tohle je C# dvojče „type hinty za běhu neplatí" z F1 a „typy zmizí po kompilaci"
z D1. S `<Nullable>enable</Nullable>` (default nových projektů, v tracku všude)
píšeš `string?` pro „může být null" a `string` pro „nemá být null". Kompilátor
pak dělá **flow analysis** a varuje. **Za běhu se nic nekontroluje**: `string`
i `string?` je tentýž typ `System.String` a null do něj projde.

```csharp
string? nickname = null;
nickname.Length;                   // ⚠️ CS8602: Dereference of a possibly null reference.
nickname?.Length;                  // ?.  → null místo NullReferenceException (int?)
var display = nickname ?? "anon";  // ??  → default jen za null
nickname ??= "guest";              // ??= → přiřaď, je-li null
nickname!.Length;                  // !   → „věř mi": varování zmizí, NRE za běhu zůstane
string name = null;                // ⚠️ CS8600: Converting null literal or possible null value to non-nullable type.
```

Kudy se null dostane do `string` bez otazníku (`examples/04`):

1. **Deserializace.** `{"id": 1}` do `class UserDto { public string Name { get; set; } = null!; }`
   → `Name` je `null`, kompilátor mlčí. `"name": null` taky. JSON o anotacích neví.
2. **`null!`** — typická „oprava" varování `CS8618` (non-nullable property
   neinicializovaná v konstruktoru). Varování zmizí, null zůstane.
3. **`!` na volání**, kód bez anotací (starší knihovny), reflexe, `default(T)`.

| Kdo | Kdy | Co hlídá |
|---|---|---|
| kompilátor (NRT) | build, editor | varování CS86xx; v CI `<TreatWarningsAsErrors>` |
| `required` + System.Text.Json | deserializace | že klíč **přišel** (`JsonException`); explicitní `null` ale projde |
| `RespectNullableAnnotations = true` (.NET 9+) | deserializace | null do `string` → `JsonException` |
| `AddValidation()` + `[Required]` (G4) | na hranici HTTP | 400 ProblemDetails |
| `ArgumentNullException.ThrowIfNull(x)` | za běhu, veřejné API | guard clause |

⚠️ `int?` je jiný příběh: je to skutečný typ `Nullable<int>` s `.HasValue`
a `.Value`, rozdíl existuje i za běhu. A `??` reaguje **jen na null**: `0 ?? 20`
dá `0`. Past s `||` z JS / `or` z Pythonu v C# nemáš, protože `if` chce `bool`.

🧨 Výchozí `JsonSerializer` je **case-sensitive**: `"name"` se na `Name` nenamapuje
a property zůstane `null`. ASP.NET používá `JsonSerializerDefaults.Web`
(camelCase, case-insensitive); v ručním kódu ho zadej taky.

> Věta na pohovor: **„Nullable reference types jsou statická analýza, ne kontrola
> za běhu. `string` z deserializace klidně obsahuje null, takže vstup validuju na
> hranici a veřejné API hlídám `ArgumentNullException.ThrowIfNull`."**

## 5. Stringy

`string` je **immutable reference type**, ale `==` je přetížené a porovnává
**obsah**. Každá „změna" (`ToUpper`, `Replace`, `+`) vrací nový string. Uvnitř je
UTF-16: `Length` počítá UTF-16 jednotky (`"žluťoučký".Length` je 9, `"👍".Length`
je 2), Go `len()` počítá bajty UTF-8 (13).

```csharp
var s = $"{name} platí {price:F2} | {n:D3} | [{n,5}] | {1234567:N0}";   // ≈ fmt.Sprintf
var json = $$"""{"name": "{{name}}"}""";    // raw string literal: uvozovky bez escapování
s[0] = 'x';                                  // ❌ CS0200: Property or indexer 'string.this[int]' cannot be assigned to -- it is read only
word[1..4]; word[^1];                        // range a index od konce

string.Equals(a, b, StringComparison.OrdinalIgnoreCase);   // ✅ ne a.ToLower() == b.ToLower()
path.StartsWith("api/", StringComparison.Ordinal);
var sb = new StringBuilder();                // ≈ strings.Builder; ve smyčce místo +=
string.Join(", ", parts);  "a, b".Split(',', StringSplitOptions.TrimEntries);
string.IsNullOrWhiteSpace(s);
```

🧨 `==` vybírá operátor podle **statického typu**: `(object)s1 == (object)s2` je
porovnání referencí a pro dva stejné stringy postavené za běhu vrátí `False`.
🧨 `ToString("F2")`, `double.Parse` a `ToUpper()` bez argumentu používají
**aktuální kulturu**: na českém stroji `12.5.ToString("F2")` je `"12,50"`.
Pro data (JSON, logy, klíče) `CultureInfo.InvariantCulture` a `ToUpperInvariant()`.

## 6. Kolekce na jedné stránce

| Typ | Literál | Go obdoba | Pozor |
|---|---|---|---|
| `T[]` | `int[] a = [1, 2, 3];` | pole `[3]int`, ale **reference** | pevná délka; `a[9]` → `IndexOutOfRangeException` |
| `List<T>` | `List<int> xs = [1, 2];` | slice | `xs[9]` → `ArgumentOutOfRangeException`; `Count`, ne `Length` |
| `Dictionary<K,V>` | `new() { ["pen"] = 3 }` | `map[K]V` | **indexer na chybějící klíč hází** `KeyNotFoundException` |
| `HashSet<T>` | `HashSet<string> s = ["a"];` | `map[T]struct{}` | `Add` vrací `false`, když prvek už je |
| `IEnumerable<T>` | | iterátor | líné; LINQ a deferred execution v G2 |

```csharp
List<int> more = [0, .. list, 5];                   // collection expression + spread (≈ append(xs, ys...))

stock["paper"];                                     // 🧨 KeyNotFoundException (Go by dal 0)
if (stock.TryGetValue("ink", out var ink)) { }      // ≈ v, ok := m["ink"]
stock.GetValueOrDefault("paper");                   // 0 (default(int))
stock.GetValueOrDefault("paper", -1);               // vlastní default
stock["paper"] = 10;                                // zápis: přidá nebo přepíše
stock.Add("pen", 1);                                // 🧨 ArgumentException, když klíč už je; TryAdd vrátí false

var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);       // comparer = pravidlo rovnosti
var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
counts[word] = counts.GetValueOrDefault(word) + 1;  // počítadlo ≈ m[w]++
```

⚠️ Pořadí `Dictionary` není garantované (bez mazání v praxi drží pořadí vložení,
ale nespoléhej na to; Python dict ho garantuje). Na pořadí je `List`, `SortedDictionary`
nebo `OrderedDictionary<K,V>` (.NET 9+). Parametry typuj co nejobecněji
(`IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyDictionary<K,V>`), vracej konkrétní typ.
Viz `examples/02-strings-and-collections.cs`.

## 7. `switch` expression a pattern matching

Go type switch, který umí i rozbalovat, porovnávat a podmínky. Na pohovoru je to
nejkratší cesta k čistému stavovému automatu.

```csharp
static string Render(Notification n) => n switch
{
    Email { Subject: var subject, To: var to } => $"email to {to}: {subject}",   // property pattern
    Sms(var phone, var text) when text.Length > 10 => $"sms to {phone}: {text[..10]}…",  // positional + guard
    Sms(var phone, var text) => $"sms to {phone}: {text}",
    Push { Silent: true } => "silent push",                                     // konstanta v property
    Push p => $"push: {p.Title}",                                                // type pattern + proměnná
    _ => throw new ArgumentOutOfRangeException(nameof(n), n, "unknown notification"),   // discard
};

abstract record Notification;
record Email(string To, string Subject) : Notification;
record Sms(string Phone, string Text) : Notification;
record Push(string Title, bool Silent) : Notification;
```

| Pattern | Příklad | Matchne |
|---|---|---|
| konstanta, `or` | `200 or 201 => …` | rovnost |
| relational, `and` | `>= 400 and < 500 => …` | rozsah |
| type | `Push p => …` | `is Push`, naváže `p` |
| property | `Push { Silent: true }` | typ + hodnoty properties (i vnořeně) |
| positional | `Sms(var phone, _)` | přes `Deconstruct` (positional record) |
| list | `[var first, .., var last]` | tvar pole/listu; `..` = zbytek |
| tuple | `(state, ev) switch { (Initial, Authorized a) => … }` | dvojice naráz |
| `null` / `not null` | `x is null`, `x is not null` | ✅ správný test na null |
| discard | `_ => …` | cokoli (≈ `default`) |

Totéž funguje v `if`: `if (payload is int n and > 0)` (≈ Go `if n, ok := x.(int); ok && n > 0`).
Pořadí větví rozhoduje: první, která sedí, vyhrává; nedosažitelná větev je chyba
kompilace (`CS8510`).

🧨 **Exhaustivita.** Bez `_` kompilátor varuje **CS8509** (*The switch expression
does not handle all possible values of its input type…*) a za běhu nesedící hodnota
hodí `SwitchExpressionException`. Hierarchie recordů v C# **není uzavřená** (kdokoli
může přidat potomka), takže kompilátor úplnost u typů nedokáže, na rozdíl od TS
discriminated union. Proto poslední větev `_ => throw …`. U `enum` taky: enum je
jen číslo, `(Status)42` je platná hodnota. Viz `examples/03-records-and-patterns.cs`.

> Věta na pohovor: **„Na varianty dávám `abstract record` a potomky a větvím
> `switch` expression s property patterny. Poslední větev hodí výjimku, protože
> C# hierarchie nejsou uzavřené a kompilátor úplnost nezaručí."**

## 8. Metody, lambdy, closures

```csharp
static string Connect(string host, int port = 5432, TimeSpan? timeout = null) => …;
Connect("db", timeout: TimeSpan.FromSeconds(1));    // pojmenovaný argument přeskočí `port`

static int Sum(params ReadOnlySpan<int> xs) { … }  // ≈ nums ...int; Sum(1, 2, 3)
if (int.TryParse(raw, out var port)) { … }          // out = druhá návratová hodnota (≈ v, ok)
static (int Quotient, int Remainder) DivMod(int a, int b) => (a / b, a % b);   // tuple ≈ (int, int)
var (q, r) = DivMod(7, 2);

int Square(int x) => x * x;                          // local function: uvnitř metody, vidí její proměnné
Func<int, int> twice = x => x * 2;                   // lambda; Func<…, TResult>, Action<…> bez výsledku
```

⚠️ Default parametru musí být **konstanta** (`= 5432`, `= null`, `= default`), proto
`TimeSpan? timeout = null` a uvnitř `timeout ?? TimeSpan.FromSeconds(3)`. Mutable
default jako v Pythonu tedy v C# nevznikne. Aritmetika jako v Go: `-7 / 2` je `-3`,
`int` přetéká potichu (`checked { }` hodí `OverflowException`), `1 / 0` hodí
`DivideByZeroException`, `0.1 + 0.2` je `0.30000000000000004`; na peníze `decimal`
nebo celé centy v `long`.

**Closure** drží **proměnnou, ne hodnotu**. `foreach` má od C# 5 novou proměnnou
v každé iteraci, **`for` ne** (Go to opravilo pro oba cykly ve verzi 1.22):

```csharp
for (var i = 0; i < 3; i++) handlers.Add(() => i);      // 🧨 3, 3, 3
foreach (var x in items) handlers.Add(() => x);          // ✅ 0, 1, 2
for (var i = 0; i < 3; i++) { var copy = i; handlers.Add(() => copy); }   // ✅ lokální kopie
```

## 9. Statické třídy a extension metody

C# nemá funkce mimo třídu (top-level statements jsou jen syntaxe pro `Main`).
Bezstavové helpery patří do `static class` (≈ funkce v Go balíčku). Do ní patří
i **extension metody**: statická metoda s `this` u prvního parametru se volá jako
metoda instance. Tak funguje celý LINQ (`xs.Where(…)`) i `builder.Services.AddScoped<…>()`.

```csharp
public static class StringExtensions
{
    public static string? OrNull(this string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
"  hello ".OrNull();           // "hello"; přeloží se na StringExtensions.OrNull("  hello ")
```

C# 14 přidal blok `extension(string s) { public string Shout => … }`, který umí
i extension **properties**; v existujícím kódu uvidíš skoro jen `this` parametr.
Extension metoda nevidí `private` členy a je vidět jen s `using` jejího namespace.

## 10. Interface a injekce konstruktorem

Go interface je splněný **implicitně** (stačí mít metody). C# interface se
implementuje **explicitně**: `class SystemClock : IClock`. Tvar je ale stejný jako
v Go: služba závisí na rozhraní, implementaci dostane konstruktorem, test podstrčí fake.

```csharp
public interface IClock { DateTimeOffset UtcNow { get; } }            // ≈ type Clock interface { Now() time.Time }

public sealed class SystemClock : IClock                             // explicitní `: IClock`
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public sealed class SessionService(IClock clock, TimeSpan ttl)       // závislost zvenku
{
    private readonly Dictionary<string, DateTimeOffset> _expiresAt = [];   // stav instance
    public DateTimeOffset Start(string userId) => _expiresAt[userId] = clock.UtcNow + ttl;
    public bool IsActive(string userId) =>
        _expiresAt.TryGetValue(userId, out var expiresAt) && clock.UtcNow < expiresAt;
}

// produkce (G4):  builder.Services.AddSingleton<IClock, SystemClock>();
// test:           new SessionService(new FakeClock(t0), TimeSpan.FromMinutes(30))
```

| Go | NestJS (D) | FastAPI (F) | ASP.NET Core |
|---|---|---|---|
| `NewService(clock Clock)` v `main()` | `constructor(private clock: Clock)` + `@Injectable` | `Depends(get_clock)` | konstruktor + `builder.Services.Add…` |

Konvence: interface začíná `I`, služby jsou `sealed class`, závislosti `private
readonly` nebo parametry primary constructoru. ⚠️ `static` stav (pole, `static
Dictionary`) je sdílený celou aplikací a testy se o něj perou; stav patří instanci.
Na čas má .NET vestavěný `TimeProvider` (v testech `FakeTimeProvider`, G3/G6);
vlastní `IClock` je tvar, který znáš z Go. Interface smí mít i default metodu
(volatelnou jen přes proměnnou typu interface).

> Věta na pohovor: **„Třídy závisí na interface a dostávají ho konstruktorem,
> o životnost se stará DI kontejner. V testu podstrčím fake bez mockovací
> knihovny, stejně jako v Go."**

## 11. Výjimky na jedné stránce

Chyba je **výjimka**, ne návratová hodnota. Letí zásobníkem, dokud ji někdo
nechytí; nechycená ukončí proces (v ASP.NET ji chytí middleware → 500, G5).

```csharp
public sealed class InvalidTransitionException(string from, string to)
    : Exception($"invalid transition: {from} -> {to}");      // vlastní typ ≈ var ErrX = errors.New

try
{
    var port = int.Parse(raw);                                // FormatException
}
catch (FormatException e) when (raw.Length > 0)               // filtr ≈ errors.As + podmínka
{
    throw new ConfigException($"bad port: {raw}", e);         // inner exception ≈ %w
}
finally { … }                                                 // ≈ defer

using var file = File.OpenRead(path);                         // Dispose na konci bloku ≈ defer f.Close()
```

| Go | C# |
|---|---|
| `return fmt.Errorf("…: %w", err)` | `throw new XException("…", inner)` |
| `if err != nil { return err }` | nic, výjimka propadne sama |
| `errors.As(err, &target)` | `catch (NotFoundException e)` (i potomci) |
| `defer` | `finally`, `using` |
| `(T, bool)` | `bool TryX(…, out T value)` — pattern pro očekávané selhání |

⚠️ Přehoď dál `throw;`, ne `throw e;` (ten přepíše stack trace). Nechytej holé
`Exception`, jen abys ho spolkl. Validace argumentů: `ArgumentNullException`,
`ArgumentOutOfRangeException`, `ArgumentException`; špatný stav objektu:
`InvalidOperationException`. Hierarchie, `when`, `using` a `IAsyncDisposable` jsou v G2.

## 12. Namespaces, usings, top-level statements

```csharp
namespace Shop.Orders;                 // file-scoped namespace: platí pro celý soubor (≈ package)

using System.Text.Json;                // ≈ import; global using platí pro celý projekt
using Json = System.Text.Json.JsonSerializer;   // alias
```

- **Namespace ≠ adresář ≠ assembly.** Konvence je kopírovat strukturu složek,
  jazyk to nevynucuje. Projekt (`.csproj`) = assembly = jednotka buildu (≈ Go modul).
- **Implicit usings** (`<ImplicitUsings>enable`) přidají `System`, `System.Linq`,
  `System.Collections.Generic`, `System.Threading.Tasks`… do každého souboru.
- **Top-level statements:** soubor s kódem mimo třídu je `Main` (≈ `func main()`).
  Smí být jen jeden na projekt; typy (`record`, `class`) píšeš **pod** kód. Tak
  vypadají `Program.cs` v ASP.NET i `examples/` tohohle tracku.
- Ve starších projektech uvidíš `namespace X { … }` s blokem, `class Program
  { static void Main(…) }` a `Startup.cs`; znamená to totéž, jen ukecaněji.
- Kód drillů a exercise je kvůli stručnosti v globálním namespace (bez `namespace`).

## 13. Shrnutí — pravidla do kapsy

| Past | Správně |
|---|---|
| `b = a` u class „kopíruje" | sdílí objekt; kopie `with` (record) nebo ruční |
| `==` u class porovná obsah | porovná reference; hodnotová rovnost = `record` |
| class jako klíč `Dictionary` / prvek `HashSet` | `record`, nebo `Equals` + `GetHashCode` ze stejných polí |
| `string` bez `?` „nemůže být null" | NRT jsou varování; validace na hranici, `ThrowIfNull` |
| `= null!`, `x!.Foo` na umlčení | oprav typ (`string?`) nebo hodnotu (`required`) |
| `dict[key]` na možná chybějící klíč | `TryGetValue` / `GetValueOrDefault` |
| `a.ToLower() == b.ToLower()` | `string.Equals(a, b, StringComparison.OrdinalIgnoreCase)` |
| `ToString("F2")` / `Parse` bez kultury | `CultureInfo.InvariantCulture` pro data |
| `s += …` ve smyčce | `StringBuilder` / `string.Join` |
| lambda v `for` chytí `i` | lokální kopie v těle, nebo `foreach` |
| `switch` bez `_` | `_ => throw new ArgumentOutOfRangeException(…)` |
| `public string Name;` (pole) | property `{ get; init; }` |
| `new SystemClock()` uvnitř služby | interface v konstruktoru, implementace z DI |
| `static` stav ve službě | pole instance |
| `throw e;` | `throw;` |

## Kontrolní otázky

1. Co vypíše tenhle kód a proč? Co se změní, když `Point` napíšeš jako `struct`,
   a co když jako `record`?

   ```csharp
   var a = new Point { X = 1 };
   var b = a;
   b.X = 2;
   var set = new HashSet<Point> { new() { X = 1 }, new() { X = 1 } };
   Console.WriteLine($"{a.X} {a == new Point { X = 2 }} {set.Count}");
   class Point { public int X { get; set; } }
   ```
2. Kolega tvrdí, že `public string Name { get; set; }` v DTO díky zapnutým nullable
   reference types „nikdy nebude null". Ukaž dvě cesty, kudy tam null za běhu
   přijde, a co s tím uděláš na hranici HTTP a co ve veřejném API třídy.
3. Proč `stock["paper"]` hodí výjimku, když Go mapa vrátí nulu? Jak napíšeš čtení
   s defaultem a počítadlo slov, které ignoruje velikost písmen? A proč
   `switch` expression nad `abstract record` potřebuje větev `_`, i když máš větev
   pro každého potomka?
