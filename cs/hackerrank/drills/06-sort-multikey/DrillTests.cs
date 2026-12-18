public class DrillTests
{
    private static List<Player> Players(params (string Name, int Score)[] pairs) =>
        pairs.Select(p => new Player(p.Name, p.Score)).ToList();

    [Fact]
    public void Rank()
    {
        var given = Players(("bob", 50), ("alice", 70), ("carol", 50), ("dave", 90), ("abe", 50));
        var want = Players(("dave", 90), ("alice", 70), ("abe", 50), ("bob", 50), ("carol", 50));

        Assert.Equal(want, Ranking.Rank(given));   // record = porovnání hodnotou, prvek po prvku
    }

    [Fact]
    public void RankZeroAndNegativeScores()
    {
        var given = Players(("zed", 0), ("amy", -5), ("bea", 0), ("cid", 3));
        var want = Players(("cid", 3), ("bea", 0), ("zed", 0), ("amy", -5));

        Assert.Equal(want, Ranking.Rank(given));
    }

    [Fact]
    public void NamesCompareOrdinally()
    {
        // ordinálně: velká písmena (65–90) před malými (97–122), "f" (102) před "é" (233).
        // Výchozí comparer (kultura) by dal abe, Zed a é, f.
        var given = Players(("abe", 1), ("Zed", 1), ("é", 0), ("f", 0));
        var want = Players(("Zed", 1), ("abe", 1), ("f", 0), ("é", 0));

        Assert.Equal(want, Ranking.Rank(given));
    }

    [Fact]
    public void ExtremeScoresDoNotOverflowTheComparison()
    {
        // `b.Score - a.Score` tu přeteče: int.MaxValue - (-5) je záporné číslo
        var given = Players(("min", int.MinValue), ("max", int.MaxValue), ("neg", -5), ("zero", 0));
        var want = Players(("max", int.MaxValue), ("zero", 0), ("neg", -5), ("min", int.MinValue));

        Assert.Equal(want, Ranking.Rank(given));
    }

    [Fact]
    public void RankDoesNotMutateInput()
    {
        var given = Players(("b", 1), ("a", 2));

        var got = Ranking.Rank(given);

        Assert.True(given.SequenceEqual(Players(("b", 1), ("a", 2))),
            "vstup se změnil — List<T>.Sort řadí na místě; nejdřív si udělej kopii (`ToList()`)");
        Assert.NotSame(given, got);
    }

    [Fact]
    public void RankEmpty() => Assert.Empty(Ranking.Rank([]));
}
