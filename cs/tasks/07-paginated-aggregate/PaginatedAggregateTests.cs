using System.Collections.Concurrent;
using System.Globalization;
using System.Net;

public class PaginatedAggregateTests
{
    static readonly TimeSpan Guard = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Falešné API v paměti (≈ httptest.Server / MockTransport). Slouží jen GET /v1/orders?page=N,
    /// cokoli jiného je 404. Zapisuje si, které stránky kdo chtěl a kolik requestů běželo naráz.
    /// </summary>
    sealed class FakeApi(IReadOnlyList<Order> orders, int perPage = 3) : HttpMessageHandler
    {
        int _active;
        int _maxActive;
        public ConcurrentQueue<int> Requested { get; } = new();
        public int MaxActive => Volatile.Read(ref _maxActive);
        public TimeSpan Delay { get; init; } = TimeSpan.Zero;
        public Dictionary<int, HttpStatusCode> FailOn { get; init; } = [];
        public int? HangOn { get; init; }
        public Exception? NetworkError { get; init; }
        public int? TotalPagesOverride { get; init; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (NetworkError is not null)
            {
                throw NetworkError;
            }

            var uri = request.RequestUri!;
            var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
            if (request.Method != HttpMethod.Get || uri.AbsolutePath != "/v1/orders" || !int.TryParse(query["page"], out var page))
            {
                return new HttpResponseMessage(HttpStatusCode.NotFound); // např. "/orders" místo "orders"
            }

            Requested.Enqueue(page);
            var now = Interlocked.Increment(ref _active);
            int seen;
            while ((seen = Volatile.Read(ref _maxActive)) < now)
            {
                Interlocked.CompareExchange(ref _maxActive, now, seen);
            }

            try
            {
                if (page == HangOn)
                {
                    await Task.Delay(Timeout.Infinite, ct); // skončí jen zrušením tokenu requestu
                }

                if (Delay > TimeSpan.Zero)
                {
                    await Task.Delay(Delay, ct);
                }

                if (FailOn.TryGetValue(page, out var status))
                {
                    return new HttpResponseMessage(status) { Content = new StringContent("""{"error":"boom"}""") };
                }

                var totalPages = TotalPagesOverride ?? (orders.Count + perPage - 1) / perPage;
                var body = new
                {
                    page,
                    perPage,
                    total = orders.Count,
                    totalPages,
                    data = orders.Skip((page - 1) * perPage).Take(perPage),
                };
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(body) };
            }
            finally
            {
                Interlocked.Decrement(ref _active);
            }
        }
    }

    static HttpClient ClientFor(FakeApi api) => new(api) { BaseAddress = new Uri("http://api.test/v1/") };

    static Order O(int id, string customer, string amount, string status = "paid") => new(id, customer, amount, status);

    // 11 objednávek → 4 stránky po 3.
    static readonly Order[] Eleven =
    [
        O(1, "Acme Corp", "10.10"),
        O(2, "Globex", "5"),
        O(3, "Acme Corp", "0.90"),
        O(4, "Initech", "99.99", "refunded"),
        O(5, "Globex", "1.5"),
        O(6, "Acme Corp", "-2.05"), // dobropis
        O(7, "Umbrella", "7.77", "pending"),
        O(8, "Globex", "0.01"),
        O(9, "Acme Corp", "19.99"),
        O(10, "Initech", "0.29"),
        O(11, "Globex", "100"),
    ];

    // --- ToCents ----------------------------------------------------------------------

    [Theory]
    [InlineData("10.10", 1010)]
    [InlineData("5", 500)]
    [InlineData("1.5", 150)]
    [InlineData("-2.05", -205)]
    [InlineData("-0.5", -50)]
    [InlineData("0.07", 7)]
    [InlineData("19.99", 1999)] // (long)(19.99 * 100) == 1998
    [InlineData("0.29", 29)] // (long)(0.29 * 100) == 28
    [InlineData("123456789.01", 12345678901)]
    public void ToCents_ParsesExactly(string amount, long cents)
    {
        Assert.Equal(cents, OrderTotals.ToCents(amount));
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("1.234")]
    [InlineData("1e3")]
    [InlineData("1,000")] // decimal.Parse s InvariantCulture vezme jako tisíc
    [InlineData(" 5")] // decimal.Parse mezery kolem tiše toleruje
    [InlineData("5\n")] // regex s $ místo \z projde
    [InlineData("+5")]
    [InlineData("1.")]
    [InlineData(".5")]
    [InlineData("--1")]
    [InlineData("١٢")] // arabsko-indické „12": \d v .NET je bere
    public void ToCents_RejectsGarbage_WithFormatException(string amount)
    {
        Assert.Throws<FormatException>(() => OrderTotals.ToCents(amount));
    }

    [Fact]
    public void ToCents_DoesNotDependOnTheCurrentCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("cs-CZ"); // desetinná čárka
            Assert.Equal(1010, OrderTotals.ToCents("10.10"));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    // --- TotalByCustomerAsync ---------------------------------------------------------------

    [Fact]
    public async Task SumsPaidOrdersPerCustomer_AcrossAllPages()
    {
        var api = new FakeApi(Eleven);

        var totals = await OrderTotals.TotalByCustomerAsync(ClientFor(api), 2).WaitAsync(Guard);

        Assert.Equal(new Dictionary<string, long>
        {
            ["Acme Corp"] = 1010 + 90 - 205 + 1999,
            ["Globex"] = 500 + 150 + 1 + 10000,
            ["Initech"] = 29,
        }, totals);
    }

    [Fact]
    public async Task EveryPageIsFetchedExactlyOnce_StartingWithPageOne()
    {
        var api = new FakeApi(Eleven);

        await OrderTotals.TotalByCustomerAsync(ClientFor(api), 3).WaitAsync(Guard);

        Assert.Equal(1, api.Requested.First()); // z první stránky se teprve dozvíš totalPages
        Assert.Equal([1, 2, 3, 4], api.Requested.Order());
    }

    [Fact]
    public async Task CustomerWithoutAPaidOrder_IsNotInTheResult()
    {
        var api = new FakeApi([O(1, "Umbrella", "7.77", "pending"), O(2, "Hooli", "1", "refunded")]);

        var totals = await OrderTotals.TotalByCustomerAsync(ClientFor(api), 2).WaitAsync(Guard);

        Assert.Empty(totals);
    }

    [Fact]
    public async Task SinglePage_MeansSingleRequest()
    {
        var api = new FakeApi([O(1, "Acme Corp", "1")]);

        var totals = await OrderTotals.TotalByCustomerAsync(ClientFor(api), 4).WaitAsync(Guard);

        Assert.Equal([1], api.Requested);
        Assert.Equal(100, totals["Acme Corp"]);
    }

    [Fact]
    public async Task TotalPagesZero_ReturnsEmpty_AfterOneRequest()
    {
        var api = new FakeApi([]);

        var totals = await OrderTotals.TotalByCustomerAsync(ClientFor(api), 4).WaitAsync(Guard);

        Assert.Empty(totals);
        Assert.Equal([1], api.Requested);
    }

    [Fact]
    public async Task FetchesTheRestConcurrently_UpToTheLimit()
    {
        // 30 objednávek po 3 = 10 stránek. Po první stránce zbývá 9 → s limitem 3 běží 3 naráz.
        var orders = Enumerable.Range(1, 30).Select(i => O(i, $"C{i % 4}", "1")).ToArray();
        var api = new FakeApi(orders) { Delay = TimeSpan.FromMilliseconds(20) };

        var totals = await OrderTotals.TotalByCustomerAsync(ClientFor(api), 3).WaitAsync(Guard);

        Assert.Equal(3000, totals.Values.Sum());
        Assert.Equal(10, api.Requested.Count);
        Assert.Equal(3, api.MaxActive); // ne víc (WhenAll na všechno), ne míň (sekvenčně)
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task MaxConcurrencyBelowOne_Throws(int maxConcurrency)
    {
        var api = new FakeApi(Eleven);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => OrderTotals.TotalByCustomerAsync(ClientFor(api), maxConcurrency));
        Assert.Empty(api.Requested);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task ErrorStatusOnALaterPage_FailsTheWholeCall(HttpStatusCode status)
    {
        // HttpClient na 4xx/5xx sám nehází: bez EnsureSuccessStatusCode by tělo {"error":"boom"}
        // prošlo jako prázdná stránka a vrátil by se tichý částečný součet.
        var api = new FakeApi(Eleven) { FailOn = { [3] = status } };

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() =>
            OrderTotals.TotalByCustomerAsync(ClientFor(api), 1).WaitAsync(Guard));

        Assert.Equal(status, ex.StatusCode);
    }

    [Fact]
    public async Task ErrorStatusOnTheFirstPage_FailsBeforeAnythingElse()
    {
        var api = new FakeApi(Eleven) { FailOn = { [1] = HttpStatusCode.ServiceUnavailable } };

        await Assert.ThrowsAsync<HttpRequestException>(() => OrderTotals.TotalByCustomerAsync(ClientFor(api), 2).WaitAsync(Guard));

        Assert.Equal([1], api.Requested);
    }

    [Fact]
    public async Task NetworkError_Propagates()
    {
        var api = new FakeApi(Eleven) { NetworkError = new HttpRequestException("connection refused") };

        var ex = await Assert.ThrowsAsync<HttpRequestException>(() => OrderTotals.TotalByCustomerAsync(ClientFor(api), 2).WaitAsync(Guard));

        Assert.Equal("connection refused", ex.Message);
    }

    [Fact]
    public async Task UsesTheBaseAddressPath()
    {
        // BaseAddress je "http://api.test/v1/". "/orders" by /v1/ zahodilo → 404 → HttpRequestException.
        var api = new FakeApi(Eleven);

        await OrderTotals.TotalByCustomerAsync(ClientFor(api), 2).WaitAsync(Guard);

        Assert.Equal(4, api.Requested.Count);
    }

    [Fact]
    public async Task Cancellation_ReachesTheRequestsInFlight()
    {
        // Stránka 2 visí, dokud se nezruší token requestu. Kdo ct nepředá do GetAsync, nikdy neskončí.
        var api = new FakeApi(Eleven) { HangOn = 2 };
        using var cts = new CancellationTokenSource();

        var run = OrderTotals.TotalByCustomerAsync(ClientFor(api), 2, cts.Token);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!api.Requested.Contains(2) && sw.Elapsed < Guard)
        {
            await Task.Delay(1);
        }

        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Guard));
    }
}
