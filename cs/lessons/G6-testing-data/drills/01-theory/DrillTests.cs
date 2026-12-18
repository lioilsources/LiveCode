using System.Reflection;

// --- DANÝ kód pod testem ------------------------------------------------------

public static class AgeParser
{
    public static int Parse(string raw)
    {
        var age = int.Parse(raw);   // okrajové mezery snese, jinak FormatException
        if (age is < 0 or > 150)
            throw new ArgumentOutOfRangeException(nameof(raw), age, "age out of range");
        return age;
    }
}

// --- kontrola TVÝCH tabulek ---------------------------------------------------

public class DrillTests
{
    private static MethodInfo Method(string name) =>
        typeof(AgeParserTests).GetMethod(name) ?? throw new InvalidOperationException($"chybí metoda {name}");

    private static List<object?[]> InlineRows(MethodInfo method) =>
        method.GetCustomAttributes<InlineDataAttribute>().SelectMany(a => a.GetData(method)).ToList();

    [Fact]
    public void ValidInput_IsATheoryWithAtLeastThreeInlineRows()
    {
        var method = Method(nameof(AgeParserTests.Parse_ValidInput_ReturnsAge));

        Assert.NotNull(method.GetCustomAttribute<TheoryAttribute>());
        Assert.True(InlineRows(method).Count >= 3, "chci aspoň 3× [InlineData]");
    }

    [Fact]
    public void ValidInput_RowsMatchTheSpecAndCoverBothBoundaries()
    {
        var rows = InlineRows(Method(nameof(AgeParserTests.Parse_ValidInput_ReturnsAge)));

        Assert.All(rows, row => Assert.Equal((int)row[1]!, AgeParser.Parse((string)row[0]!)));
        Assert.Contains(rows, row => (int)row[1]! == 0);
        Assert.Contains(rows, row => (int)row[1]! == 150);
    }

    [Fact]
    public void NotNumbers_IsTheoryDataWithAtLeastThreeRowsThatAllThrowFormatException()
    {
        var method = Method(nameof(AgeParserTests.Parse_NotANumber_ThrowsFormatException));
        Assert.NotNull(method.GetCustomAttribute<TheoryAttribute>());
        Assert.Equal(nameof(AgeParserTests.NotNumbers), method.GetCustomAttribute<MemberDataAttribute>()?.MemberName);

        IEnumerable<object[]> data = AgeParserTests.NotNumbers;
        var rows = data.ToList();

        Assert.True(rows.Count >= 3, "chci aspoň 3 řádky v NotNumbers");
        Assert.All(rows, row => Assert.Throws<FormatException>(() => AgeParser.Parse((string)row[0])));
    }

    [Fact]
    public void OutOfRange_RowsAreBelowAndAboveTheLimits()
    {
        var method = Method(nameof(AgeParserTests.Parse_OutOfRange_ThrowsArgumentOutOfRange));
        Assert.NotNull(method.GetCustomAttribute<TheoryAttribute>());
        var values = InlineRows(method).Select(row => int.Parse((string)row[0]!)).ToList();

        Assert.Contains(values, v => v < 0);
        Assert.Contains(values, v => v > 150);
    }
}
