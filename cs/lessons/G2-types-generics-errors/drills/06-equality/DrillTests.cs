public class DrillTests
{
    [Fact]
    public void Money_KeepsOriginalCurrency()
    {
        var m = new Money(10m, "czk");
        Assert.Equal(10m, m.Amount);
        Assert.Equal("czk", m.Currency);
        Assert.False(typeof(Money).IsValueType);
    }

    [Fact]
    public void Equals_IgnoresCurrencyCase()
    {
        var a = new Money(10m, "czk");
        var b = new Money(10m, "CZK");
        Assert.True(a.Equals(b));
        Assert.True(a.Equals((object)b));
        Assert.True(a == b);
        Assert.False(a != b);
        Assert.False(ReferenceEquals(a, b));
    }

    [Fact]
    public void Equals_DiffersOnAmountOrCurrency()
    {
        var a = new Money(10m, "CZK");
        Assert.NotEqual(a, new Money(11m, "CZK"));
        Assert.NotEqual(a, new Money(10m, "EUR"));
        Assert.True(a != new Money(10m, "EUR"));
    }

    [Fact]
    public void Equals_DecimalScaleDoesNotMatter()
    {
        // 10.0m a 10.00m jsou rovné decimaly a mají stejný hash
        Assert.Equal(new Money(10.0m, "CZK"), new Money(10.00m, "czk"));
        Assert.Equal(new Money(10.0m, "CZK").GetHashCode(), new Money(10.00m, "czk").GetHashCode());
    }

    [Fact]
    public void GetHashCode_ConsistentWithEquals()
    {
        // HashCode.Combine(Amount, Currency) by dal "czk" a "CZK" různý hash
        Assert.Equal(new Money(10m, "czk").GetHashCode(), new Money(10m, "CZK").GetHashCode());
    }

    [Fact]
    public void HashSet_And_Dictionary_FindEqualMoney()
    {
        var set = new HashSet<Money> { new(10m, "czk"), new(10m, "CZK"), new(10m, "Czk") };
        Assert.Single(set);

        var prices = new Dictionary<Money, string> { [new Money(5m, "EUR")] = "coffee" };
        Assert.Equal("coffee", prices[new Money(5m, "eur")]);
        Assert.True(prices.ContainsKey(new Money(5.00m, "Eur")));
    }

    [Fact]
    public void Null_IsHandledEverywhere()
    {
        var m = new Money(1m, "CZK");
        Money? none = null;
        Assert.False(m.Equals(none));
        Assert.False(m.Equals((object?)null));
        Assert.False(m == none);
        Assert.False(none == m);
        Assert.True(none == null);
        Assert.True(m != none);
        Assert.True(none != m);
    }

    [Fact]
    public void Equals_OtherType_IsFalse()
    {
        Assert.False(new Money(1m, "CZK").Equals("1 CZK"));
        Assert.False(new Money(1m, "CZK").Equals(1m));
    }

    [Fact]
    public void ImplementsIEquatable()
    {
        Assert.True(typeof(IEquatable<Money>).IsAssignableFrom(typeof(Money)));
    }
}
