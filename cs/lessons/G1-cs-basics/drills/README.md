# Drills G1 — C# syntaxe do prstů

> Nejsou na pochopení, ale na **psaní**. Každý `Drill.cs` je prázdný (jen zadání
> v komentáři), píše se z prázdné stránky a má test. Cíl: napsat record, třídu
> s properties, `switch` s patterny a službu s injektovaným interface **bez
> přemýšlení nad syntaxí**, aby ti na live codingu zbyla hlava na problém, ne na
> to, kam patří `init` a jestli se píše `Count` nebo `Length`.

## Jak drilovat

1. Otevři `Drill.cs` — je **prázdný**. Napiš řešení **bez koukání** do LESSON.md
   a bez kopírování z předchozího drillu.
2. Spusť test. Dokud v souboru nic není, build hlásí
   `CS0103: The name '…' does not exist` (nebo `CS0246` u typu) — to je záměr,
   stejné jako hláška kompilátoru v Go.
3. Zelená → další drill. Varování kompilátoru (hlavně `CS86xx` k null) ber jako
   chybu: oprav typ, neumlčuj ho `!`.
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 3–5 minut, třetí kolo naslepo.

```bash
cd cs
dotnet test lessons/G1-cs-basics/drills/01-record-vs-class   # jeden drill
bin/test lessons/G1-cs-basics/drills                         # všechny
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | record-vs-class | positional `record`, `with`, `{ get; private set; }`, primary constructor | `T` s `==` vs `*T` |
| 02 | switch-patterns | `x switch { Circle c => …, Rect { … } when … => …, >= 400 and < 500 => …, _ => throw … }` | type switch + `default` |
| 03 | nullable | `?.`, `??`, `TryGetValue`, `ArgumentException.ThrowIfNullOrWhiteSpace` | `if p == nil { … }` (Track D: `??` vs `\|\|`) |
| 04 | properties-init | `required … { get; init; }`, `private set`, `=> výraz`, setter s `field` | neexportované pole + `NewOrder` + metody |
| 05 | collections | `GetValueOrDefault`, `StringComparer.OrdinalIgnoreCase`, `HashSet.Add`, `[.. a, .. b]` | `v, ok := m[k]`, `map[T]struct{}`, `append` |
| 06 | class-di | `interface IClock`, `class X : IClock`, `SessionService(IClock clock, …)`, fake v testu | interface + `NewService(clock)` |

## 6 tvarů, které chceš mít v prstech

Přečti jednou, pak zavři a piš.

```csharp
// 1) Record = hodnota s rovností, změna = nová instance
public record Money(long Amount, string Currency)
{
    public Money Add(Money other) => other.Currency == Currency
        ? this with { Amount = Amount + other.Amount }
        : throw new InvalidOperationException("currency mismatch");
}

// 2) switch expression = type switch
public static double Area(Shape shape) => shape switch
{
    Circle c => Math.PI * c.Radius * c.Radius,
    Rect(var w, var h) => w * h,
    _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null),
};

// 3) Null: řetěz ?., default ??, guard
int? length = user?.Email?.Length;
var age = user.Age ?? fallback;                       // 0 zůstane 0
ArgumentException.ThrowIfNullOrWhiteSpace(name);

// 4) Properties
public class Order
{
    public required string Id { get; init; }
    public OrderStatus Status { get; private set; } = OrderStatus.New;
    public long Total => Lines.Sum(l => l.Quantity * l.UnitPrice);
}

// 5) Dictionary bez výjimky
counts[word] = counts.GetValueOrDefault(word) + 1;
if (!groups.TryGetValue(key, out var list)) { list = []; groups[key] = list; }

// 6) Služba s injektovanou závislostí
public interface IClock { DateTimeOffset UtcNow { get; } }

public sealed class SessionService(IClock clock, TimeSpan ttl)
{
    private readonly Dictionary<string, DateTimeOffset> _expiresAt = [];
    public DateTimeOffset Start(string userId) => _expiresAt[userId] = clock.UtcNow + ttl;
}
```
