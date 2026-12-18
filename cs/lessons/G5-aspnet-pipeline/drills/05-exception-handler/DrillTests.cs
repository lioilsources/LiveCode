using System.Text.Json.Nodes;

public sealed class DrillTests : IAsyncLifetime
{
    WebApplication _app = null!;
    HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Logging.ClearProviders();
        });
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    static async Task<JsonNode> Problem(HttpResponseMessage res, int status)
    {
        Assert.Equal(status, (int)res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await res.Content.ReadAsStringAsync())!;
        Assert.Equal(status, body["status"]?.GetValue<int>());
        return body;
    }

    [Fact]
    public async Task ExistingItem_Is200()
    {
        var res = await _client.GetAsync("/items/1");
        Assert.Equal(200, (int)res.StatusCode);
        var actual = JsonNode.Parse(await res.Content.ReadAsStringAsync());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"id":1,"name":"apple"}"""), actual), $"přišlo {actual}");
    }

    [Fact]
    public async Task NotFoundException_Is404Problem()
    {
        // Bez UseExceptionHandler by TestServer výjimku vyhodil sem do testu.
        var body = await Problem(await _client.GetAsync("/items/9"), 404);
        Assert.Equal("item 9 not found", body["detail"]?.GetValue<string>());
    }

    [Fact]
    public async Task ConflictException_Is409Problem()
    {
        var body = await Problem(await _client.PostAsync("/items/1", null), 409);
        Assert.Equal("item 1 already exists", body["detail"]?.GetValue<string>());
    }

    [Fact]
    public async Task UnknownException_Is500WithoutDetails()
    {
        var res = await _client.GetAsync("/boom");
        await Problem(res, 500);
        Assert.DoesNotContain("hunter2", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task UnknownRoute_Is404Problem()
    {
        // prázdnou 404 z routingu doplní UseStatusCodePages
        await Problem(await _client.GetAsync("/nope"), 404);
    }
}
