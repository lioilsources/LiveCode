public class DrillTests
{
    private static Dictionary<string, string> Env(params (string Key, string Value)[] pairs) =>
        pairs.ToDictionary(p => p.Key, p => p.Value);

    [Fact]
    public void ConfigException_CarriesFieldsAndMessage()
    {
        var e = new ConfigException("PORT", "missing");
        Assert.IsAssignableFrom<AppException>(e);
        Assert.Equal(("PORT", "missing"), (e.Key, e.Reason));
        Assert.Equal("config PORT: missing", e.Message);
        Assert.Null(e.InnerException);
    }

    [Fact]
    public void ConfigException_PassesInnerToBase()
    {
        var cause = new FormatException("bad");
        var e = new ConfigException("PORT", "not an integer", cause);
        Assert.Same(cause, e.InnerException);
        Assert.Same(cause, new AppException("x", cause).InnerException);
    }

    [Fact]
    public void ConfigException_IsNotAnArgumentException()
    {
        // doménová chyba nemá dědit z vestavěné: `catch (ArgumentException)` by ji chytal omylem
        Assert.False(typeof(ArgumentException).IsAssignableFrom(typeof(ConfigException)));
        Assert.Equal(typeof(Exception), typeof(AppException).BaseType);
    }

    [Theory]
    [InlineData("8080", 8080)]
    [InlineData("1", 1)]
    [InlineData("65535", 65535)]
    public void ReadPort_Valid(string raw, int expected)
    {
        Assert.Equal(expected, Config.ReadPort(Env(("PORT", raw))));
    }

    [Fact]
    public void ReadPort_CustomKey()
    {
        Assert.Equal(9000, Config.ReadPort(Env(("PORT", "80"), ("ADMIN_PORT", "9000")), "ADMIN_PORT"));
    }

    [Fact]
    public void ReadPort_Missing_HasNoInner()
    {
        var e = Assert.Throws<ConfigException>(() => Config.ReadPort(Env()));
        Assert.Equal(("PORT", "missing"), (e.Key, e.Reason));
        // KeyNotFoundException z indexeru nemá utéct ven
        Assert.Null(e.InnerException);
    }

    [Theory]
    [InlineData("abc", typeof(FormatException))]
    [InlineData("", typeof(FormatException))]
    [InlineData("99999999999", typeof(OverflowException))]
    public void ReadPort_NotAnInteger_WrapsCause(string raw, Type causeType)
    {
        var e = Assert.Throws<ConfigException>(() => Config.ReadPort(Env(("DB_PORT", raw)), "DB_PORT"));
        Assert.Equal(("DB_PORT", "not an integer"), (e.Key, e.Reason));
        Assert.Equal("config DB_PORT: not an integer", e.Message);
        // int.TryParse by příčinu ztratil; tady ji chceme vidět jako %w
        Assert.IsType(causeType, e.InnerException);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("-1")]
    public void ReadPort_OutOfRange_HasNoInner(string raw)
    {
        var e = Assert.Throws<ConfigException>(() => Config.ReadPort(Env(("PORT", raw))));
        Assert.Equal("out of range", e.Reason);
        Assert.Null(e.InnerException);
    }

    [Fact]
    public void ReadPortOr_MissingReturnsFallback()
    {
        Assert.Equal(8080, Config.ReadPortOr(Env(), "PORT", 8080));
        Assert.Equal(443, Config.ReadPortOr(Env(("PORT", "443")), "PORT", 8080));
    }

    [Fact]
    public void ReadPortOr_OtherErrorsPropagateUntouched()
    {
        var e = Assert.Throws<ConfigException>(() => Config.ReadPortOr(Env(("PORT", "abc")), "PORT", 8080));
        Assert.Equal("not an integer", e.Reason);
        Assert.IsType<FormatException>(e.InnerException);
        // `throw ex;` (nebo nová výjimka) by stack trace začal až v ReadPortOr
        Assert.Contains("Config.ReadPort(", e.StackTrace);
    }

    [Fact]
    public void AllFailures_AreCatchableAsAppException()
    {
        foreach (var env in new[] { Env(), Env(("PORT", "abc")), Env(("PORT", "0")) })
        {
            Assert.ThrowsAny<AppException>(() => Config.ReadPort(env));
        }
    }
}
