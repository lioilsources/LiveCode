public class DrillTests
{
    [Fact]
    public void StockOf_KnownAndUnknownSku()
    {
        var stock = new Dictionary<string, int> { ["pen"] = 3, ["ink"] = 0 };

        Assert.Equal(3, Inventory.StockOf(stock, "pen"));
        Assert.Equal(0, Inventory.StockOf(stock, "ink"));
        Assert.Equal(0, Inventory.StockOf(stock, "paper"));   // stock["paper"] by hodil KeyNotFoundException
        Assert.Equal(2, stock.Count);                          // čtení nic nepřidá
    }

    [Fact]
    public void CountWords_IgnoresCase_AndKeepsFirstSpelling()
    {
        var counts = Inventory.CountWords(["Go", "csharp", "go", "GO", "CSharp", "rust"]);

        Assert.Equal(3, counts.Count);
        Assert.Equal(3, counts["Go"]);
        Assert.Equal(2, counts["csharp"]);
        Assert.Equal(1, counts["rust"]);
        Assert.Contains("Go", counts.Keys);
        Assert.DoesNotContain("go", counts.Keys);   // Keys porovnává přesně; klíč zůstal "Go"
    }

    [Fact]
    public void CountWords_ResultLooksUpIgnoringCase()
    {
        var counts = Inventory.CountWords(["Go"]);
        Assert.Equal(1, counts["GO"]);              // slovník s StringComparer.OrdinalIgnoreCase
        Assert.Empty(Inventory.CountWords([]));
    }

    [Fact]
    public void Unique_KeepsFirstOccurrenceOrder()
    {
        Assert.Equal(["b", "a", "c"], Inventory.Unique(["b", "a", "b", "c", "a"]));
        Assert.Equal(["a", "A"], Inventory.Unique(["a", "A", "a"]));   // tady velikost písmen rozhoduje
        Assert.Empty(Inventory.Unique([]));
    }

    [Fact]
    public void GroupByDomain_LowercasesDomain_AndKeepsInputOrder()
    {
        var groups = Inventory.GroupByDomain(
            ["eva@Example.com", "adam@test.org", "olga@example.COM", "petr@test.org", "jan@example.com"]);

        Assert.Equal(2, groups.Count);
        Assert.Equal(["eva@Example.com", "olga@example.COM", "jan@example.com"], groups["example.com"]);
        Assert.Equal(["adam@test.org", "petr@test.org"], groups["test.org"]);
    }

    [Fact]
    public void GroupByDomain_Empty()
    {
        Assert.Empty(Inventory.GroupByDomain([]));
    }

    [Fact]
    public void Merge_ReturnsNewList_AndKeepsInputs()
    {
        List<int> a = [1, 2];
        List<int> b = [3];

        var merged = Inventory.Merge(a, b);

        Assert.Equal([1, 2, 3], merged);
        Assert.Equal([1, 2], a);
        Assert.Equal([3], b);
        Assert.NotSame(a, merged);
        merged.Add(4);
        Assert.Equal([1, 2], a);
    }
}
