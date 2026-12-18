using System.Diagnostics;

public class DrillTests
{
    [Theory]
    [InlineData("", true)]
    [InlineData("()", true)]
    [InlineData("([]{})", true)]
    [InlineData("{[()()]}", true)]
    [InlineData("([)]", false)]
    [InlineData("((", false)]      // na konci musí být stack prázdný
    [InlineData(")", false)]       // Pop() na prázdném stacku hodí InvalidOperationException
    [InlineData("())", false)]
    [InlineData("{", false)]
    [InlineData("[]]", false)]
    [InlineData("(]", false)]      // správný typ závorky, ne jen počet
    public void Balanced(string s, bool want) => Assert.Equal(want, Brackets.Balanced(s));

    [Fact]
    public void DeepNestingIsLinear()
    {
        const int depth = 50_000;
        var opened = new string('(', depth) + new string('[', depth);
        var good = opened + new string(']', depth) + new string(')', depth);
        var bad = opened + new string(']', depth) + new string(')', depth - 1);

        var sw = Stopwatch.StartNew();
        var gotGood = Brackets.Balanced(good);
        var gotBad = Brackets.Balanced(bad);
        sw.Stop();

        Assert.True(gotGood);
        Assert.False(gotBad);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"hloubka 10^5 trvala {sw.Elapsed.TotalSeconds:F1} s — `s.Replace(\"()\", \"\")` v cyklu je O(n²)");
    }
}
