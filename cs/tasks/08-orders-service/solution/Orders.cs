// Task 08 — doména objednávek a service. Vzorové řešení.

using System.Collections.Concurrent;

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
    // Singleton, souběžné requesty → thread-safe slovník. Hodnoty jsou immutable recordy,
    // změna stavu = výměna celého záznamu (TryUpdate).
    readonly ConcurrentDictionary<Guid, Order> _orders = new();

    public async Task<Order> PlaceOrderAsync(IReadOnlyList<OrderItem> items, CancellationToken ct = default)
    {
        // Doménová validace PŘED prvním sáhnutím na sklad. HTTP vrstva validuje tvar,
        // ale service se volá i odjinud (fronta, CLI, test) a na ni spoléhat nesmí.
        Validate(items);

        var reserved = new List<OrderItem>();
        long totalCents = 0;
        try
        {
            foreach (var item in items)
            {
                var price = await inventory.PriceCentsAsync(item.Sku, ct);
                await inventory.ReserveAsync(item.Sku, item.Qty, ct);
                reserved.Add(item); // až po úspěchu: vracet se smí jen to, co se opravdu vzalo
                totalCents += price * item.Qty;
            }
        }
        catch
        {
            // Kompenzace při JAKÉKOLI chybě (OutOfStock, UnknownSku, spadlé spojení, zrušení).
            // 🧨 CancellationToken.None: s původním (zrušeným) ct by se release vůbec neprovedl.
            foreach (var item in reserved)
            {
                await inventory.ReleaseAsync(item.Sku, item.Qty, CancellationToken.None);
            }

            throw; // původní výjimka beze změny
        }

        // [.. items] = vlastní kopie; volající může svůj seznam dál měnit.
        var order = new Order(Guid.NewGuid(), [.. items], totalCents, OrderStatus.Reserved, time.GetUtcNow());
        _orders[order.Id] = order;
        return order;
    }

    public Order GetOrder(Guid id) =>
        _orders.TryGetValue(id, out var order) ? order : throw new OrderNotFoundException(id);

    public async Task<Order> CancelOrderAsync(Guid id, CancellationToken ct = default)
    {
        // Token platí jen do přepnutí stavu; potom už rozjeté vracení nepřerušujeme.
        ct.ThrowIfCancellationRequested();
        var order = GetOrder(id);
        if (order.Status == OrderStatus.Cancelled)
        {
            return order; // idempotentní: druhé zrušení nic nevrací na sklad
        }

        var cancelled = order with { Status = OrderStatus.Cancelled };
        // TryUpdate = compare-and-swap: vyhraje jen jedno ze dvou souběžných zrušení.
        // Stav se přepne DŘÍV než první await; kontrola → await release → přepnutí by
        // pustilo druhé zrušení dovnitř a zásoby by se vrátily dvakrát.
        if (!_orders.TryUpdate(id, cancelled, order))
        {
            return GetOrder(id);
        }

        foreach (var item in order.Items)
        {
            // Rozjeté vracení nedělíme v půlce kvůli zrušenému requestu: objednávka už je zrušená.
            await inventory.ReleaseAsync(item.Sku, item.Qty, CancellationToken.None);
        }

        return cancelled;
    }

    static void Validate(IReadOnlyList<OrderItem> items)
    {
        if (items is null || items.Count == 0)
        {
            throw new InvalidOrderException("order must have at least one item");
        }

        if (items.FirstOrDefault(i => string.IsNullOrWhiteSpace(i.Sku) || i.Qty < 1) is { } bad)
        {
            throw new InvalidOrderException($"invalid item '{bad.Sku}' x {bad.Qty}");
        }

        if (items.GroupBy(i => i.Sku).FirstOrDefault(g => g.Count() > 1) is { } dup)
        {
            throw new InvalidOrderException($"sku '{dup.Key}' is listed more than once");
        }
    }
}
