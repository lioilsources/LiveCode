using System.Diagnostics;

public class DrillTests
{
    public static TheoryData<string[], int> Cases => new()
    {
        { ["S..E"], 3 },                                  // rovná čára
        { ["S.#",
           ".##",
           "..E"], 4 },                                   // kolem zdi
        { ["S#E"], -1 },                                  // nedosažitelné
        { ["E#S"], -1 },                                  // S vpravo: krok doprava jde mimo mřížku
        { ["SE"], 1 },                                    // hned vedle
        { ["S",
           ".",
           "E"], 2 },                                     // jeden sloupec: cols = 1
        { ["S.#.....",
           ".##.###.",
           "....#...",
           "###.#.#E",
           ".....#.."], 14 },                             // bludiště
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ShortestPath(string[] grid, int want) => Assert.Equal(want, Grid.ShortestPath(grid));

    [Fact]
    public void BigOpenGrid()
    {
        const int n = 1000;   // 10^6 buněk
        var row = new string('.', n);
        var grid = Enumerable.Repeat(row, n).ToArray();
        grid[0] = "S" + row[1..];
        grid[^1] = row[..^1] + "E";

        var sw = Stopwatch.StartNew();
        var got = Grid.ShortestPath(grid);
        sw.Stop();

        Assert.Equal(2 * (n - 1), got);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(2),
            $"1000×1000 trvalo {sw.Elapsed.TotalSeconds:F1} s — navštívené v listu (`Contains` je O(n))?");
    }

    [Fact]
    public void WallsEverywhereButOneLongCorridor()
    {
        // had přes celou mřížku: cesta má skoro 10^4 kroků, fronta je pořád malá
        const int n = 101;
        var grid = new string[n];
        for (int r = 0; r < n; r++)
        {
            if (r % 2 == 0) grid[r] = new string('.', n);
            else if (r % 4 == 1) grid[r] = new string('#', n - 1) + ".";
            else grid[r] = "." + new string('#', n - 1);
        }
        grid[0] = "S" + grid[0][1..];
        grid[^1] = grid[^1][..^1] + "E";

        // 51 sudých řádků po 100 krocích + 50 přechodů dolů po 2 krocích (přes lichý řádek)
        Assert.Equal(51 * (n - 1) + 2 * 50, Grid.ShortestPath(grid));
    }
}
