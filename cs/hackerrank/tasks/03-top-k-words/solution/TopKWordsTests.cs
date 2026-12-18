using System.Diagnostics;
using System.Globalization;

public class TopKWordsTests
{
    [Theory]
    [InlineData("the cat and The dog and the bird", 2, new[] { "the", "and" })]   // sample
    [InlineData("b a c b a c", 3, new[] { "a", "b", "c" })]                        // shoda → abecedně
    // GroupBy + OrderByDescending bez ThenBy vrátí b, a — při shodě drží pořadí prvního výskytu
    [InlineData("b a c b a c", 2, new[] { "a", "b" })]
    [InlineData("x y x", 10, new[] { "x", "y" })]                                  // k > počet různých slov
    [InlineData("  go\tgo\n\ngo  rust \t", 2, new[] { "go", "rust" })]            // všechny druhy whitespace; Split(' ') by dal "" a "go\tgo"
    [InlineData("Go GO go gO Rust", 1, new[] { "go" })]                            // case-insensitive
    [InlineData("go\r\nrust\r\ngo\r\n", 2, new[] { "go", "rust" })]               // \r není součást slova
    // ordinálně: "f" (102) < "é" (233); výchozí (kulturní) řazení dá é před f
    [InlineData("é f é f", 2, new[] { "f", "é" })]
    public void TopKWords(string text, int k, string[] want) =>
        Assert.Equal(want, Result.topKWords(text, k));

    [Fact]
    public void EmptyText() => Assert.Empty(Result.topKWords("", 3));

    [Fact]
    public void LowercaseDoesNotDependOnCulture()
    {
        // Na serveru může běžet libovolná kultura. V turečtině je "I".ToLower() == "ı" (bez tečky),
        // takže "IRIS" a "iris" by byla dvě různá slova. ToLowerInvariant() to nedělá.
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("tr-TR");
            Assert.Equal(["iris", "go"], Result.topKWords("IRIS go iris", 2));
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    [Fact]
    public void Large()
    {
        const int distinct = 50_000;
        var words = Enumerable.Range(0, distinct).Reverse().Select(i => $"w{i:D5}").ToList();   // w49999 … w00000, každé 2×
        var text = string.Join(' ', words.Concat(words).Concat(["Zzz", "zzz", "ZZZ"]));         // a jedno slovo 3×

        var sw = Stopwatch.StartNew();
        var got = Result.topKWords(text, 3);
        sw.Stop();

        Assert.Equal(["zzz", "w00000", "w00001"], got);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"10^5 slov trvalo {sw.Elapsed.TotalSeconds:F1} s — `words.Count(x => x == w)` v cyklu je O(n²), použij Dictionary");
    }
}
