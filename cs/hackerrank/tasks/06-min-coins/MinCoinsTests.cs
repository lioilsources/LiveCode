using System.Diagnostics;

public class MinCoinsTests
{
    [Theory]
    [InlineData(new[] { 1, 2, 5 }, 11, 3)]                 // sample
    [InlineData(new[] { 1, 3, 4 }, 6, 2)]                  // greedy dá 4+1+1, správně 3+3
    // nemožné: s „nekonečnem" int.MaxValue je dp[1] + 1 == int.MinValue, a to je menší než všechno
    [InlineData(new[] { 2 }, 3, -1)]
    [InlineData(new[] { 1 }, 0, 0)]                        // nulová částka
    [InlineData(new[] { 7 }, 7, 1)]                        // přesně jedna mince
    [InlineData(new[] { 186, 419, 83, 408 }, 6249, 20)]    // velké mince
    [InlineData(new[] { 5, 10 }, 3, -1)]                   // všechny mince větší než částka
    [InlineData(new[] { 10_000 }, 9_999, -1)]              // mince větší než celé dp pole: dp[x - c] mimo rozsah
    public void MinCoins(int[] coins, int amount, int want) =>
        Assert.Equal(want, Result.minCoins([.. coins], amount));

    [Fact]
    public void Large()
    {
        var coins = Enumerable.Range(0, 50).Select(i => 2 * i + 3).ToList();   // 3, 5, 7, …, 101 — samé liché mince
        // 10^5 je sudé → potřebuješ sudý počet lichých mincí; 10^5 / 101 > 990,
        // takže aspoň 991, nejbližší sudé je 992 (992 × 101 = 100 192 ≥ 10^5, jde vyskládat).
        var sw = Stopwatch.StartNew();
        var got = Result.minCoins(coins, 100_000);   // rekurze shora: hloubka až 10^5 / 3 → „Stack overflow."
        sw.Stop();

        Assert.Equal(992, got);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2), $"amount = 10^5, 50 mincí trvalo {sw.Elapsed.TotalSeconds:F1} s");
    }
}
