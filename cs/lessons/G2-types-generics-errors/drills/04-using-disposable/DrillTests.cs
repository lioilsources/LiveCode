public class DrillTests
{
    [Fact]
    public void Transaction_CommitThenDispose()
    {
        var log = new List<string>();
        using (var tx = new Transaction(log))
        {
            Assert.Equal(["begin"], log);
            tx.Commit();
        }
        Assert.Equal(["begin", "commit", "close"], log);
    }

    [Fact]
    public void Transaction_DisposeWithoutCommit_RollsBack()
    {
        var log = new List<string>();
        using (new Transaction(log))
        {
        }
        Assert.Equal(["begin", "rollback", "close"], log);
    }

    [Fact]
    public void Transaction_DisposeTwice_IsNoOp()
    {
        var log = new List<string>();
        var tx = new Transaction(log);
        tx.Dispose();
        tx.Dispose();
        Assert.Equal(["begin", "rollback", "close"], log);
    }

    [Fact]
    public void Transaction_CommitTwiceOrAfterDispose_Throws()
    {
        var log = new List<string>();
        var tx = new Transaction(log);
        tx.Commit();
        Assert.Throws<InvalidOperationException>(tx.Commit);

        var disposed = new Transaction(log);
        disposed.Dispose();
        Assert.Throws<InvalidOperationException>(disposed.Commit);
    }

    [Fact]
    public void Transfer_Success()
    {
        var log = new List<string>();
        Db.Transfer(log, 5);
        Assert.Equal(["begin", "transfer 5", "commit", "close"], log);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Transfer_Invalid_RollsBackAndCloses(int amount)
    {
        var log = new List<string>();
        Assert.Throws<ArgumentOutOfRangeException>(() => Db.Transfer(log, amount));
        // bez `using` by po výjimce nezazněl ani rollback, ani close
        Assert.Equal(["begin", "rollback", "close"], log);
    }

    [Fact]
    public async Task Lease_ReleasesOnce()
    {
        var log = new List<string>();
        var lease = new Lease(log, "x");
        await lease.DisposeAsync();
        await lease.DisposeAsync();
        Assert.Equal(["acquire x", "release x"], log);
    }

    [Fact]
    public async Task WithLeases_ReleasesInReverseOrder()
    {
        var log = new List<string>();
        await Db.WithLeasesAsync(log, async () =>
        {
            await Task.Yield();
            log.Add("work");
        });
        Assert.Equal(["acquire a", "acquire b", "work", "release b", "release a"], log);
    }

    [Fact]
    public async Task WithLeases_ReleasesEvenWhenWorkThrows()
    {
        var log = new List<string>();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Db.WithLeasesAsync(log, () => throw new InvalidOperationException("boom")));
        Assert.Equal("boom", e.Message);
        Assert.Equal(["acquire a", "acquire b", "release b", "release a"], log);
    }
}
