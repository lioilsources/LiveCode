// Task 02 — MapWithConcurrency. Zadání: README.md.

public static class Pool
{
    /// <summary>
    /// Zavolá <paramref name="fn"/> pro každou položku, nejvýš <paramref name="limit"/> volání
    /// běží souběžně. Výsledky ve stejném pořadí jako <paramref name="items"/>. První chyba
    /// letí volajícímu tak, jak je, rozběhnutá volání se zruší a nic dalšího už nezačne.
    /// </summary>
    public static Task<TOut[]> MapWithConcurrency<TIn, TOut>(
        IReadOnlyList<TIn> items,
        int limit,
        Func<TIn, CancellationToken, Task<TOut>> fn,
        CancellationToken ct = default)
    {
        throw new NotImplementedException("TODO");
    }
}
