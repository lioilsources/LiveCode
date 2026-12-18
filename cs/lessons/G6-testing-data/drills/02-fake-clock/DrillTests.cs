using Microsoft.Extensions.Time.Testing;

public class DrillTests
{
    // Rok 2040: kdo sáhne na skutečné hodiny, dostane úplně jiné časy a testy spadnou.
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2040, 6, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly SessionStore _store;

    public DrillTests() => _store = new SessionStore(_time);

    [Fact]
    public void Lifetime_IsThirtyMinutes() => Assert.Equal(TimeSpan.FromMinutes(30), SessionStore.Lifetime);

    [Fact]
    public void NewSession_ReturnsTheUser()
    {
        var token = _store.Create("eva");

        Assert.Equal("eva", _store.GetUser(token));
    }

    [Fact]
    public void Session_IsValidOneTickBeforeExpiry()
    {
        var token = _store.Create("eva");

        _time.Advance(SessionStore.Lifetime - TimeSpan.FromTicks(1));

        Assert.Equal("eva", _store.GetUser(token));   // null? Počítáš vypršení ze skutečných hodin?
    }

    [Fact]
    public void Session_ExpiresExactlyAtLifetime()
    {
        var token = _store.Create("eva");

        _time.Advance(SessionStore.Lifetime);

        Assert.Null(_store.GetUser(token));   // pořád platí? Porovnáváš se skutečným časem, nebo `>` místo `>=`?
    }

    [Fact]
    public void ReadingTheSession_ExtendsIt()
    {
        var token = _store.Create("eva");

        _time.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal("eva", _store.GetUser(token));   // čtení v 20. minutě → platí do 50. minuty

        _time.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal("eva", _store.GetUser(token));   // 40. minuta: bez prodloužení by tady už bylo null

        _time.Advance(SessionStore.Lifetime);
        Assert.Null(_store.GetUser(token));           // 30 minut bez čtení → konec
    }

    [Fact]
    public void ExpiredSession_IsNotRevivedByReading()
    {
        var token = _store.Create("eva");
        _time.Advance(TimeSpan.FromHours(1));

        Assert.Null(_store.GetUser(token));
        Assert.Null(_store.GetUser(token));   // ani druhé čtení prošlou session neoživí
    }

    [Fact]
    public void UnknownToken_IsNull() => Assert.Null(_store.GetUser("no-such-token"));

    [Fact]
    public void Tokens_AreUniquePerSession()
    {
        var first = _store.Create("eva");
        var second = _store.Create("eva");

        Assert.NotEqual(first, second);
        Assert.Equal("eva", _store.GetUser(first));
        Assert.Equal("eva", _store.GetUser(second));
    }

    [Fact]
    public void Sessions_AreIndependent()
    {
        var eva = _store.Create("eva");
        _time.Advance(TimeSpan.FromMinutes(20));
        var adam = _store.Create("adam");
        _time.Advance(TimeSpan.FromMinutes(15));   // eva: 35 min bez čtení, adam: 15 min

        Assert.Null(_store.GetUser(eva));
        Assert.Equal("adam", _store.GetUser(adam));
    }
}
