#:package Microsoft.EntityFrameworkCore.Sqlite
// EXAMPLE 04 — EF Core nad SQLite in-memory: change tracking, SaveChanges jako unit of work,
//              N+1 vs Include (s počtem SQL dotazů), stránkování a DbContext mezi vlákny
//
//   dotnet run lessons/G6-testing-data/examples/04-ef-core-sqlite.cs
//
// Skript, ne test. SQLite ":memory:" žije, dokud je otevřené SPOJENÍ, proto ho otevřeme sami
// a předáme všem kontextům. Stejný setup slouží jako rychlá integrační DB v testech (exercise).
// Krok 6 je závod vláken: výstup dole je jeden reprezentativní běh.

using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using var connection = new SqliteConnection("DataSource=:memory:");
connection.Open();

var queries = new QueryCounter();
var warnings = new List<string>();
var options = new DbContextOptionsBuilder<ShopDb>()
    .UseSqlite(connection)
    .AddInterceptors(queries)                                       // počítá SELECTy, ať je N+1 vidět
    .LogTo(warnings.Add, [CoreEventId.RowLimitingOperationWithoutOrderByWarning])
    .Options;

// DbContext je krátkožijící unit of work: v ASP.NET Core jeden na request (scoped), tady jeden na blok.
using (var db = new ShopDb(options))
{
    db.Database.EnsureCreated();   // ⚠️ ne migrace: vytvoří schéma jen do prázdné DB (testy, ukázky)
    foreach (var (name, orders) in new[] { ("Eva", 2), ("Adam", 1), ("Olga", 3), ("Bob", 0), ("Cyril", 2) })
    {
        var customer = new Customer { Name = name, Email = $"{name.ToLowerInvariant()}@x.cz" };
        for (var i = 1; i <= orders; i++) customer.Orders.Add(new Order { Total = 100m * i });
        db.Customers.Add(customer);
    }
    Console.WriteLine($"1) seed: SaveChanges zapsal {db.SaveChanges()} řádků jedním voláním");
}

Console.WriteLine("\n2) change tracking");
using (var db = new ShopDb(options))
{
    var eva = db.Customers.Single(c => c.Email == "eva@x.cz");      // sledovaná entita
    eva.Name = "Eva K.";                                             // žádné UPDATE zatím neběží
    Console.WriteLine($"   stav po změně: {db.Entry(eva).State}");
    Console.WriteLine($"   SaveChanges: {db.SaveChanges()} řádek, stav teď: {db.Entry(eva).State}");
    Console.WriteLine($"   Find(1) vrátí tutéž instanci (identity map): {ReferenceEquals(eva, db.Customers.Find(eva.Id))}");

    var adam = db.Customers.AsNoTracking().Single(c => c.Email == "adam@x.cz");
    adam.Name = "nikdo to neuloží";
    Console.WriteLine($"   AsNoTracking: SaveChanges zapsal {db.SaveChanges()} řádků");
}

Console.WriteLine("\n3) SaveChanges = jedna transakce");
using (var db = new ShopDb(options))
{
    db.Customers.Add(new Customer { Name = "Frank", Email = "frank@x.cz" });
    db.Customers.Add(new Customer { Name = "Eva podruhé", Email = "eva@x.cz" });   // UNIQUE index
    try
    {
        db.SaveChanges();
    }
    catch (DbUpdateException e) when (e.InnerException is SqliteException { SqliteErrorCode: 19 })   // 19 = SQLITE_CONSTRAINT
    {
        Console.WriteLine($"   {e.GetType().Name} → {e.InnerException.Message}");
    }
}
using (var db = new ShopDb(options))
{
    Console.WriteLine($"   Frank v DB: {db.Customers.Any(c => c.Email == "frank@x.cz")} (rollback vzal i jeho)");
}

Console.WriteLine("\n4) N+1");
using (var db = new ShopDb(options))
{
    queries.Count = 0;
    var customers = db.Customers.OrderBy(c => c.Id).ToList();
    Console.WriteLine($"   bez Include: objednávek {customers.Sum(c => c.Orders.Count)}, dotazů {queries.Count}   🧨 prázdné kolekce, žádná chyba");

    queries.Count = 0;
    foreach (var c in customers)
        db.Entry(c).Collection(x => x.Orders).Load();                // „dotáhnu si to ve smyčce"
    Console.WriteLine($"   smyčka s Load: objednávek {customers.Sum(c => c.Orders.Count)}, dotazů navíc {queries.Count} (jeden na zákazníka)   🐢 1 + N");
}
using (var db = new ShopDb(options))
{
    queries.Count = 0;
    var customers = db.Customers.Include(c => c.Orders).OrderBy(c => c.Id).ToList();
    Console.WriteLine($"   Include: objednávek {customers.Sum(c => c.Orders.Count)}, dotazů {queries.Count}   🚀 JOIN");

    queries.Count = 0;
    var summary = db.Customers
        .OrderBy(c => c.Id)
        .Select(c => new { c.Name, Orders = c.Orders.Count, Spent = c.Orders.Sum(o => o.Total) })
        .ToList();                                                     // projekce: jen potřebné sloupce, bez trackingu
    Console.WriteLine($"   Select projekce: {string.Join(", ", summary.Select(s => $"{s.Name}={s.Orders}"))}, dotazů {queries.Count}");
}

