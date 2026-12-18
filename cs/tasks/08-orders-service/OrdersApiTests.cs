using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;

public class OrdersApiTests : IAsyncLifetime
{
    static readonly DateTimeOffset Now = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    // Skutečný InMemoryInventory, podstrčený přes DI místo výchozího katalogu.
    readonly InMemoryInventory _inventory = new(("A", 250, 10), ("B", 1000, 5));
    WebApplication _app = null!;
    HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = await StartApp(_inventory);
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    static async Task<WebApplication> StartApp(IInventory inventory)
    {
        var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Logging.ClearProviders();
            b.Services.AddSingleton(inventory);
            b.Services.AddSingleton<TimeProvider>(new FakeTimeProvider(Now));
        });
        await app.StartAsync();
        return app;
    }

    static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    static async Task<JsonElement> Body(HttpResponseMessage res) =>
        JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;

    Task<HttpResponseMessage> Place(string json) => _client.PostAsync("/orders", Json(json));

    async Task<string> PlaceOk(string json)
    {
        var res = await Place(json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await Body(res)).GetProperty("id").GetString()!;
    }

    static async Task AssertDomainError(HttpResponseMessage res, HttpStatusCode status, string code)
    {
        Assert.Equal(status, res.StatusCode);
        var error = (await Body(res)).GetProperty("error");
        Assert.Equal(code, error.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(error.GetProperty("message").GetString()));
    }

    // --- POST /orders ----------------------------------------------------------------------

    [Fact]
    public async Task PlaceOrder_Returns201_AndReservesStock()
    {
        var res = await Place("""{"items":[{"sku":"A","qty":2},{"sku":"B","qty":1}]}""");

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var order = await Body(res);
        var id = order.GetProperty("id").GetString();
        Assert.Equal($"/orders/{id}", res.Headers.Location?.OriginalString);
        Assert.Equal(2 * 250 + 1000, order.GetProperty("totalCents").GetInt64());
        Assert.Equal("reserved", order.GetProperty("status").GetString()); // enum jako string, ne 0
        Assert.Equal(Now, order.GetProperty("createdAt").GetDateTimeOffset());
        var items = order.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(2, items.Length);
        Assert.Equal("A", items[0].GetProperty("sku").GetString());
        Assert.Equal(2, items[0].GetProperty("qty").GetInt32());
        Assert.Equal((8, 4), (_inventory.Available("A"), _inventory.Available("B")));
    }

    [Fact]
    public async Task OutOfStock_Is409_AndNothingStaysReserved()
    {
        var res = await Place("""{"items":[{"sku":"A","qty":2},{"sku":"B","qty":6}]}""");

        await AssertDomainError(res, HttpStatusCode.Conflict, "out_of_stock");
        Assert.Equal((10, 5), (_inventory.Available("A"), _inventory.Available("B")));
    }

    [Fact]
    public async Task UnknownSku_Is422_AndNothingStaysReserved()
    {
        var res = await Place("""{"items":[{"sku":"A","qty":2},{"sku":"NOPE","qty":1}]}""");

        await AssertDomainError(res, HttpStatusCode.UnprocessableEntity, "unknown_sku");
        Assert.Equal(10, _inventory.Available("A"));
    }

    [Fact]
    public async Task DuplicateSku_IsADomainRule_422()
    {
        // Tvar je v pořádku (validace projde), pravidlo hlídá service.
        var res = await Place("""{"items":[{"sku":"A","qty":1},{"sku":"A","qty":2}]}""");

        await AssertDomainError(res, HttpStatusCode.UnprocessableEntity, "invalid_order");
        Assert.Equal(10, _inventory.Available("A"));
    }

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"items":[]}""")]
    [InlineData("""{"items":[{"qty":1}]}""")]
    [InlineData("""{"items":[{"sku":"","qty":1}]}""")]
    [InlineData("""{"items":[{"sku":"A","qty":0}]}""")]
    [InlineData("""{"items":[{"sku":"A","qty":"2"}]}""")] // web defaulty by "2" vzaly jako 2
    [InlineData("""{"items":[{"sku":"A","qty":true}]}""")]
    [InlineData("""{"items":[{"sku":"A","qty":1.5}]}""")]
    [InlineData("not json")]
    public async Task RequestValidation_Is400_AndTouchesNothing(string json)
    {
        var res = await Place(json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(10, _inventory.Available("A"));
    }

    [Fact]
    public async Task ValidationError_IsProblemDetails_WithNestedFieldNames()
    {
        var res = await Place("""{"items":[{"sku":"A","qty":0}]}""");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        Assert.True((await Body(res)).GetProperty("errors").TryGetProperty("Items[0].Qty", out _));
    }

    // --- GET /orders/{id} --------------------------------------------------------------------

    [Fact]
    public async Task GetOrder_ReturnsWhatWasCreated()
    {
        var created = await Body(await Place("""{"items":[{"sku":"A","qty":1}]}"""));

        var res = await _client.GetAsync($"/orders/{created.GetProperty("id").GetString()}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(created.GetRawText(), (await Body(res)).GetRawText());
    }

    [Fact]
    public async Task GetUnknownOrder_Is404_InTheSameErrorShape()
    {
        await AssertDomainError(await _client.GetAsync($"/orders/{Guid.NewGuid()}"), HttpStatusCode.NotFound, "order_not_found");
    }

    // --- POST /orders/{id}/cancel ----------------------------------------------------------------

    [Fact]
    public async Task Cancel_ReturnsStock_AndASecondCancelChangesNothing()
    {
        var id = await PlaceOk("""{"items":[{"sku":"A","qty":3}]}""");

        var first = await _client.PostAsync($"/orders/{id}/cancel", null);
        var second = await _client.PostAsync($"/orders/{id}/cancel", null);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("cancelled", (await Body(first)).GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal("cancelled", (await Body(second)).GetProperty("status").GetString());
        Assert.Equal(10, _inventory.Available("A"));
    }

    [Fact]
    public async Task CancelUnknownOrder_Is404()
    {
        await AssertDomainError(await _client.PostAsync($"/orders/{Guid.NewGuid()}/cancel", null), HttpStatusCode.NotFound, "order_not_found");
    }

    // --- co doménová chyba NENÍ ---------------------------------------------------------------------

    [Fact]
    public async Task UnknownRoute_KeepsTheFrameworkDefault()
    {
        var res = await _client.GetAsync("/nope");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.DoesNotContain("\"error\"", await res.Content.ReadAsStringAsync());
    }

    sealed class BrokenInventory : IInventory
    {
        public Task<long> PriceCentsAsync(string sku, CancellationToken ct) => throw new InvalidOperationException("db down");
        public Task ReserveAsync(string sku, int qty, CancellationToken ct) => throw new InvalidOperationException("db down");
        public Task ReleaseAsync(string sku, int qty, CancellationToken ct) => Task.CompletedTask;
    }

    [Fact]
    public async Task InfrastructureFailure_Is500_NotADomainError()
    {
        await using var app = await StartApp(new BrokenInventory());

        var res = await app.GetTestClient().PostAsync("/orders", Json("""{"items":[{"sku":"A","qty":1}]}"""));

        // Handler jen na DomainException: bug a výpadek zůstávají 500, ne 4xx s hezkou hláškou.
        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("\"error\"", await res.Content.ReadAsStringAsync());
    }
}
