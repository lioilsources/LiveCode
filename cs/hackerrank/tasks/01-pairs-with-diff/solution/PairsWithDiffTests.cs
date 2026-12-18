using System.Diagnostics;

public class PairsWithDiffTests
{
    [Fact]
    public void Sample() => Assert.Equal(3, Result.countPairs([1, 5, 3, 4, 2], 2));

    [Theory]
    [InlineData(new[] { 1, 2, 3 }, 5, 0)]                          // žádná dvojice
    [InlineData(new[] { 10, 20, 30, 40 }, 10, 3)]                  // všichni sousedé
    [InlineData(new[] { -3, 0, 3, -6 }, 3, 3)]                     // záporná čísla
    [InlineData(new[] { 7, 1, 4 }, 3, 2)]                          // na pořadí nezáleží
    [InlineData(new[] { 1, 3 }, 2, 1)]                             // každou dvojici jednou (ne i x - k)
    // int.MaxValue + 1 přeteče na int.MinValue — a ten v poli JE → falešná dvojice
    [InlineData(new[] { int.MaxValue, int.MinValue }, 1, 0)]
    [InlineData(new[] { int.MaxValue, 0 }, int.MaxValue, 1)]       // platná dvojice na hranici
    // int.MaxValue + int.MaxValue přeteče na -2 — a -2 v poli je
    [InlineData(new[] { -2, int.MaxValue }, int.MaxValue, 0)]
    public void CountPairs(int[] arr, int k, int want) =>
        Assert.Equal(want, Result.countPairs([.. arr], k));

    [Fact]
    public void Large()
    {
        const int n = 400_000;
        // sestupně 3(n-1), …, 3, 0 → partner každého prvku je hned před ním,
        // takže `arr.Contains(x + k)` projde skoro celý začátek listu
        var arr = new List<int>(n);
        for (int i = n - 1; i >= 0; i--) arr.Add(i * 3);

        var sw = Stopwatch.StartNew();
        var got = Result.countPairs(arr, 3);
        sw.Stop();

        Assert.Equal(n - 1, got);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"n = 4·10^5 trvalo {sw.Elapsed.TotalSeconds:F1} s — `arr.Contains` je O(n), použij HashSet");
    }
}
