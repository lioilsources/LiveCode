from typing import List


def min_coins(coins: List[int], amount: int) -> int:
    """Vrátí nejmenší počet mincí (neomezená zásoba) na přesnou částku amount,
    nebo -1, pokud to nejde."""
    inf = amount + 1  # víc než amount mincí nikdy není potřeba → bezpečné „nekonečno" v int
    dp = [0] + [inf] * amount  # dp[x] = min. počet mincí na částku x
    for x in range(1, amount + 1):
        for c in coins:
            if c <= x and dp[x - c] + 1 < dp[x]:
                dp[x] = dp[x - c] + 1
    return dp[amount] if dp[amount] != inf else -1
