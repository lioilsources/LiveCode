using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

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

    Task<HttpResponseMessage> Get(string url, string? requestId = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (requestId is not null) request.Headers.Add("X-Request-Id", requestId);
        return _client.SendAsync(request);
    }

    static string? Header(HttpResponseMessage res, string name) =>
        res.Headers.TryGetValues(name, out var values) ? values.Single() : null;

    [Fact]
    public async Task IncomingRequestId_IsEchoed()
    {
        var res = await Get("/ping", "abc-123");
        Assert.Equal(200, (int)res.StatusCode);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"pong":true}"""), JsonNode.Parse(await res.Content.ReadAsStringAsync())));
        Assert.Equal("abc-123", Header(res, "X-Request-Id"));
    }

    [Fact]
    public async Task MissingRequestId_IsGenerated()
    {
        var res = await Get("/ping");
        var id = Header(res, "X-Request-Id");
        Assert.NotNull(id);
        Assert.Matches(new Regex("^[0-9a-f-]{32,36}$"), id);
    }

    [Fact]
    public async Task TwoRequests_GetTwoDifferentIds()
    {
        var first = Header(await Get("/ping"), "X-Request-Id");
        var second = Header(await Get("/ping"), "X-Request-Id");
        Assert.NotEqual(first, second); // id se generuje pro každý request, ne jednou při Build
    }

    [Fact]
    public async Task Handler_ReadsIdFromItems()
    {
        var res = await Get("/whoami", "xyz");
        Assert.Equal(200, (int)res.StatusCode);
        Assert.Equal("xyz", JsonNode.Parse(await res.Content.ReadAsStringAsync())!["requestId"]!.GetValue<string>());
    }

    [Fact]
    public async Task MiddlewareRuns_EvenWhenNoRouteMatches()
    {
        var res = await Get("/nope", "abc-404");
        Assert.Equal(404, (int)res.StatusCode);
        Assert.Equal("abc-404", Header(res, "X-Request-Id"));
    }

    [Fact]
    public async Task UnhandledException_BecomesJson500()
    {
        // Bez middleware na chyby by TestServer výjimku vyhodil sem do testu.
        var res = await Get("/boom", "abc-500");
        Assert.Equal(500, (int)res.StatusCode);
        Assert.Equal("application/json", res.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await res.Content.ReadAsStringAsync());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"error":"internal","requestId":"abc-500"}"""), body), $"tělo: {body}");
    }

    [Fact]
    public async Task ErrorResponse_StillCarriesRequestIdHeader()
    {
        var res = await Get("/boom", "abc-500");
        Assert.Equal(500, (int)res.StatusCode);
        Assert.True(Header(res, "X-Request-Id") == "abc-500",
            "500 bez X-Request-Id: hlavička nastavená přímo před next zmizí při Response.Clear() " +
            "(nebo je request-id middleware vnitřní) → nastav ji v OnStarting a registruj ho první");
    }
}
