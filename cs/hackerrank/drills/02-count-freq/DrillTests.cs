using System.Diagnostics;

public class DrillTests
{
    [Theory]
    [InlineData(new[] { 1, 2, 2, 3, 2 }, 2)]          // jasný vítěz
    [InlineData(new[] { 7 }, 7)]                      // jeden prvek
    [InlineData(new[] { 5, 3, 5, 3, 9 }, 3)]          // shoda → nejmenší
    [InlineData(new[] { 4, 9, 1, 6 }, 1)]             // všechno jednou → nejmenší
    [InlineData(new[] { -2, -2, 0, 0, -5 }, -2)]      // záporná čísla
    [InlineData(new[] { 0, 0, -2, -2, -5 }, -2)]      // menší hodnota přišla POZDĚJI: GroupBy + OrderBy vrátí 0
    [InlineData(new[] { 9, 8, 8, 9, -1 }, 8)]         // shoda 9 a 8: devítka je v nums dřív, vyhrát má menší osmička
    public void MostFrequent(int[] nums, int want) =>
        Assert.Equal(want, Freq.MostFrequent(nums));

    [Fact]
    public void LargeInputNeedsADictionary()
    {
        const int distinct = 50_000;
        var nums = new List<int>();
        for (int round = 0; round < 2; round++)
            for (int v = distinct; v >= 1; v--) nums.Add(v);   // každá hodnota 2×…
        nums.Add(7);                                          // …a sedmička 3×

        var sw = Stopwatch.StartNew();
        var got = Freq.MostFrequent(nums);
        sw.Stop();

        Assert.Equal(7, got);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"10^5 čísel trvalo {sw.Elapsed.TotalSeconds:F1} s — `nums.Count(y => y == x)` v cyklu je O(n²)");
    }
}
