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

    Task<HttpResponseMessage> Get(string url, string? tenant = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (tenant is not null) request.Headers.Add("X-Tenant", tenant);
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task Items_AreWrappedInEnvelope_AndSeeTheTenant()
    {
        var res = await Get("/api/items", "acme");
        Assert.Equal(200, (int)res.StatusCode);
        var actual = JsonNode.Parse(await res.Content.ReadAsStringAsync());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse("""{"data":["acme:apple","acme:pear"]}"""), actual), $"přišlo {actual}");
    }

    [Fact]
    public async Task IResult_PassesThroughUnchanged()
    {
        var res = await Get("/api/missing", "acme");
        Assert.True((int)res.StatusCode == 404,
            $"{(int)res.StatusCode}: obálka zabalila i IResult → NotFound se serializoval jako data se statusem 200");
        Assert.Equal("", await res.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task MissingTenant_Is400Problem(string? tenant)
    {
        var res = await Get("/api/items", tenant);
        Assert.Equal(400, (int)res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var body = JsonNode.Parse(await res.Content.ReadAsStringAsync())!;
        Assert.Equal("missing X-Tenant header", body["title"]?.GetValue<string>());
        Assert.Null(body["data"]); // ProblemDetails je IResult → obálka ho nebalí
    }

    [Fact]
    public async Task MissingTenant_StopsBeforeTheHandler()
    {
        // NotFound by se vrátil jen z handleru; 400 znamená, že filtr nepustil request dál
        var res = await Get("/api/missing");
        Assert.Equal(400, (int)res.StatusCode);
    }

    [Fact]
    public async Task Health_HasNoFilters()
    {
        var res = await Get("/health");
        Assert.Equal(200, (int)res.StatusCode);
        Assert.Equal("ok", await res.Content.ReadAsStringAsync());
    }
}
