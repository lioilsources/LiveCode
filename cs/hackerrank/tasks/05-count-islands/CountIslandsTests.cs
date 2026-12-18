using System.Diagnostics;

public class CountIslandsTests
{
    [Theory]
    [InlineData(new[] { "11000", "11000", "00100", "00011" }, 3)]   // sample
    [InlineData(new[] { "111", "111" }, 1)]                         // jeden velký ostrov
    [InlineData(new[] { "000", "000" }, 0)]                         // jen voda
    [InlineData(new[] { "10", "01" }, 2)]                           // diagonála nespojuje
    [InlineData(new string[0], 0)]                                  // prázdná mřížka: grid[0] by hodilo výjimku
    [InlineData(new[] { "" }, 0)]                                   // nula sloupců
    [InlineData(new[] { "1011101" }, 3)]                            // jeden řádek
    [InlineData(new[] { "1", "0", "1" }, 2)]                        // jeden sloupec
    [InlineData(new[] { "111", "101", "111" }, 1)]                  // prstenec
    [InlineData(new[] { "101", "101" }, 2)]                         // levý a pravý okraj se nespojují
    public void CountIslands(string[] grid, int want) =>
        Assert.Equal(want, Result.countIslands([.. grid]));

    [Fact]
    public void DoesNotMutateInput()
    {
        var grid = new List<string> { "110", "011" };
        Result.countIslands(grid);
        Assert.Equal(["110", "011"], grid);   // „přepiš '1' na '0'" přes nové stringy by vstup změnilo
    }

    [Fact]
    public void Large()
    {
        const int n = 1000;
        // šachovnice → n²/2 ostrovů o jedné buňce; plná mřížka → 1 ostrov o 10^6 buňkách
        var board = new List<string>(n);
        for (int r = 0; r < n; r++)
            board.Add(string.Create(n, r, (span, row) =>
            {
                for (int c = 0; c < span.Length; c++) span[c] = (row + c) % 2 == 0 ? '1' : '0';
            }));
        var full = Enumerable.Repeat(new string('1', n), n).ToList();

        var sw = Stopwatch.StartNew();
        var gotBoard = Result.countIslands(board);
        var gotFull = Result.countIslands(full);   // rekurzivní DFS tady shodí celý test host na „Stack overflow."
        sw.Stop();

        Assert.Equal(n * n / 2, gotBoard);
        Assert.Equal(1, gotFull);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"2× 1000×1000 trvalo {sw.Elapsed.TotalSeconds:F1} s — navštívené v listu (`Contains` je O(n))?");
    }
}
