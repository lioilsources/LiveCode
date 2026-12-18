// Task 08 — sklad: async port a in-memory implementace. Připravené, neměň.

/// <summary>Port na sklad (v produkci databáze nebo jiná služba). Každá operace je atomická sama o sobě.</summary>
public interface IInventory
{
    /// <summary>Cena za kus v centech. Neznámé SKU → UnknownSkuException.</summary>
    Task<long> PriceCentsAsync(string sku, CancellationToken ct);

    /// <summary>Atomicky odečte qty. Neznámé SKU → UnknownSkuException, málo kusů → OutOfStockException.</summary>
    Task ReserveAsync(string sku, int qty, CancellationToken ct);

    /// <summary>Vrátí qty zpátky na sklad.</summary>
    Task ReleaseAsync(string sku, int qty, CancellationToken ct);
}

public sealed class InMemoryInventory : IInventory
{
    readonly Dictionary<string, (long PriceCents, int Stock)> _items;
    readonly Lock _lock = new();

    public InMemoryInventory(params (string Sku, long PriceCents, int Stock)[] items)
    {
        _items = items.ToDictionary(i => i.Sku, i => (i.PriceCents, i.Stock));
    }

    /// <summary>Výchozí katalog pro ruční spuštění.</summary>
    public static InMemoryInventory Seeded() => new(("A", 250, 10), ("B", 1000, 5), ("C", 99, 100));

    /// <summary>Kolik kusů je na skladě (pro testy).</summary>
    public int Available(string sku)
    {
        lock (_lock)
        {
            return _items[sku].Stock;
        }
    }

    public Task<long> PriceCentsAsync(string sku, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_lock)
        {
            return _items.TryGetValue(sku, out var item)
                ? Task.FromResult(item.PriceCents)
                : throw new UnknownSkuException(sku);
        }
    }

    public Task ReserveAsync(string sku, int qty, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_lock)
        {
            if (!_items.TryGetValue(sku, out var item))
            {
                throw new UnknownSkuException(sku);
            }

            if (item.Stock < qty)
            {
                throw new OutOfStockException(sku, qty, item.Stock);
            }

            _items[sku] = item with { Stock = item.Stock - qty };
        }

        return Task.CompletedTask;
    }

    public Task ReleaseAsync(string sku, int qty, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        lock (_lock)
        {
            var item = _items[sku];
            _items[sku] = item with { Stock = item.Stock + qty };
        }

        return Task.CompletedTask;
    }
}
