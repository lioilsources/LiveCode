using System.Collections;

public sealed record Product(string Id, string Name, int Price, string Category = "hw") : IHasId;

public class RepositoryTests
{
    private static readonly Product Mouse = new("p1", "Mouse", 490);
    private static readonly Product Book = new("p2", "Book", 490, "books");
    private static readonly Product Cable = new("p3", "Cable", 99);

    private static InMemoryRepository<Product> Repo()
    {
        var r = new InMemoryRepository<Product>();
        foreach (var p in new[] { Mouse, Book, Cable }) r.Add(p);
        return r;
    }

    private static InMemoryRepository<Product> Catalog()
    {
        var r = new InMemoryRepository<Product>();
        (string Name, int Price)[] rows = [("C", 30), ("A", 10), ("E", 100), ("B", 9), ("D", 40)];
        foreach (var (row, i) in rows.Select((row, i) => (row, i)))
            r.Add(new Product($"p{i + 1}", row.Name, row.Price));
        return r;
    }

    private static string[] Names(Page<Product> page) => page.Items.Select(p => p.Name).ToArray();

    private static string[] Ids(Page<Product> page) => page.Items.Select(p => p.Id).ToArray();

    // --- Add / Find / Get ------------------------------------------------------------

    [Fact]
    public void Add_ReturnsTheEntityAndStoresIt()
    {
        var r = new InMemoryRepository<Product>();
        Assert.Same(Mouse, r.Add(Mouse));
        Assert.Same(Mouse, r.Find("p1"));
        Assert.Same(Mouse, r.Get("p1"));
    }

    [Fact]
    public void Add_DuplicateId_ThrowsAndKeepsTheOriginal()
    {
        var repo = Repo();
        var e = Assert.Throws<DuplicateIdException>(() => repo.Add(new Product("p1", "Imposter", 1)));
        Assert.Equal("p1", e.Id);
        Assert.Equal("entity p1 already exists", e.Message);
        // `_items[id] = entity` by originál tiše přepsal
        Assert.Same(Mouse, repo.Get("p1"));
    }

    [Fact]
    public void Find_ReturnsNull_Get_Throws()
    {
        var repo = Repo();
        Assert.Null(repo.Find("nope"));
        var e = Assert.Throws<NotFoundException>(() => repo.Get("nope"));
        Assert.Equal("nope", e.Id);
        Assert.Equal("entity nope not found", e.Message);
    }

    [Fact]
    public void Errors_ShareARoot()
    {
        var repo = Repo();
        Assert.True(typeof(RepositoryException).IsAssignableFrom(typeof(NotFoundException)));
        Assert.True(typeof(RepositoryException).IsAssignableFrom(typeof(DuplicateIdException)));
        // volající chytá RepositoryException, ne KeyNotFoundException z tvého slovníku
        Assert.ThrowsAny<RepositoryException>(() => repo.Get("nope"));
        Assert.ThrowsAny<RepositoryException>(() => repo.Add(Mouse));
        Assert.False(typeof(KeyNotFoundException).IsAssignableFrom(typeof(NotFoundException)));
    }

    // --- Update / Delete ---------------------------------------------------------------

    [Fact]
    public void Update_ReplacesAndKeepsPosition()
    {
        var repo = Repo();
        var cheaper = Mouse with { Price = 390 };
        Assert.Same(cheaper, repo.Update(cheaper));
        Assert.Equal(390, repo.Get("p1").Price);
        Assert.Equal(["p1", "p2", "p3"], Ids(repo.GetPage()));
    }

    [Fact]
    public void Update_Missing_ThrowsAndDoesNotInsert()
    {
        var repo = Repo();
        var e = Assert.Throws<NotFoundException>(() => repo.Update(new Product("p9", "Ghost", 1)));
        Assert.Equal("p9", e.Id);
        Assert.Null(repo.Find("p9"));   // Update není upsert
        Assert.Equal(3, repo.GetPage().Total);
    }

    [Fact]
    public void Delete_ReturnsWhetherSomethingWasRemoved()
    {
        var repo = Repo();
        Assert.True(repo.Delete("p1"));
        Assert.False(repo.Delete("p1"));
        Assert.Null(repo.Find("p1"));
        Assert.Equal(2, repo.GetPage().Total);
    }

