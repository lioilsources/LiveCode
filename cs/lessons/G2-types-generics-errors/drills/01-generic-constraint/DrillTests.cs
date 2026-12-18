using System.Collections;
using System.Reflection;

public class DrillTests
{
    [Fact]
    public void Max_WorksForAnyComparable()
    {
        Assert.Equal(9, Generic.Max([3, 9, 4]));
        Assert.Equal("zucchini", Generic.Max(["pear", "zucchini", "apple"]));
        Assert.Equal(new Version(1, 10), Generic.Max([new Version(1, 9), new Version(1, 10), new Version(0, 99)]));
    }

    [Fact]
    public void Max_OnTie_ReturnsFirst()
    {
        // Score porovnává jen Points; Name rozliší, KTERÝ ze shodných prvků vyhrál
        var max = Generic.Max([new Score("ann", 5), new Score("bob", 7), new Score("cyril", 7)]);
        Assert.Equal("bob", max.Name);
    }

    [Fact]
    public void Max_Empty_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => Generic.Max(Array.Empty<int>()));
    }

    [Fact]
    public void Max_EnumeratesOnce()
    {
        // `items.First()` + foreach by vstup prošly dvakrát
        var once = new OnceEnumerable<int>([4, 8, 1]);
        Assert.Equal(8, Generic.Max(once));
    }

    [Fact]
    public void Max_HasComparableConstraint()
    {
        var t = typeof(Generic).GetMethod("Max")!.GetGenericArguments()[0];
        Assert.Contains(typeof(IComparable<>).MakeGenericType(t), t.GetGenericParameterConstraints());
    }

    [Fact]
    public void GroupInto_KeepsFirstSeenKeyOrderAndItemOrder()
    {
        var groups = Generic.GroupInto(["bob", "ann", "bea", "al", "cyril"], s => s[0]);
        Assert.Equal(['b', 'a', 'c'], groups.Keys);
        Assert.Equal(["bob", "bea"], groups['b']);
        Assert.Equal(["ann", "al"], groups['a']);
        Assert.Equal(["cyril"], groups['c']);
    }

    [Fact]
    public void GroupInto_Empty_ReturnsEmptyDictionary()
    {
        Assert.Empty(Generic.GroupInto(Array.Empty<string>(), s => s.Length));
    }

    [Fact]
    public void Fill_CreatesDistinctInstances()
    {
        var carts = Generic.Fill<Cart>(3);
        Assert.Equal(3, carts.Count);
        carts[0].Items.Add("pen");
        // jedna instance třikrát v listu by sdílela Items
        Assert.Empty(carts[1].Items);
        Assert.False(ReferenceEquals(carts[1], carts[2]));
        Assert.Empty(Generic.Fill<Cart>(0));
    }

    [Fact]
    public void Fill_NegativeCount_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Generic.Fill<Cart>(-1));
    }

    [Fact]
    public void Fill_HasClassAndNewConstraints()
    {
        var t = typeof(Generic).GetMethod("Fill")!.GetGenericArguments()[0];
        var attrs = t.GenericParameterAttributes;
        Assert.True(attrs.HasFlag(GenericParameterAttributes.ReferenceTypeConstraint), "chybí `class`");
        Assert.True(attrs.HasFlag(GenericParameterAttributes.DefaultConstructorConstraint), "chybí `new()`");
    }
}

public sealed class Cart
{
    public List<string> Items { get; } = [];
}

public sealed record Score(string Name, int Points) : IComparable<Score>
{
    public int CompareTo(Score? other) => other is null ? 1 : Points.CompareTo(other.Points);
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
