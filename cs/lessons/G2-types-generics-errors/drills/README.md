# Drills G2 — typy, generika, chyby a LINQ do prstů

> Stejná metodika jako G1: prázdný `Drill.cs`, zadání v komentáři, testy vedle.
> Piš **bez koukání**, pak smaž a znovu. Tyhle tvary napíšeš na každém live codingu:
> `where T : …`, interface s default metodou, `class XException : AppException`
> s `InnerException`, `using var`, `GroupBy` → `ToDictionary` a ruční `Equals` + `GetHashCode`.

## Jak drilovat

1. Otevři `Drill.cs` (jen komentář) a napiš řešení z hlavy pod něj.
2. Spusť test. Dokud v souboru nic není, build hlásí
   `CS0103: The name 'Generic' does not exist in the current context`. To je záměr,
   stejně jako hláška kompilátoru v Go.
3. Zelená → zkontroluj, že build nemá **žádné warningy** (nullable!). Warning
   `CS8603: Possible null reference return` na pohovoru znamená „neřešil null".
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 3–5 minut, třetí kolo naslepo.

```bash
dotnet test lessons/G2-types-generics-errors/drills/01-generic-constraint   # jeden drill
bin/test lessons/G2-types-generics-errors/drills                            # všechny
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | generic-constraint | `where T : IComparable<T>`, `where TKey : notnull`, `where T : class, new()`, ruční enumerátor | `func Max[T cmp.Ordered]`, `[K comparable]` |
| 02 | interface | default interface method, explicitní implementace `string IShape.Describe()`, `IEnumerable<IShape>` jako parametr (kovariance), `MaxBy` | interface + embedding, `var _ Shape = Square{}` |
| 03 | custom-exception | `class X(...) : AppException(msg, inner)`, `catch … when (e is A or B)`, InnerException, filtr místo `throw ex;` | `fmt.Errorf("…: %w", err)`, `errors.As` |
| 04 | using-disposable | `IDisposable` s flagem `_committed`, `using var`, `IAsyncDisposable` + `await using`, pořadí úklidu | `defer tx.Rollback()` + `tx.Commit()` |
| 05 | linq-groupby | `Where → GroupBy → ToDictionary`, `OrderByDescending → ThenBy(…, StringComparer.Ordinal) → Take → ToList`, `SingleOrDefault` | `map[string][]T` + `sort.Slice` |
| 06 | equality | `IEquatable<T>`, `Equals(object?)`, `GetHashCode` přes `HashCode.Combine`, `==` / `!=` s null | `==` na structu, klíč mapy |

## 6 tvarů, které chceš mít v prstech

Přečti jednou, pak zavři a piš.

```csharp
// 1) Generická metoda s constraints
public static Dictionary<TKey, List<T>> GroupInto<T, TKey>(IEnumerable<T> items, Func<T, TKey> key)
    where TKey : notnull
{
    var groups = new Dictionary<TKey, List<T>>();
    foreach (var item in items)
    {
        var k = key(item);
        if (!groups.TryGetValue(k, out var bucket)) groups[k] = bucket = [];
        bucket.Add(item);
    }
    return groups;
}

// 2) Interface s default metodou + explicitní implementace
public interface IShape
{
    string Name { get; }
    double Area();
    string Describe() => $"{Name}: {Area()}";
}

public sealed record Square(int Side) : IShape
{
    public string Name => "square";
    public double Area() => Side * Side;
    string IShape.Describe() => $"square {Side}x{Side}";
}

// 3) Vlastní výjimka + zabalení příčiny + filtr
public class AppException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class ConfigException(string key, string reason, Exception? inner = null)
    : AppException($"config {key}: {reason}", inner)
{
    public string Key { get; } = key;
    public string Reason { get; } = reason;
}

try { port = int.Parse(raw); }
catch (Exception e) when (e is FormatException or OverflowException)
{
    throw new ConfigException(key, "not an integer", e);
}

// 4) Dispose: rollback, pokud nebyl commit
public void Dispose()
{
    if (_disposed) return;
    _disposed = true;
    if (!_committed) _log.Add("rollback");
    _log.Add("close");
}

using var tx = new Transaction(log);          // Dispose na konci metody, i po výjimce
await using var lease = new Lease(log, "a");  // DisposeAsync

// 5) LINQ: seskup, sečti, seřaď, vezmi
var top = orders
    .Where(o => o.Status == "paid")
    .GroupBy(o => o.Customer)
    .Select(g => (Customer: g.Key, Revenue: g.Sum(o => o.Total)))
    .OrderByDescending(x => x.Revenue)
    .ThenBy(x => x.Customer, StringComparer.Ordinal)
    .Take(k)
    .ToList();                                // materializuj: výsledek se už nepočítá znovu

// 6) Ruční rovnost
public bool Equals(Money? other) =>
    other is not null && Amount == other.Amount
    && string.Equals(Currency, other.Currency, StringComparison.OrdinalIgnoreCase);
public override bool Equals(object? obj) => Equals(obj as Money);
public override int GetHashCode() =>
    HashCode.Combine(Amount, StringComparer.OrdinalIgnoreCase.GetHashCode(Currency));
public static bool operator ==(Money? l, Money? r) => l is null ? r is null : l.Equals(r);
public static bool operator !=(Money? l, Money? r) => !(l == r);
```
