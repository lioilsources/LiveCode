using System.Diagnostics;

public class DrillTests
{
    [Theory]
    [InlineData(0, 5, 3)]      // celé pole
    [InlineData(0, 0, 3)]      // left == 0: pre[left - 1] by hodilo IndexOutOfRangeException
    [InlineData(5, 5, -9)]     // poslední prvek
    [InlineData(1, 3, 4)]
    [InlineData(2, 4, 10)]
    public void Sum(int left, int right, long want) =>
        Assert.Equal(want, new Prefix([3, -1, 4, 1, 5, -9]).Sum(left, right));

    [Fact]
    public void EmptyListDoesNotCrash() => _ = new Prefix([]);

    [Fact]
    public void SumDoesNotOverflowInt()
    {
        var prefix = new Prefix([int.MaxValue, int.MaxValue, int.MaxValue, int.MinValue]);

        Assert.Equal(3L * int.MaxValue, prefix.Sum(0, 2));   // int[] pre by tu ukázalo záporné číslo
        Assert.Equal(2L * int.MaxValue + int.MinValue, prefix.Sum(1, 3));
    }

    [Fact]
    public void SumIsConstantTime()
    {
        const int n = 200_000, queries = 50_000;
        var prefix = new Prefix(Enumerable.Repeat(1, n).ToArray());

        var sw = Stopwatch.StartNew();
        long total = 0;
        for (int q = 0; q < queries; q++) total += prefix.Sum(0, n - 1 - q % 1000);
        sw.Stop();

        long want = 0;
        for (int q = 0; q < queries; q++) want += n - q % 1000;
        Assert.Equal(want, total);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"5·10^4 dotazů trvalo {sw.Elapsed.TotalSeconds:F1} s — Sum iteruje (cyklus, `Skip/Take/Sum`)?");
    }
}
