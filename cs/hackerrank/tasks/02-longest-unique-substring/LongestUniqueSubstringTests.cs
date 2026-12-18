using System.Diagnostics;
using System.Text;

public class LongestUniqueSubstringTests
{
    [Theory]
    [InlineData("abcabcbb", 3)]
    [InlineData("bbbbb", 1)]
    [InlineData("pwwkew", 3)]
    [InlineData("", 0)]
    [InlineData("a", 1)]
    [InlineData("abcdef", 6)]
    [InlineData("abba", 2)]                 // levý okraj nesmí couvat: po "abb" je left = 2, 'a' na indexu 0 už je mimo okno
    [InlineData("dvdf", 3)]
    [InlineData("čočka", 4)]                // "očka"; č je v UTF-16 jeden char, tady problém není (v Go bajty dají 5)
    // 😀 je mimo BMP: v UTF-16 DVA chary (surrogate pair), ale JEDEN znak.
    // Po charech vyjde 4 (a, půlka, půlka, b), po runách 3 (a😀b).
    [InlineData("a\U0001F600b\U0001F600", 3)]
    // dvě různá emoji sdílí první půlku (high surrogate \uD83D) — po charech se „opakují"
    [InlineData("\U0001F600\U0001F601", 2)]
    public void LongestUniqueSubstring(string s, int want) =>
        Assert.Equal(want, Result.longestUniqueSubstring(s));

    [Fact]
    public void LargeRepeatingAlphabet()
    {
        var s = string.Concat(Enumerable.Repeat("abcdefghijklmnopqrstuvwxyz", 200_000 / 26));   // nejdelší unikátní běh je 26

        var sw = Stopwatch.StartNew();
        var got = Result.longestUniqueSubstring(s);
        sw.Stop();

        Assert.Equal(26, got);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"2·10^5 znaků trvalo {sw.Elapsed.TotalSeconds:F1} s — O(n²)?");
    }

    [Fact]
    public void LargeAllDistinctRun()
    {
        // 10^5 různých znaků (všechny mimo BMP, tedy surrogate pairs) a pak totéž znovu:
        // okno naroste na 10^5 a už se nezvětší. „Pro každý začátek jdi doprava, dokud to jde" je tu O(n²).
        const int distinct = 100_000;
        var block = new StringBuilder();
        for (int i = 0; i < distinct; i++) block.Append(new Rune(0x10000 + i).ToString());
        var s = block.ToString() + block;

        var sw = Stopwatch.StartNew();
        var got = Result.longestUniqueSubstring(s);
        sw.Stop();

        Assert.Equal(distinct, got);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"2·10^5 znaků trvalo {sw.Elapsed.TotalSeconds:F1} s — okno začínáš pokaždé od nuly?");
    }
}
