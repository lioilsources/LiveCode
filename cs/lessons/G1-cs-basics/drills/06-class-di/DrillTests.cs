using System.Reflection;

// Čas, který řídí test. V Go by to byl struct s metodou Now(); tady implementuje IClock explicitně.
// (V reálném .NET kódu bys vzal vestavěný TimeProvider a v testu FakeTimeProvider, viz G3/G6.)
public sealed class FakeClock(DateTimeOffset start) : IClock
{
    public DateTimeOffset UtcNow { get; private set; } = start;
    public void Advance(TimeSpan delta) => UtcNow += delta;
}

public class DrillTests
{
    private static readonly DateTimeOffset T0 = new(2030, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    private readonly FakeClock _clock = new(T0);   // xUnit vytvoří novou instanci třídy pro každý test
    private readonly SessionService _service;

    public DrillTests() => _service = new SessionService(_clock, Ttl);

    [Fact]
    public void Start_ReturnsExpiryFromInjectedClock()
    {
        // s DateTimeOffset.UtcNow přímo ve službě by tu vyšel dnešek, ne rok 2030
        Assert.Equal(T0 + Ttl, _service.Start("eva"));
    }

    [Fact]
    public void Session_IsActiveUntilTtlPasses()
    {
        _service.Start("eva");
        Assert.True(_service.IsActive("eva"));
        _clock.Advance(Ttl - Second);
        Assert.True(_service.IsActive("eva"));
        _clock.Advance(Second);
        Assert.False(_service.IsActive("eva"), "přesně v čase vypršení už session neplatí (now < expiresAt)");
    }

    [Fact]
    public void UnknownUser_IsNotActive()
    {
        Assert.False(_service.IsActive("nobody"));
    }

    [Fact]
    public void StartAgain_MovesTheExpiry()
    {
        _service.Start("eva");
        _clock.Advance(Ttl - Second);
        Assert.Equal(T0 + Ttl - Second + Ttl, _service.Start("eva"));
        _clock.Advance(Ttl - Second);
        Assert.True(_service.IsActive("eva"));
    }

    [Fact]
    public void Users_AreTrackedSeparately()
    {
        _service.Start("eva");
        _clock.Advance(Ttl - Second);
        _service.Start("adam");
        _clock.Advance(Second);
        Assert.False(_service.IsActive("eva"));
        Assert.True(_service.IsActive("adam"));
    }

    [Fact]
    public void TwoServices_DoNotShareState()
    {
        var a = new SessionService(_clock, Ttl);
        var b = new SessionService(_clock, Ttl);
        a.Start("eva");
        Assert.False(b.IsActive("eva"), "slovník se stavem patří instanci, ne `static` poli");
    }

    [Fact]
    public void SystemClock_ReturnsCurrentUtcTime()
    {
        var before = DateTimeOffset.UtcNow;
        var now = new SystemClock().UtcNow;
        var after = DateTimeOffset.UtcNow;

        Assert.Equal(TimeSpan.Zero, now.Offset);
        Assert.InRange(now, before, after);
        Assert.False(new SessionService(new SystemClock(), Ttl).IsActive("eva"));
    }

    [Fact]
    public void Service_DependsOnTheInterface()
    {
        Assert.True(typeof(IClock).IsInterface);
        Assert.True(typeof(IClock).IsAssignableFrom(typeof(SystemClock)), "class SystemClock : IClock");

        var ctor = Assert.Single(typeof(SessionService).GetConstructors());
        var parameters = ctor.GetParameters().Select(p => p.ParameterType).ToArray();
        Assert.Equal([typeof(IClock), typeof(TimeSpan)], parameters);
    }

    [Fact]
    public void Service_HasNoStaticState()
    {
        var staticFields = typeof(SessionService).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.Empty(staticFields);
    }
}