Console.WriteLine("\n5) stránkování");
using (var db = new ShopDb(options))
{
    var unordered = db.Customers.Skip(2).Take(2).ToList();
    Console.WriteLine($"   Skip/Take bez OrderBy → varování EF: {warnings.Count > 0}");
    Console.WriteLine($"   {warnings.First().Split('\n')[1].Trim()}");

    var page = Page(db, sort: "-name", page: 2, size: 2);
    Console.WriteLine($"   sort=-name, page=2, size=2 → [{string.Join(", ", page.Items)}], total={page.Total}");
    Console.WriteLine("   SQL:\n" + string.Join('\n', Sorted(db.Customers, "-name").Skip(2).Take(2).ToQueryString().Split('\n').Select(l => "     " + l)));
    try
    {
        Page(db, sort: "password_hash", page: 1, size: 2);
    }
    catch (ArgumentException e)
    {
        Console.WriteLine($"   sort=password_hash → {e.Message}");
    }
}

Console.WriteLine("\n6) jeden DbContext z více vláken naráz");
using (var db = new ShopDb(options))
{
    db.Customers.Count();   // zahřátí, ať se kontext dokonfiguruje
    try
    {
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() =>
        {
            for (var i = 0; i < 200; i++) db.Customers.Where(c => c.Name.StartsWith("E")).ToList();
        })));
        Console.WriteLine("   tentokrát bez kolize (závod; zkus znovu)");
    }
    catch (InvalidOperationException e)
    {
        Console.WriteLine($"   {e.GetType().Name}: {e.Message[..e.Message.IndexOf(" This is", StringComparison.Ordinal)]}");
    }
}

// --- stránkování: whitelist řazení, tie-breaker, strop velikosti, total se stejným filtrem ---------

static PageResult Page(ShopDb db, string sort, int page, int size)
{
    size = Math.Clamp(size, 1, 100);                                   // strop: ?size=1000000 je DoS na vlastní DB
    var query = db.Customers.AsNoTracking();                           // čtení → bez trackingu
    var total = query.Count();                                         // COUNT se STEJNÝM filtrem jako stránka
    var items = Sorted(query, sort)
        .Skip((page - 1) * size)
        .Take(size)
        .Select(c => c.Name)
        .ToList();
    return new PageResult(items, total);
}

static IQueryable<Customer> Sorted(IQueryable<Customer> query, string sort) => sort switch
{
    // whitelist: klient posílá jméno klíče, ne jméno sloupce; Id na konci = stabilní pořadí shod
    "name" => query.OrderBy(c => c.Name).ThenBy(c => c.Id),
    "-name" => query.OrderByDescending(c => c.Name).ThenBy(c => c.Id),
    "id" => query.OrderBy(c => c.Id),
    _ => throw new ArgumentException($"unknown sort '{sort}'", nameof(sort)),
};

record PageResult(List<string> Items, int Total);

class ShopDb(DbContextOptions<ShopDb> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Customer>().HasIndex(c => c.Email).IsUnique();   // unikátnost hlídá DB, ne kód
    }
}

class Customer
{
    public int Id { get; set; }                                        // konvence: Id = primární klíč, autoincrement
    public required string Name { get; set; }
    public required string Email { get; set; }
    public List<Order> Orders { get; } = [];                           // navigace 1:N, FK Order.CustomerId
}

class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public decimal Total { get; set; }
}

class QueryCounter : DbCommandInterceptor
{
    public int Count;

    public override InterceptionResult<DbDataReader> ReaderExecuting(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        Count++;
        return result;
    }
}

// Výstup:
// 1) seed: SaveChanges zapsal 13 řádků jedním voláním
//
// 2) change tracking
//    stav po změně: Modified
//    SaveChanges: 1 řádek, stav teď: Unchanged
//    Find(1) vrátí tutéž instanci (identity map): True
//    AsNoTracking: SaveChanges zapsal 0 řádků
//
// 3) SaveChanges = jedna transakce
//    DbUpdateException → SQLite Error 19: 'UNIQUE constraint failed: Customers.Email'.
//    Frank v DB: False (rollback vzal i jeho)
//
// 4) N+1
//    bez Include: objednávek 0, dotazů 1   🧨 prázdné kolekce, žádná chyba
//    smyčka s Load: objednávek 8, dotazů navíc 5 (jeden na zákazníka)   🐢 1 + N
//    Include: objednávek 8, dotazů 1   🚀 JOIN
//    Select projekce: Eva K.=2, Adam=1, Olga=3, Bob=0, Cyril=2, dotazů 1
//
// 5) stránkování
//    Skip/Take bez OrderBy → varování EF: True
//    The query uses a row limiting operator ('Skip'/'Take') without an 'OrderBy' operator. This may lead to unpredictable results. If the 'Distinct' operator is used after 'OrderBy', then make sure to use the 'OrderBy' operator after 'Distinct' as the ordering would otherwise get erased.
//    sort=-name, page=2, size=2 → [Cyril, Bob], total=5
//    SQL:
//      .param set @p 2
//
//      SELECT "c"."Id", "c"."Email", "c"."Name"
//      FROM "Customers" AS "c"
//      ORDER BY "c"."Name" DESC, "c"."Id"
//      LIMIT @p OFFSET @p
//    sort=password_hash → unknown sort 'password_hash' (Parameter 'sort')
//
// 6) jeden DbContext z více vláken naráz
//    InvalidOperationException: A second operation was started on this context instance before a previous operation completed.
