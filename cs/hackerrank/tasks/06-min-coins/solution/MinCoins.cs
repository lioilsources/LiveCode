class Result
{
    /// <summary>Vrátí nejmenší počet mincí (neomezená zásoba) na přesnou částku amount,
    /// nebo -1, pokud to nejde.</summary>
    public static int minCoins(List<int> coins, int amount)
    {
        int inf = amount + 1;                 // víc než amount mincí nikdy není potřeba; int.MaxValue + 1 by přeteklo
        var dp = new int[amount + 1];         // dp[x] = min. počet mincí na částku x
        Array.Fill(dp, inf);
        dp[0] = 0;
        for (int x = 1; x <= amount; x++)
            foreach (var c in coins)
                if (c <= x && dp[x - c] + 1 < dp[x])
                    dp[x] = dp[x - c] + 1;
        return dp[amount] == inf ? -1 : dp[amount];
    }
}
