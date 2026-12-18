// Task 08 — doména objednávek a service. Zadání: README.md.

public sealed record OrderItem(string Sku, int Qty);

public enum OrderStatus
{
    Reserved,
    Cancelled,
}

public sealed record Order(
    Guid Id,
    IReadOnlyList<OrderItem> Items,
    long TotalCents,
    OrderStatus Status,
    DateTimeOffset CreatedAt);

/// <summary>Service o HTTP neví nic: hází doménové výjimky z Errors.cs.</summary>
public sealed class OrdersService(IInventory inventory, TimeProvider time)
{
    readonly IInventory _inventory = inventory; // klidně smaž a používej parametry přímo
    readonly TimeProvider _time = time;

    public Task<Order> PlaceOrderAsync(IReadOnlyList<OrderItem> items, CancellationToken ct = default)
    {
        throw new NotImplementedException("TODO");
    }

    public Order GetOrder(Guid id)
    {
        throw new NotImplementedException("TODO");
    }

    public Task<Order> CancelOrderAsync(Guid id, CancellationToken ct = default)
    {
        throw new NotImplementedException("TODO");
    }
}
