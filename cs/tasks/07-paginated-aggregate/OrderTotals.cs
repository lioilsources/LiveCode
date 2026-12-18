// Task 07 — stránkované REST API + agregace. Zadání: README.md.

/// <summary>Jedna objednávka z API. Připravené, neměň.</summary>
public sealed record Order(int Id, string Customer, string Amount, string Status);

/// <summary>Jedna stránka odpovědi GET orders?page=N. Připravené, neměň.</summary>
public sealed record OrdersPage(int Page, int PerPage, int Total, int TotalPages, List<Order> Data);

public static class OrderTotals
{
    /// <summary>"10.10" → 1010. Formát: volitelné "-", číslice, volitelně "." a 1–2 číslice. Jinak FormatException.</summary>
    public static long ToCents(string amount)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>Zákazník → součet zaplacených objednávek v centech, přes všechny stránky.</summary>
    public static Task<Dictionary<string, long>> TotalByCustomerAsync(
        HttpClient client,
        int maxConcurrency,
        CancellationToken ct = default)
    {
        throw new NotImplementedException("TODO");
    }
}
