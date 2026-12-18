using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

public sealed class DrillTests : IDisposable
{
    // SQLite in-memory žije, dokud je otevřené spojení: jedno na test → každý test má čistou DB.
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ShopDb> _options;

    public DrillTests()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<ShopDb>().UseSqlite(_connection).Options;
        using var db = NewDb();
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private ShopDb NewDb() => new(_options);

    private async Task SeedAsync(params (string Sku, string Name)[] products)
    {
        await using var db = NewDb();
        var repo = new ProductRepository(db);
        foreach (var (sku, name) in products)
            await repo.AddAsync(sku, name, 10m);
    }

    [Fact]
    public void Model_HasUniqueIndexOnSku()
    {
        using var db = NewDb();

        var index = Assert.Single(db.Model.FindEntityType(typeof(Product))!.GetIndexes());
        Assert.True(index.IsUnique, "index na Sku musí být unikátní");
        Assert.Equal("Sku", Assert.Single(index.Properties).Name);
    }

    [Fact]
    public async Task Add_AssignsIdAndPersists()
    {
        Product added;
        await using (var db = NewDb())
            added = await new ProductRepository(db).AddAsync("PEN-1", "Pen", 25m);

        Assert.True(added.Id > 0);
        await using var other = NewDb();   // jiný kontext → čte z DB, ne z change trackeru
        var loaded = await new ProductRepository(other).GetAsync(added.Id);
        Assert.NotNull(loaded);
        Assert.Equal(("PEN-1", "Pen", 25m), (loaded.Sku, loaded.Name, loaded.Price));
    }

    [Fact]
    public async Task Get_Unknown_IsNull()
    {
        await using var db = NewDb();

        Assert.Null(await new ProductRepository(db).GetAsync(999));
    }

    [Fact]
    public async Task Add_DuplicateSku_ThrowsDomainException()
    {
        await SeedAsync(("PEN-1", "Pen"));
        await using var db = NewDb();

        var ex = await Assert.ThrowsAsync<DuplicateSkuException>(() => new ProductRepository(db).AddAsync("PEN-1", "Other", 1m));

        Assert.Equal("sku PEN-1 already exists", ex.Message);
    }

    [Fact]
    public async Task Add_AfterDuplicate_RepositoryStillWorks()
    {
        await SeedAsync(("PEN-1", "Pen"));
        await using var db = NewDb();
        var repo = new ProductRepository(db);

        await Assert.ThrowsAsync<DuplicateSkuException>(() => repo.AddAsync("PEN-1", "Other", 1m));
        var next = await repo.AddAsync("INK-1", "Ink", 99m);   // DuplicateSkuException? Neúspěšná entita zůstala v trackeru.

        Assert.Equal("INK-1", next.Sku);
        Assert.Equal(2, (await repo.PageAsync(0, 10)).Total);
    }

    [Fact]
    public async Task Page_IsOrderedByNameThenId()
    {
        await SeedAsync(("S1", "Pen"), ("S2", "Ink"), ("S3", "Pen"), ("S4", "Box"), ("S5", "Ink"));
        await using var db = NewDb();

        var (items, total) = await new ProductRepository(db).PageAsync(0, 10);

        Assert.Equal(["S4", "S2", "S5", "S1", "S3"], items.Select(p => p.Sku));   // Box, Ink×2, Pen×2; shody podle Id
        Assert.Equal(5, total);
    }

    [Fact]
    public async Task Page_AppliesOffsetAndLimit_TotalCountsEverything()
    {
        await SeedAsync(("S1", "A"), ("S2", "B"), ("S3", "C"), ("S4", "D"), ("S5", "E"));
        await using var db = NewDb();
        var repo = new ProductRepository(db);

        var (middle, total) = await repo.PageAsync(2, 2);
        var (pastEnd, totalPastEnd) = await repo.PageAsync(10, 2);

        Assert.Equal(["S3", "S4"], middle.Select(p => p.Sku));
        Assert.Equal(5, total);                 // 2? To je délka stránky, ne počet všech.
        Assert.Empty(pastEnd);                  // za koncem prázdno, žádná chyba
        Assert.Equal(5, totalPastEnd);
    }

    [Fact]
    public async Task Page_DoesNotTrackEntities()
    {
        await SeedAsync(("S1", "A"), ("S2", "B"));
        await using var db = NewDb();

        await new ProductRepository(db).PageAsync(0, 10);

        Assert.Empty(db.ChangeTracker.Entries());   // chybí AsNoTracking()
    }
}