    [Fact]
    public void InsertionOrder_SurvivesDeleteAndAdd()
    {
        var repo = Repo();
        repo.Delete("p1");
        repo.Add(new Product("p4", "Pen", 10));
        // Dictionary<,> by p4 uložil do uvolněného slotu po p1 → p4, p2, p3
        Assert.Equal(["p2", "p3", "p4"], Ids(repo.GetPage()));
        Assert.Equal(["p2", "p3", "p4"], repo.FindBy(_ => true).Select(p => p.Id));
    }

    // --- FindBy ----------------------------------------------------------------------

    [Fact]
    public void FindBy_PredicateInInsertionOrder()
    {
        var repo = Repo();
        Assert.Equal([Mouse, Cable], repo.FindBy(p => p.Category == "hw"));
        Assert.Equal([Mouse], repo.FindBy(p => p.Category == "hw" && p.Price == 490));
        Assert.Empty(repo.FindBy(p => p.Price > 10_000));
        Assert.Equal(3, repo.FindBy(_ => true).Count);
    }

    [Fact]
    public void ReturnedCollections_AreSnapshots()
    {
        var repo = Repo();
        repo.FindBy(_ => true).Clear();
        var page = repo.GetPage();
        repo.Add(new Product("p4", "Pen", 10));
        repo.Delete("p1");
        // stránka je hotový seznam, ne líný dotaz nad vnitřním stavem
        Assert.Equal(["p1", "p2", "p3"], Ids(page));
        Assert.Equal(3, repo.FindBy(_ => true).Count);
    }

    // --- GetPage -----------------------------------------------------------------------

    [Fact]
    public void GetPage_DefaultIsInsertionOrder()
    {
        var catalog = Catalog();
        var page = catalog.GetPage();
        Assert.Equal(5, page.Total);
        Assert.Equal(["C", "A", "E", "B", "D"], Names(page));
        Assert.Equal(["D", "B", "E", "A", "C"], Names(catalog.GetPage(descending: true)));
    }

    [Fact]
    public void GetPage_SortKey()
    {
        var catalog = Catalog();
        Assert.Equal([9, 10, 30, 40, 100], catalog.GetPage(p => p.Price).Items.Select(p => p.Price));
        Assert.Equal(["E", "D", "C", "B", "A"], Names(catalog.GetPage(p => p.Name, descending: true)));
    }

    [Fact]
    public void GetPage_DoesNotReorderTheRepository()
    {
        var catalog = Catalog();
        catalog.GetPage(p => p.Price);
        catalog.GetPage(descending: true);
        Assert.Equal(["C", "A", "E", "B", "D"], Names(catalog.GetPage()));
    }

    [Fact]
    public void GetPage_OffsetAndLimitApplyAfterSorting()
    {
        var catalog = Catalog();
        var page = catalog.GetPage(p => p.Name, descending: true, offset: 1, limit: 2);
        Assert.Equal(["D", "C"], Names(page));
        Assert.Equal(5, page.Total);   // Total = počet před stránkováním
        Assert.Equal(["B", "D"], Names(catalog.GetPage(offset: 3)));
        Assert.Empty(catalog.GetPage(offset: 10).Items);
        Assert.Equal(5, catalog.GetPage(offset: 10).Total);
        Assert.Empty(catalog.GetPage(limit: 0).Items);
    }

    [Fact]
    public void GetPage_DefaultLimitIs20()
    {
        var r = new InMemoryRepository<Product>();
        for (var i = 0; i < 25; i++) r.Add(new Product($"p{i:00}", $"N{i}", i));
        var page = r.GetPage();
        Assert.Equal((20, 25), (page.Items.Count, page.Total));
        Assert.Equal("p19", page.Items[^1].Id);
    }

    [Fact]
    public void GetPage_TupleKeyAndStability()
    {
        var r = new InMemoryRepository<Product>();
        (string Name, int Price)[] rows = [("B", 20), ("D", 10), ("A", 20), ("C", 10)];
        for (var i = 0; i < rows.Length; i++) r.Add(new Product($"p{i + 1}", rows[i].Name, rows[i].Price));

        // tuple jako klíč: cena sestupně, jméno vzestupně
        Assert.Equal(["A", "B", "C", "D"], Names(r.GetPage(p => (-p.Price, p.Name))));
        // OrderByDescending je stabilní: shody zůstanou v pořadí vložení
        // (OrderBy(...).Reverse() by je otočilo na A, B, C, D)
        Assert.Equal(["B", "A", "D", "C"], Names(r.GetPage(p => p.Price, descending: true)));
        Assert.Equal(["D", "C", "B", "A"], Names(r.GetPage(p => p.Price)));
    }

