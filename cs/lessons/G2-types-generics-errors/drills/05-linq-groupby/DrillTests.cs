using System.Collections;

public record Order(string Id, string Customer, string Status, decimal Total);

public class DrillTests
{
    private static readonly Order[] Orders =
    [
        new("o1", "bob", "paid", 100m),
        new("o2", "ann", "paid", 50m),
        new("o3", "ann", "open", 70m),
        new("o4", "cyril", "cancelled", 1000m),
        new("o5", "ann", "paid", 50m),
        new("o6", "dan", "paid", 30m),
        new("o7", "Zed", "paid", 30m),
    ];

    [Fact]
    public void RevenueByCustomer_SumsPaidOnly()
    {
        var revenue = Reports.RevenueByCustomer(Orders);
        Assert.Equal(4, revenue.Count);
        Assert.Equal(100m, revenue["ann"]);
        Assert.Equal(100m, revenue["bob"]);
        Assert.Equal(30m, revenue["dan"]);
        Assert.False(revenue.ContainsKey("cyril"), "cyril nemá nic zaplaceného");
        Assert.Empty(Reports.RevenueByCustomer([]));
    }

    [Fact]
    public void TopCustomers_SortsByRevenueThenName()
    {
        var top = Reports.TopCustomers(Orders, 10);
        // "Zed" < "dan" ordinálně (velké písmeno má menší kód); kulturní řazení by dalo dan, Zed
        Assert.Equal([("ann", 100m), ("bob", 100m), ("Zed", 30m), ("dan", 30m)], top);
    }

    [Fact]
    public void TopCustomers_TakesK()
    {
        Assert.Equal([("ann", 100m)], Reports.TopCustomers(Orders, 1));
        Assert.Empty(Reports.TopCustomers(Orders, 0));
    }

    [Fact]
    public void TopCustomers_NegativeK_Throws()
    {
        // Take(-1) by tiše vrátil prázdný výsledek
        Assert.Throws<ArgumentOutOfRangeException>(() => Reports.TopCustomers(Orders, -1));
    }

    [Fact]
    public void TopCustomers_EnumeratesInputOnce()
    {
        var once = new OnceEnumerable<Order>(Orders);
        Assert.Equal(2, Reports.TopCustomers(once, 2).Count);
    }

    [Fact]
    public void TopCustomers_ResultIsMaterialized()
    {
        var source = Orders.ToList();
        var top = Reports.TopCustomers(source, 10);
        source.Add(new Order("o8", "eve", "paid", 999m));
        // líný dotaz by teď „viděl" i eve
        Assert.Equal(4, top.Count);
    }

    [Fact]
    public void IdsByStatus_KeepsInputOrder()
    {
        var ids = Reports.IdsByStatus(Orders);
        Assert.Equal(["o1", "o2", "o5", "o6", "o7"], ids["paid"]);
        Assert.Equal(["o3"], ids["open"]);
        Assert.Equal(["o4"], ids["cancelled"]);
        Assert.Equal(3, ids.Count);
    }

    [Fact]
    public void FindById_FoundAndMissing()
    {
        Assert.Equal("o4", Reports.FindById(Orders, "o4")?.Id);
        Assert.Null(Reports.FindById(Orders, "nope"));
    }

    [Fact]
    public void FindById_Duplicate_Throws()
    {
        Order[] broken = [.. Orders, new("o4", "eve", "open", 1m)];
        Assert.Throws<InvalidOperationException>(() => Reports.FindById(broken, "o4"));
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
