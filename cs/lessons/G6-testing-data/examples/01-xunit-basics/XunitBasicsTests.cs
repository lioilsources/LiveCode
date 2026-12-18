// EXAMPLE 01 — xUnit v kostce: [Fact], [Theory] jako table-driven test, Assert.Throws,
//              Equal vs Equivalent, Assert.Collection, async test
//
//   dotnet test lessons/G6-testing-data/examples/01-xunit-basics
//
// Ukázka je sama testovací projekt (XunitBasics.csproj), ne skript: kód pod testem i testy jsou
// v jednom souboru, aby se to dalo číst naráz. V projektu: AgeParser.cs + AgeParserTests.cs.
// Životní cyklus (konstruktor, IDisposable, IAsyncLifetime, fixtures) je vedle v LifecycleTests.cs.

// --- kód pod testem -----------------------------------------------------------

public static class AgeParser
{
    public static int Parse(string raw)
    {
        // int.Parse snese okrajové mezery; neplatný text → FormatException
        var age = int.Parse(raw);
        if (age is < 0 or > 150)
            throw new ArgumentOutOfRangeException(nameof(raw), age, "age out of range");
        return age;
    }
}

public record Line(string Sku, int Qty, decimal UnitPrice)
{
    public decimal Total => Qty * UnitPrice;
}

// class, ne record: rovnost je REFERENČNÍ (G1)
public class CartSummary
{
    public required int Items { get; init; }
    public required decimal Total { get; init; }
}

public static class Cart
{
    public static CartSummary Summarize(IEnumerable<Line> lines)
    {
        var list = lines.ToList();
        return new CartSummary { Items = list.Sum(l => l.Qty), Total = list.Sum(l => l.Total) };
    }

    public static async Task<decimal> TotalWithShippingAsync(IEnumerable<Line> lines, Func<Task<decimal>> shipping)
    {
        var total = Summarize(lines).Total;
        return total >= 1000m ? total : total + await shipping();
    }
}

// --- testy --------------------------------------------------------------------

public class AgeParserTests
{
    // [Fact] = jeden test bez parametrů (≈ func TestX(t *testing.T))
    [Fact]
    public void Parse_PlainNumber_ReturnsIt()
    {
        Assert.Equal(42, AgeParser.Parse("42"));   // pořadí: (expected, actual) — hláška to tak vypíše
    }

    // [Theory] + [InlineData] = table-driven test: každý řádek je samostatný test v reportu
    // (≈ t.Run nad []struct). Hodnoty v atributu musí být konstanty kompilace.
    [Theory]
    [InlineData("0", 0)]
    [InlineData("007", 7)]
    [InlineData(" 7 ", 7)]
    [InlineData("150", 150)]
    public void Parse_ValidInput_ReturnsAge(string raw, int expected)
    {
        Assert.Equal(expected, AgeParser.Parse(raw));
    }

    // Chybové případy ve druhé tabulce, ať v těle testu není `if`.
    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("4.5")]
    public void Parse_NotANumber_ThrowsFormatException(string raw)
    {
        // Assert.Throws<T> chce PŘESNĚ typ T (podtřída neprojde) a vrátí výjimku k dalším assertům
        Assert.Throws<FormatException>(() => AgeParser.Parse(raw));
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("151")]
    public void Parse_OutOfRange_ThrowsWithParamName(string raw)
    {
        var ex = Assert.Throws<ArgumentOutOfRangeException>(() => AgeParser.Parse(raw));
        Assert.Equal("raw", ex.ParamName);
        // ThrowsAny<ArgumentException> by prošlo i s podtřídou; ber ho, jen když typ není podstatný
        Assert.ThrowsAny<ArgumentException>(() => AgeParser.Parse(raw));
    }
}

public class CartTests
{
    // [MemberData] = tabulka z kódu: hodí se na objekty, které nejdou do atributu (decimal, record, list)
    public static TheoryData<Line[], decimal> Totals => new()
    {
        { [], 0m },
        { [new Line("pen", 2, 25m)], 50m },
        { [new Line("pen", 2, 25m), new Line("ink", 1, 99.90m)], 149.90m },
    };

    [Theory]
    [MemberData(nameof(Totals))]
    public void Summarize_SumsLineTotals(Line[] lines, decimal expected)
    {
        Assert.Equal(expected, Cart.Summarize(lines).Total);
    }

    [Fact]
    public void Records_CompareByValue()
    {
        // record: Equals podle hodnot → Assert.Equal stačí (≈ reflect.DeepEqual)
        Assert.Equal(new Line("pen", 1, 10m), new Line("pen", 1, 10m));
    }

    [Fact]
    public void Classes_CompareByReference_UseEquivalent()
    {
        var got = Cart.Summarize([new Line("pen", 2, 25m)]);

        // Assert.Equal(new CartSummary { Items = 2, Total = 50m }, got) by SPADLO: dvě různé instance.
        // Equivalent porovná veřejné vlastnosti; anonymní objekt stačí (≈ Jest toMatchObject).
        Assert.Equivalent(new { Items = 2, Total = 50m }, got);
    }

    [Fact]
    public void Collection_ChecksEachItemInOrder()
    {
        Line[] lines = [new("pen", 2, 25m), new("ink", 1, 99.90m)];

        // jeden inspector na prvek, počet musí sedět; hláška řekne, KTERÝ prvek nesedí
        Assert.Collection(lines,
            first => Assert.Equal("pen", first.Sku),
            second => Assert.Equal(99.90m, second.Total));

        Assert.Single(lines, l => l.Sku == "ink");       // právě jeden (≈ Single v LINQ)
        Assert.Contains(lines, l => l.Qty == 2);
        Assert.All(lines, l => Assert.True(l.Qty > 0));
        Assert.Equal(["pen", "ink"], lines.Select(l => l.Sku));   // sekvence se porovnávají po prvcích
    }

    // async test vrací Task; xUnit ho dočká. `async void` hlásí analyzer jako xUnit1048
    // (xUnit 2 ho ještě snese, v3 už ne) — výjimku by nebylo kam vrátit.
    [Fact]
    public async Task TotalWithShipping_UnderLimit_AddsShipping()
    {
        var total = await Cart.TotalWithShippingAsync([new Line("pen", 2, 25m)], () => Task.FromResult(99m));

        Assert.Equal(149m, total);
    }

    [Fact]
    public async Task TotalWithShipping_ShippingFails_Propagates()
    {
        // 🧨 bez `await` před Assert.ThrowsAsync test skončí dřív, než se cokoli ověří;
        //    xUnit analyzer to tady naštěstí hlásí jako chybu kompilace xUnit2021
        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            Cart.TotalWithShippingAsync([new Line("pen", 1, 1m)], () => throw new HttpRequestException("carrier down")));

        Assert.Equal("carrier down", ex.Message);
    }
}
