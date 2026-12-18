using System.Diagnostics;

public class DrillTests
{
    public static TheoryData<int[], int, (int, int)?> Cases => new()
    {
        { [1, 2, 4, 7, 11], 9, (1, 3) },                 // pár uprostřed
        { [1, 2, 4, 7, 11], 12, (0, 4) },                // krajní pár
        { [1, 2, 4, 7, 11], 100, null },                 // žádný pár
        { [-5, -1, 0, 3, 8], 2, (1, 3) },                // záporná čísla
        { [3, 3], 6, (0, 1) },                           // dva stejné prvky
        { [3], 6, null },                                // prvek se nespáruje sám se sebou
        { [], 0, null },                                 // prázdné
        // int.MaxValue + 1 přeteče na int.MinValue → „součet je malý" → i++ a pár (0, 1) se mine
        { [1, int.MaxValue - 1, int.MaxValue], int.MaxValue, (0, 1) },
        // totéž dolů: int.MinValue + (-1) přeteče na int.MaxValue
        { [int.MinValue, int.MinValue + 1, -1], int.MinValue, (1, 2) },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void PairWithSum(int[] nums, int target, (int, int)? want) =>
        Assert.Equal(want, TwoPointers.PairWithSum(nums, target));

    [Fact]
    public void IsLinear()
    {
        const int n = 100_000;
        var nums = Enumerable.Range(0, n).Select(i => 2 * i).ToArray();   // sudá čísla → lichý target nemá řešení
        const int target = 2 * n + 1;                                     // uprostřed rozsahu: nepomůže ani break

        var sw = Stopwatch.StartNew();
        var got = TwoPointers.PairWithSum(nums, target);
        sw.Stop();

        Assert.Null(got);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"trvalo {sw.Elapsed.TotalSeconds:F1} s — to není O(n) (dva vnořené cykly? `IndexOf` v cyklu?)");
    }
}
