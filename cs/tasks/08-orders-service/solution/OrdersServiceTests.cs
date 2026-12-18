using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;

public class OrdersServiceTests
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);
    static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Ručně psaný fake skladu: žádná mock knihovna, jen třída. Ověřujeme KONCOVÝ STAV skladu,
    /// ne pořadí volání — pořadí rezervací zadání nepředepisuje. Respektuje token jako skutečná DB.
    /// </summary>
    sealed class FakeInventory : IInventory
    {
        readonly Lock _lock = new();
        readonly Dictionary<string, long> _prices = new() { ["A"] = 250, ["B"] = 1000, ["C"] = 99 };
        readonly Dictionary<string, int> _stock = new() { ["A"] = 10, ["B"] = 5, ["C"] = 100 };
        int _calls;

        public int Calls => Volatile.Read(ref _calls);
        public ConcurrentQueue<(string Sku, int Qty)> Released { get; } = new();
        public Func<string, Exception?>? FailReserve { get; set; }
        public Action<string>? BeforeReserve { get; set; }
        public TaskCompletionSource? ReleaseGate { get; set; }

        public int Stock(string sku)
        {
            lock (_lock)
            {
                return _stock[sku];
            }
        }

        public void SetStock(string sku, int qty)
        {
            lock (_lock)
            {
                _stock[sku] = qty;
            }
        }

        public async Task<long> PriceCentsAsync(string sku, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            await Task.Yield(); // jako skutečné I/O: mezi await může běžet jiný request
            ct.ThrowIfCancellationRequested();
            lock (_lock)
            {
                return _prices.TryGetValue(sku, out var price) ? price : throw new UnknownSkuException(sku);
            }
        }

        public async Task ReserveAsync(string sku, int qty, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            await Task.Yield();
            BeforeReserve?.Invoke(sku);
            ct.ThrowIfCancellationRequested();
            if (FailReserve?.Invoke(sku) is { } error)
            {
                throw error;
            }

            lock (_lock)
            {
                if (!_stock.TryGetValue(sku, out var available))
                {
                    throw new UnknownSkuException(sku);
                }

                if (available < qty)
                {
                    throw new OutOfStockException(sku, qty, available);
                }

                _stock[sku] = available - qty;
            }
        }

        public async Task ReleaseAsync(string sku, int qty, CancellationToken ct)
        {
            Interlocked.Increment(ref _calls);
            if (ReleaseGate is { } gate)
            {
                await gate.Task;
            }

            await Task.Yield();
            ct.ThrowIfCancellationRequested(); // zrušený token → nic se nevrátí
            lock (_lock)
            {
                _stock[sku] += qty;
            }

            Released.Enqueue((sku, qty));
        }
    }

    readonly FakeInventory _inventory = new();
    readonly OrdersService _service;

    public OrdersServiceTests() => _service = new OrdersService(_inventory, new FakeTimeProvider(Now));

    static List<OrderItem> Items(params (string Sku, int Qty)[] items) => [.. items.Select(i => new OrderItem(i.Sku, i.Qty))];

    void AssertStock(int a, int b, int c)
    {
        Assert.Equal((a, b, c), (_inventory.Stock("A"), _inventory.Stock("B"), _inventory.Stock("C")));
    }

    // --- PlaceOrderAsync ------------------------------------------------------------------

    [Fact]
    public async Task PlaceOrder_ReservesEveryItem()
    {
        await _service.PlaceOrderAsync(Items(("A", 2), ("B", 1)));

        AssertStock(8, 4, 100);
    }

    [Fact]
    public async Task PlaceOrder_ComputesTheTotalInCents_FromCatalogPrices()
    {
        var order = await _service.PlaceOrderAsync(Items(("A", 2), ("B", 1), ("C", 3)));

        Assert.Equal(2 * 250 + 1000 + 3 * 99, order.TotalCents);
    }

    [Fact]
    public async Task PlaceOrder_SetsIdStatusAndTimeFromTheInjectedClock()
    {
        var first = await _service.PlaceOrderAsync(Items(("A", 1)));
        var second = await _service.PlaceOrderAsync(Items(("A", 1)));

        Assert.Equal(OrderStatus.Reserved, first.Status);
        Assert.Equal(Now, first.CreatedAt);
        Assert.NotEqual(Guid.Empty, first.Id);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(Items(("A", 1)), first.Items);
    }

    [Fact]
    public async Task PlacedOrder_CanBeReadBack()
    {
        var order = await _service.PlaceOrderAsync(Items(("A", 1)));

        Assert.Equal(order, _service.GetOrder(order.Id));
    }

    [Fact]
    public async Task PlacedOrder_KeepsItsOwnCopyOfTheItems()
    {
        var items = Items(("A", 1));
        var order = await _service.PlaceOrderAsync(items);

        items.Add(new OrderItem("B", 5)); // volající si svůj seznam dál mění

        Assert.Single(_service.GetOrder(order.Id).Items);
    }

    [Fact]
    public async Task OutOfStockOnTheThirdItem_ReleasesTheFirstTwo()
    {
        _inventory.SetStock("C", 1);

        var ex = await Assert.ThrowsAsync<OutOfStockException>(() =>
            _service.PlaceOrderAsync(Items(("A", 2), ("B", 3), ("C", 5))));

        Assert.Equal("out_of_stock", ex.Code);
        AssertStock(10, 5, 1); // všechno, nebo nic
    }

    [Fact]
    public async Task UnknownSkuOnALaterItem_ReleasesTheEarlierOnes()
    {
        await Assert.ThrowsAsync<UnknownSkuException>(() =>
            _service.PlaceOrderAsync(Items(("A", 2), ("B", 1), ("NOPE", 1))));

        AssertStock(10, 5, 100);
    }

    [Fact]
    public async Task InfrastructureError_AlsoRollsBack_AndPropagatesUnchanged()
    {
        var boom = new InvalidOperationException("connection reset");
        _inventory.FailReserve = sku => sku == "C" ? boom : null;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.PlaceOrderAsync(Items(("A", 2), ("B", 1), ("C", 1))));

        Assert.Same(boom, ex); // ne zabalená, ne přeložená na doménovou chybu
        AssertStock(10, 5, 100);
    }

    [Fact]
    public async Task CancellationMidOrder_StillReleasesWhatWasReserved()
    {
        // Klient to vzdá ve chvíli, kdy se rezervuje C. A a B už jsou vzaté.
        // Kompenzace s tím samým (už zrušeným) tokenem by na sklad nevrátila nic.
        using var cts = new CancellationTokenSource();
        _inventory.BeforeReserve = sku =>
        {
            if (sku == "C")
            {
                cts.Cancel();
            }
        };

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            _service.PlaceOrderAsync(Items(("A", 2), ("B", 1), ("C", 1)), cts.Token));

        AssertStock(10, 5, 100);
    }

    public static TheoryData<List<OrderItem>> InvalidOrders => new()
    {
        Items(),
        Items(("A", 0)),
        Items(("A", -1)),
        Items(("", 1)),
        Items(("A", 1), ("B", 1), ("A", 2)), // stejné SKU dvakrát
    };

    [Theory]
    [MemberData(nameof(InvalidOrders))]
    public async Task InvalidOrder_IsRejected_BeforeTouchingTheInventory(List<OrderItem> items)
    {
        var ex = await Assert.ThrowsAsync<InvalidOrderException>(() => _service.PlaceOrderAsync(items));

        Assert.Equal("invalid_order", ex.Code);
        Assert.Equal(0, _inventory.Calls);
    }

    [Fact]
    public async Task ConcurrentOrders_CannotBothTakeTheLastPieces()
    {
        _inventory.SetStock("B", 5);

        var results = await Task.WhenAll(
            Capture(() => _service.PlaceOrderAsync(Items(("A", 1), ("B", 3)))),
            Capture(() => _service.PlaceOrderAsync(Items(("A", 1), ("B", 3)))));

        Assert.Single(results, r => r is null); // jedna prošla
        Assert.Single(results, r => r is OutOfStockException); // druhá ne
        AssertStock(9, 2, 100); // a ta neúspěšná vrátila své A
    }

    static async Task<Exception?> Capture(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception e)
        {
            return e;
        }
    }

    // --- GetOrder ------------------------------------------------------------------------

    [Fact]
    public void GetUnknownOrder_ThrowsOrderNotFound()
    {
        var ex = Assert.Throws<OrderNotFoundException>(() => _service.GetOrder(Guid.NewGuid()));

        Assert.Equal("order_not_found", ex.Code);
    }

    // --- CancelOrderAsync ------------------------------------------------------------------

    [Fact]
    public async Task Cancel_ReleasesStock_AndMarksTheOrderCancelled()
    {
        var order = await _service.PlaceOrderAsync(Items(("A", 2), ("B", 1)));

        var cancelled = await _service.CancelOrderAsync(order.Id);

        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
        Assert.Equal(OrderStatus.Cancelled, _service.GetOrder(order.Id).Status);
        Assert.Equal(order.TotalCents, cancelled.TotalCents);
        AssertStock(10, 5, 100);
    }

    [Fact]
    public async Task Cancel_IsIdempotent()
    {
        var order = await _service.PlaceOrderAsync(Items(("A", 2)));
        await _service.CancelOrderAsync(order.Id);

        var again = await _service.CancelOrderAsync(order.Id);

        Assert.Equal(OrderStatus.Cancelled, again.Status);
        AssertStock(10, 5, 100); // ne 12
    }

    [Fact]
    public async Task ConcurrentCancels_ReleaseStockOnlyOnce()
    {
        var order = await _service.PlaceOrderAsync(Items(("A", 2), ("B", 1)));
        _inventory.ReleaseGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Kontrola stavu → await release → přepnutí stavu: druhé zrušení by prošlo kontrolou taky.
        var first = Task.Run(() => _service.CancelOrderAsync(order.Id));
        var second = Task.Run(() => _service.CancelOrderAsync(order.Id));
        await Task.Delay(30);
        _inventory.ReleaseGate.SetResult();
        var results = await Task.WhenAll(first, second).WaitAsync(Guard);

        Assert.All(results, o => Assert.Equal(OrderStatus.Cancelled, o.Status));
        AssertStock(10, 5, 100);
        Assert.Equal(2, _inventory.Released.Count); // A a B, každé jednou
    }

    [Fact]
    public async Task CancelUnknownOrder_ThrowsOrderNotFound()
    {
        await Assert.ThrowsAsync<OrderNotFoundException>(() => _service.CancelOrderAsync(Guid.NewGuid()));
    }
}
