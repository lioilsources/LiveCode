using System.Diagnostics;

public class DrillTests
{
    [Fact]
    public void Basic() =>
        Assert.Equal([3, 1, 4, 1, 5], Input.ReadInts(new StringReader("5\n3 1 4 1 5\n")));

    [Theory]
    [InlineData("4\r\n-1 2\r\n3 -4\r\n")]       // Windows konce řádků
    [InlineData("4 -1 2 3 -4")]                 // jeden řádek, bez \n na konci
    [InlineData("\n\n4\n-1\n2\n3\n-4\n\n")]     // číslo na řádek a prázdné řádky
    [InlineData("4\n-1  2\t3   -4\n")]          // dvě mezery a tab: Split(' ') by dal prázdný token
    public void LayoutDoesNotMatter(string text) =>
        Assert.Equal([-1, 2, 3, -4], Input.ReadInts(new StringReader(text)));

    [Fact]
    public void ZeroGivesEmptyList() =>
        Assert.Empty(Input.ReadInts(new StringReader("0\n")));

    [Fact]
    public void TakesExactlyNNumbers() =>
        // za polem vstup běžně pokračuje (počet dotazů, další pole…) — to už není tvoje
        Assert.Equal([10, 20], Input.ReadInts(new StringReader("2\n10 20\n99\n")));

    [Theory]
    [InlineData("3\n1 2\n")]   // méně čísel než n: t[k] by hodilo IndexOutOfRangeException
    [InlineData("2\n1 x\n")]   // token není číslo
    [InlineData("")]           // prázdný vstup: t[0] na prázdném poli
    [InlineData("  \r\n ")]    // jen whitespace je taky prázdný vstup
    public void Errors(string text) =>
        Assert.Throws<FormatException>(() => Input.ReadInts(new StringReader(text)));

    [Fact]
    public void IsFast()
    {
        const int n = 300_000;
        var text = $"{n}\n" + string.Join(' ', Enumerable.Range(0, n));

        var sw = Stopwatch.StartNew();
        var got = Input.ReadInts(new StringReader(text));
        sw.Stop();

        Assert.Equal(n, got.Count);
        Assert.Equal(n - 1, got[^1]);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"3·10^5 čísel trvalo {sw.Elapsed.TotalSeconds:F1} s — to je timeout. `tokens.RemoveAt(0)` v cyklu? " +
            "Každé RemoveAt(0) posune celý zbytek listu.");
    }
}
