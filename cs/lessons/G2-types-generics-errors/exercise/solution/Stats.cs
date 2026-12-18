// Exercise G2 — statistiky nad objednávkami (vzorové řešení). Zadání: ../README.md

public enum Status { Open, Paid, Cancelled }

public sealed record Order(string Id, string CustomerId, int Total, Status Status = Status.Open) : IHasId;

public sealed record CustomerRevenue(string CustomerId, int Revenue);

public static class Stats
{
    public static List<CustomerRevenue> TopCustomers(IEnumerable<Order> orders, int k)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(k);
        return orders                                       // jediný průchod: GroupBy vstup projde jednou
            .Where(o => o.Status == Status.Paid)
            .GroupBy(o => o.CustomerId)
            .Select(g => new CustomerRevenue(g.Key, g.Sum(o => o.Total)))
            .OrderByDescending(c => c.Revenue)
            .ThenBy(c => c.CustomerId, StringComparer.Ordinal)
            .Take(k)
            .ToList();
    }

    public static Dictionary<Status, int> StatusCounts(IEnumerable<Order> orders)
    {
        var counts = Enum.GetValues<Status>().ToDictionary(s => s, _ => 0);   // klíče v pořadí definice enumu
        foreach (var order in orders)
        {
            if (!Enum.IsDefined(order.Status))
                throw new ArgumentOutOfRangeException(nameof(orders), order.Status, $"order {order.Id} has unknown status");
            counts[order.Status]++;
        }
        return counts;
    }
}