    [Theory]
    [InlineData(-1, 20)]
    [InlineData(0, -1)]
    public void GetPage_RejectsNegativeOffsetAndLimit(int offset, int limit)
    {
        var catalog = Catalog();
        // past: Skip(-1) vrátí všechno a Take(-1) nic, obojí bez chyby
        Assert.Throws<ArgumentOutOfRangeException>(() => catalog.GetPage(offset: offset, limit: limit));
        Assert.Throws<ArgumentOutOfRangeException>(() => catalog.GetPage(p => p.Price, offset: offset, limit: limit));
    }

    // --- Stats -------------------------------------------------------------------------

    private static readonly Order[] Orders =
    [
        new("1", "bob", 100, Status.Paid),
        new("2", "ann", 50, Status.Paid),
        new("3", "ann", 50, Status.Paid),
        new("4", "cyril", 1000, Status.Cancelled),
        new("5", "dan", 30, Status.Paid),
        new("6", "dan", 999),   // Status = Open
    ];

    [Fact]
    public void TopCustomers_SumsPaidOnlyAndBreaksTiesById()
    {
        Assert.Equal([new("ann", 100), new CustomerRevenue("bob", 100)], Stats.TopCustomers(Orders, 2));
        // cyril nemá nic zaplaceného: ve výsledku není vůbec (ani s nulou)
        Assert.Equal(
            [new("ann", 100), new("bob", 100), new CustomerRevenue("dan", 30)],
            Stats.TopCustomers(Orders, 10));
    }

    [Fact]
    public void TopCustomers_Edges()
    {
        Assert.Empty(Stats.TopCustomers([], 3));
        Assert.Empty(Stats.TopCustomers(Orders, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => Stats.TopCustomers(Orders, -1));
    }

    [Fact]
    public void TopCustomers_ReadsTheInputOnce()
    {
        var once = new OnceEnumerable<Order>(Orders);
        Assert.Equal(3, Stats.TopCustomers(once, 3).Count);
    }

    [Fact]
    public void StatusCounts_ListsEveryStatusInEnumOrder()
    {
        var counts = Stats.StatusCounts(Orders);
        Assert.Equal([Status.Open, Status.Paid, Status.Cancelled], counts.Keys);
        Assert.Equal([1, 4, 1], counts.Values);

        // stav bez objednávky má být ve výsledku s nulou
        var one = Stats.StatusCounts([Orders[0]]);
        Assert.Equal([0, 1, 0], one.Values);
        Assert.Equal([Status.Open, Status.Paid, Status.Cancelled], Stats.StatusCounts([]).Keys);
    }

    [Fact]
    public void StatusCounts_ReadsTheInputOnce()
    {
        var once = new OnceEnumerable<Order>(Orders);
        Assert.Equal(4, Stats.StatusCounts(once)[Status.Paid]);
    }

    [Fact]
    public void StatusCounts_UnknownStatus_Throws()
    {
        // (Status)42 je platná hodnota enumu; z DB nebo JSONu takhle klidně přijde
        Order[] broken = [.. Orders, new("7", "eve", 5, (Status)42)];
        Assert.Throws<ArgumentOutOfRangeException>(() => Stats.StatusCounts(broken));
    }

    [Fact]
    public void Stats_OverARepositoryOfOrders()
    {
        var orders = new InMemoryRepository<Order>();   // stejný repozitář, jiná entita
        foreach (var o in Orders) orders.Add(o);

        var paid = orders.FindBy(o => o.Status == Status.Paid);
        Assert.Equal([new CustomerRevenue("ann", 100)], Stats.TopCustomers(paid, 1));

        orders.Update(Orders[5] with { Status = Status.Paid });   // dan: 30 + 999
        Assert.Equal([new CustomerRevenue("dan", 1029)], Stats.TopCustomers(orders.GetPage(limit: 100).Items, 1));
        Assert.Equal(0, Stats.StatusCounts(orders.GetPage(limit: 100).Items)[Status.Open]);
    }
}

/// <summary>Sekvence, která jde projít jen jednou (jako síťový stream nebo DB reader).</summary>
public sealed class OnceEnumerable<T>(IEnumerable<T> items) : IEnumerable<T>
{
    private bool _used;

    public IEnumerator<T> GetEnumerator()
    {
        if (_used) throw new InvalidOperationException("sequence enumerated twice");
        _used = true;
        return items.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
