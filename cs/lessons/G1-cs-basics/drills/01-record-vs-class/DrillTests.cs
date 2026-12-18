public class DrillTests
{
    [Fact]
    public void Money_WithSameValues_IsEqual()
    {
        var a = new Money(1250, "CZK");
        var b = new Money(1250, "CZK");

        Assert.True(a == b, "record porovnává hodnotou: == mezi dvěma instancemi se stejnými poli je true");
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.False(ReferenceEquals(a, b));
        Assert.NotEqual(a, new Money(1250, "EUR"));
    }

    [Fact]
    public void Money_IsARecord()
    {
        // positional record vygeneruje <Clone>$ (to, co volá `with`) a Deconstruct
        Assert.NotNull(typeof(Money).GetMethod("<Clone>$"));
        var (amount, currency) = new Money(5, "EUR");
        Assert.Equal((5L, "EUR"), (amount, currency));
        Assert.Equal("Money { Amount = 5, Currency = EUR }", new Money(5, "EUR").ToString());
    }

    [Fact]
    public void Money_InHashSet_DuplicatesCollapse()
    {
        var set = new HashSet<Money> { new(100, "CZK"), new(100, "CZK"), new(200, "CZK") };
        Assert.Equal(2, set.Count);
    }

    [Fact]
    public void Zero_HasZeroAmount()
    {
        Assert.Equal(new Money(0, "USD"), Money.Zero("USD"));
    }

    [Fact]
    public void Add_ReturnsNewMoney_AndKeepsOperands()
    {
        var a = new Money(1000, "CZK");
        var b = new Money(250, "CZK");

        var sum = a.Add(b);

        Assert.Equal(new Money(1250, "CZK"), sum);
        Assert.Equal(new Money(1000, "CZK"), a);
        Assert.Equal(new Money(250, "CZK"), b);
    }

    [Fact]
    public void Add_DifferentCurrency_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => new Money(1, "CZK").Add(new Money(1, "EUR")));
    }

    [Fact]
    public void Wallet_StartsAtZero_AndDepositsAccumulate()
    {
        var wallet = new Wallet("EUR");
        Assert.Equal(Money.Zero("EUR"), wallet.Balance);

        wallet.Deposit(new Money(300, "EUR"));
        wallet.Deposit(new Money(200, "EUR"));

        Assert.Equal(new Money(500, "EUR"), wallet.Balance);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-5L)]
    public void Wallet_NonPositiveDeposit_Throws(long amount)
    {
        var wallet = new Wallet("EUR");
        Assert.Throws<ArgumentOutOfRangeException>(() => wallet.Deposit(new Money(amount, "EUR")));
        Assert.Equal(Money.Zero("EUR"), wallet.Balance);
    }

    [Fact]
    public void Wallet_WrongCurrency_ThrowsAndKeepsBalance()
    {
        var wallet = new Wallet("EUR");
        wallet.Deposit(new Money(100, "EUR"));

        Assert.Throws<InvalidOperationException>(() => wallet.Deposit(new Money(100, "CZK")));
        Assert.Equal(new Money(100, "EUR"), wallet.Balance);
    }

    [Fact]
    public void Wallet_IsAClass_ComparedByIdentity()
    {
        var a = new Wallet("EUR");
        var b = new Wallet("EUR");

        Assert.NotEqual(a, b);   // stejný obsah, dva objekty
        Assert.Null(typeof(Wallet).GetMethod("<Clone>$"));   // Wallet není record

        var alias = a;            // druhý odkaz na tentýž objekt
        alias.Deposit(new Money(100, "EUR"));
        Assert.Equal(new Money(100, "EUR"), a.Balance);
    }

    [Fact]
    public void Wallet_BalanceSetter_IsNotPublic()
    {
        var setter = typeof(Wallet).GetProperty(nameof(Wallet.Balance))!.SetMethod;
        Assert.NotNull(setter);
        Assert.False(setter.IsPublic, "Balance mění jen Deposit: { get; private set; }");
    }
}
