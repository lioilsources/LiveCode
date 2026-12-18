// Exercise G2 — statistiky nad objednávkami. Zadání: README.md

public enum Status { Open, Paid, Cancelled }

public sealed record Order(string Id, string CustomerId, int Total, Status Status = Status.Open) : IHasId;

public sealed record CustomerRevenue(string CustomerId, int Revenue);

public static class Stats
{
    public static List<CustomerRevenue> TopCustomers(IEnumerable<Order> orders, int k) =>
        throw new NotImplementedException("TODO");

    public static Dictionary<Status, int> StatusCounts(IEnumerable<Order> orders) =>
        throw new NotImplementedException("TODO");
}
