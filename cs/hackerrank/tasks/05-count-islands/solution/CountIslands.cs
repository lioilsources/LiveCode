class Result
{
    /// <summary>Vrátí počet ostrovů ('1') v mřížce, sousedství 4směrné.
    /// grid je list řádků; každý řádek je string ze znaků '0' a '1'.</summary>
    public static int countIslands(List<string> grid)
    {
        if (grid.Count == 0 || grid[0].Length == 0) return 0;
        int rows = grid.Count, cols = grid[0].Length;
        var seen = new bool[rows, cols];          // string je neměnný → vlastní tabulka navštívených
        var queue = new Queue<(int R, int C)>();
        (int, int)[] dirs = [(-1, 0), (1, 0), (0, -1), (0, 1)];
        int count = 0;

        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                if (grid[r][c] != '1' || seen[r, c]) continue;
                count++;
                seen[r, c] = true;                // označ při vložení do fronty, ne až při vyjmutí
                queue.Enqueue((r, c));
                while (queue.Count > 0)           // BFS, žádná rekurze: plná mřížka 1000×1000 je 10^6 zanoření
                {
                    var (cr, cc) = queue.Dequeue();
                    foreach (var (dr, dc) in dirs)
                    {
                        int nr = cr + dr, nc = cc + dc;
                        if (nr < 0 || nr >= rows || nc < 0 || nc >= cols) continue;   // hranice PRVNÍ
                        if (grid[nr][nc] != '1' || seen[nr, nc]) continue;
                        seen[nr, nc] = true;
                        queue.Enqueue((nr, nc));
                    }
                }
            }
        return count;
    }
}
