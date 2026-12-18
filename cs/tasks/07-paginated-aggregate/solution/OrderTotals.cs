// Task 07 — stránkované REST API + agregace. Vzorové řešení.

using System.Globalization;
using System.Text.RegularExpressions;

/// <summary>Jedna objednávka z API. Připravené, neměň.</summary>
public sealed record Order(int Id, string Customer, string Amount, string Status);

/// <summary>Jedna stránka odpovědi GET orders?page=N. Připravené, neměň.</summary>
public sealed record OrdersPage(int Page, int PerPage, int Total, int TotalPages, List<Order> Data);

public static partial class OrderTotals
{
    // [0-9], ne \d: \d v .NET bere i jiné Unicode číslice ("١٢" je arabsko-indické 12).
    // \z, ne $: $ v .NET projde i před koncovým "\n" ("5\n" by prošlo).
    // Source-generated regex (.NET 7+): zkompiluje se při buildu, žádný runtime parse.
    [GeneratedRegex(@"^(-?)([0-9]+)(?:\.([0-9]{1,2}))?\z")]
    private static partial Regex AmountPattern();

    /// <summary>"10.10" → 1010. Formát: volitelné "-", číslice, volitelně "." a 1–2 číslice. Jinak FormatException.</summary>
    public static long ToCents(string amount)
    {
        var m = AmountPattern().Match(amount);
        if (!m.Success)
        {
            throw new FormatException($"invalid amount: '{amount}'");
        }

        // Žádný double: (long)(19.99 * 100) == 1998. Celá čísla a InvariantCulture
        // (v cs-CZ je desetinná čárka a decimal.Parse("10.10") tam hodí FormatException).
        var whole = long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        var frac = m.Groups[3].Success ? int.Parse(m.Groups[3].Value.PadRight(2, '0'), CultureInfo.InvariantCulture) : 0;
        var cents = checked(whole * 100 + frac);

        // Znaménko až nakonec: "-2.05" = -(2 * 100 + 5), ne -2 * 100 + 5.
        return m.Groups[1].Value == "-" ? -cents : cents;
    }

    /// <summary>Zákazník → součet zaplacených objednávek v centech, přes všechny stránky.</summary>
    public static async Task<Dictionary<string, long>> TotalByCustomerAsync(
        HttpClient client,
        int maxConcurrency,
        CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxConcurrency, 1);

        // První stránka sama: teprve z ní víme totalPages.
        var first = await FetchPage(client, 1, ct);
        var pages = new OrdersPage[Math.Max(first.TotalPages, 1)];
        pages[0] = first;

        // Zbytek souběžně, nejvýš maxConcurrency naráz. Parallel.ForEachAsync = pool
        // z úlohy 02 v knihovně: první chyba zruší token ostatním a vyletí ven.
        await Parallel.ForEachAsync(
            Enumerable.Range(2, Math.Max(first.TotalPages - 1, 0)),
            new ParallelOptions { MaxDegreeOfParallelism = maxConcurrency, CancellationToken = ct },
            async (page, token) => pages[page - 1] = await FetchPage(client, page, token));

        // Sčítání až po stažení všeho: žádný sdílený slovník mezi vlákny, žádný částečný výsledek.
        var totals = new Dictionary<string, long>();
        foreach (var order in pages.SelectMany(p => p.Data).Where(o => o.Status == "paid"))
        {
            totals[order.Customer] = totals.GetValueOrDefault(order.Customer) + ToCents(order.Amount);
        }

        return totals;
    }

    static async Task<OrdersPage> FetchPage(HttpClient client, int page, CancellationToken ct)
    {
        // Relativní cesta BEZ úvodního lomítka: "orders" k BaseAddress "…/v1/" → "…/v1/orders".
        // "/orders" by /v1/ zahodilo.
        using var response = await client.GetAsync($"orders?page={page}", ct);
        // HttpClient na 4xx/5xx NEhází. Bez tohohle by 500 spadla až na parsování těla.
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<OrdersPage>(ct)
            ?? throw new InvalidOperationException($"page {page}: empty body");
    }
}
