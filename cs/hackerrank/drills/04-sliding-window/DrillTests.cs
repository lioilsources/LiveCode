using System.Diagnostics;

public class DrillTests
{
    public static TheoryData<int[], int, long?> Cases => new()
    {
        { [1, 4, 2, 10, 2, 3, 1, 0, 20], 4, 24 },        // okno uprostřed
        { [-1, -2, -3, -4], 2, -3 },                     // všechno záporné: best nezačínej na 0
        { [5], 1, 5 },
        { [1, 2, 3], 3, 6 },                             // okno je celé pole
        { [1, 2, 3], 4, null },                          // k > Count
        { [1, 2, 3], 0, null },
        { [1, 2, 3], -1, null },
        { [], 1, null },
        { [-1, 1], 2, 0 },                               // součet 0 je platný výsledek, ne null
        // součet se do int nevejde: int okno přeteče do záporných čísel
        { [int.MaxValue, int.MaxValue, 0], 2, 2L * int.MaxValue },
        // nums[i] - nums[i - k] v int: 0 - int.MinValue přeteče zpátky na int.MinValue
        { [int.MinValue, 0, 0], 1, 0 },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void MaxWindowSum(int[] nums, int k, long? want) =>
        Assert.Equal(want, Window.MaxWindowSum(nums, k));

    [Fact]
    public void IsLinear()
    {
        const int n = 200_000;
        var nums = Enumerable.Range(0, n).Select(i => i % 7).ToArray();
        nums[^1] = 1000;                                  // nejlepší okno je to poslední — nesmíš ho přeskočit
        const int k = n / 2;
        long want = 0;
        for (int i = n - k; i < n; i++) want += nums[i];

        var sw = Stopwatch.StartNew();
        var got = Window.MaxWindowSum(nums, k);
        sw.Stop();

        Assert.Equal(want, got);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"trvalo {sw.Elapsed.TotalSeconds:F1} s — přepočítáváš okno od nuly (`Skip(i).Take(k).Sum()`)?");
    }
}
