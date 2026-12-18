# Drills — testy a datová vrstva do prstů

> Nejsou na pochopení, ale na **psaní**. Každý `Drill.cs` je prázdný (jen zadání
> v komentáři), píše se z prázdné stránky a vedle leží `DrillTests.cs`. Cíl: napsat
> `[Theory]`, fake hodiny, repozitář nad EF Core, service s doménovými výjimkami
> a testovatelnou appku **bez přemýšlení nad syntaxí**. V prvním a posledním drillu
> se role otočí: kód dostaneš a testy píšeš ty.

## Jak drilovat

1. Otevři `Drill.cs` — je prázdný. Napiš řešení **bez koukání** do LESSON.md.
2. `dotnet test lessons/G6-testing-data/drills/0N-…` — dokud v souboru nic není,
   hlásí kompilace `CS0246: The type or namespace name 'SessionStore' could not be found`
   (nebo `CS0103`). To je záměr.
3. Zelená → další drill.
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 5 minut, třetí kolo naslepo.

```bash
dotnet test lessons/G6-testing-data/drills/03-ef-repository    # jeden
bin/test lessons/G6-testing-data/drills                        # všechny
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | `theory` | `[Theory]` + `[InlineData]`, `TheoryData<T>` + `[MemberData(nameof(...))]`, `Assert.Throws<T>` | `[]struct{…}` + `t.Run(tc.name, …)` |
| 02 | `fake-clock` | `TimeProvider` v konstruktoru, `time.GetUtcNow()`, `FakeTimeProvider.Advance`, hrana `>=` | `clock func() time.Time` v structu |
| 03 | `ef-repository` | `DbContext` + `DbSet`, `HasIndex(...).IsUnique()`, `catch (DbUpdateException)`, `OrderBy/ThenBy/Skip/Take`, `CountAsync`, `AsNoTracking` | repo nad `*sql.DB`, `LIMIT/OFFSET` + `COUNT(*)`, `pq` unique violation |
| 04 | `service-errors` | interface jako port, primary constructor, `?? throw`, `ct` do každého volání | `NewService(repo Repo)`, sentinel chyby + `errors.Is`, `ctx` všude |
| 05 | `api-test-override` | `App.Build(configure)`, `AddSingleton<I, Impl>()`, `configure` až po registracích, `TypedResults.Created` | handler struct s polem typu interface, test mu dá fake |
| 06 | `write-the-tests` | `Assert.Equal` na každé pravidlo, okraje, `Assert.Throws` na chybovou větev | table-driven test; kontrola, že test umí spadnout |

Drill 01 kontroluje tvoje tabulky reflexí (počet řádků, hranice, správné výjimky) a tvoje
testy pak běží jako každé jiné. Drill 06 nemá „správný výstup", ale porotu: pustí tvoje
kontroly na dvě správné implementace (musí projít) a na deset rozbitých (každou musíš
chytit). U každé přeživší ti řekne, které pravidlo jsi nepokryl.

## 6 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```csharp
// 1) tabulka testů — konstanty do atributu, objekty přes MemberData
[Theory]
[InlineData("42", 42)]
[InlineData(" 7 ", 7)]
public void Parse_Valid(string raw, int expected) => Assert.Equal(expected, AgeParser.Parse(raw));

public static TheoryData<string> Bad => new() { "abc", "", "4.5" };

[Theory, MemberData(nameof(Bad))]
public void Parse_Bad_Throws(string raw) => Assert.Throws<FormatException>(() => AgeParser.Parse(raw));

// 2) čas jako závislost — v testu new FakeTimeProvider(start) a .Advance(TimeSpan)
public sealed class SessionStore(TimeProvider time)
{
    public bool IsExpired(DateTimeOffset expiresAt) => time.GetUtcNow() >= expiresAt;
}

// 3) DbContext + repozitář — DB hlídá unikátnost, čtení bez trackingu, stabilní pořadí
public class ShopDb(DbContextOptions<ShopDb> options) : DbContext(options)
{
    public DbSet<Product> Products => Set<Product>();
    protected override void OnModelCreating(ModelBuilder model) =>
        model.Entity<Product>().HasIndex(p => p.Sku).IsUnique();
}

var total = await db.Products.CountAsync(ct);
var items = await db.Products.AsNoTracking()
    .OrderBy(p => p.Name).ThenBy(p => p.Id)
    .Skip(offset).Take(limit)
    .ToListAsync(ct);

// 4) service — null z repozitáře → doménová výjimka, ct předávám dál
public async Task<User> GetAsync(int id, CancellationToken ct = default) =>
    await repo.GetAsync(id, ct) ?? throw new UserNotFoundException(id);

// 5) továrna appky — configure AŽ po výchozích registracích, test vymění službu
var builder = WebApplication.CreateBuilder();
builder.Services.AddSingleton<INotesRepository, InMemoryNotesRepository>();
configure?.Invoke(builder);                                   // test: AddSingleton<INotesRepository>(fake)
var app = builder.Build();

// 6) test — hodnota, okraj, chybová větev
Assert.Equal("hello-world", slugify("Hello, World!"));
Assert.Equal("padded", slugify("  padded"));
Assert.Throws<ArgumentException>(() => slugify("!!!"));
```
