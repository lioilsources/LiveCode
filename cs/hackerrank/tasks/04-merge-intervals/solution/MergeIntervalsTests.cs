using System.Diagnostics;

public class MergeIntervalsTests
{
    private static List<List<int>> L(params int[][] rows) => rows.Select(r => r.ToList()).ToList();

    public static TheoryData<int[][], int[][]> Cases => new()
    {
        { [[1, 3], [8, 10], [2, 6], [15, 18]], [[1, 6], [8, 10], [15, 18]] },    // sample
        { [[1, 3], [3, 5]], [[1, 5]] },                                          // dotýkají se
        { [[1, 10], [2, 3], [4, 5]], [[1, 10]] },                                // vnořené: end se nesmí zmenšit
        { [[5, 6], [1, 2]], [[1, 2], [5, 6]] },                                  // bez překryvu, pozpátku
        { [[1, 1]], [[1, 1]] },
        { [], [] },
        { [[1, 2], [2, 3], [3, 4], [10, 11]], [[1, 4], [10, 11]] },              // řetěz
        { [[-5, -1], [-3, 2], [3, 4]], [[-5, 2], [3, 4]] },                      // záporné
        // comparison `a[0] - b[0]`: 10^9 - (-10^9) = 2·10^9 přeteče int → špatné pořadí
        { [[1_000_000_000, 1_000_000_000], [0, 0], [-1_000_000_000, -1_000_000_000]],
          [[-1_000_000_000, -1_000_000_000], [0, 0], [1_000_000_000, 1_000_000_000]] },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void MergeIntervals(int[][] intervals, int[][] want) =>
        Assert.Equal(L(want), Result.mergeIntervals(L(intervals)));

    [Fact]
    public void DoesNotMutateInput()
    {
        var intervals = L([8, 10], [1, 3], [2, 6]);
        var innerBefore = intervals.ToList();   // stejné vnitřní listy (reference), ve stejném pořadí

        var got = Result.mergeIntervals(intervals);

        Assert.Equal(L([1, 6], [8, 10]), got);
        Assert.True(intervals.SequenceEqual(innerBefore),
            "pořadí vstupu se změnilo — `intervals.Sort(...)` přeháže list volajícího; nejdřív `ToList()`");
        Assert.Equal(L([8, 10], [1, 3], [2, 6]), intervals);
        // `merged.Add(iv)` vloží TENTÝŽ vnitřní List<int> (reference), takže `merged[^1][1] = …` přepíše i vstup
        Assert.DoesNotContain(got, g => intervals.Any(i => ReferenceEquals(i, g)));
    }

    [Fact]
    public void Large()
    {
        const int n = 100_000;
        var disjoint = new List<List<int>>(n);
        var chain = new List<List<int>>(n);
        for (int i = n - 1; i >= 0; i--)
        {
            disjoint.Add([3 * i, 3 * i + 1]);   // pozpátku, nic se nepřekrývá
            chain.Add([i, i + 1]);              // všechno se dotýká → jeden interval
        }

        var sw = Stopwatch.StartNew();
        var gotDisjoint = Result.mergeIntervals(disjoint);
        var gotChain = Result.mergeIntervals(chain);
        sw.Stop();

        Assert.Equal(n, gotDisjoint.Count);
        Assert.Equal([0, 1], gotDisjoint[0]);
        Assert.Equal([3 * (n - 1), 3 * (n - 1) + 1], gotDisjoint[^1]);
        Assert.Equal(L([0, n]), gotChain);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"2× 10^5 intervalů trvalo {sw.Elapsed.TotalSeconds:F1} s — porovnáváš každý s každým?");
    }
}
