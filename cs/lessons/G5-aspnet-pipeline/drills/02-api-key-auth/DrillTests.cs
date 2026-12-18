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

    Task<HttpResponseMessage> Get(string url, string? apiKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (apiKey is not null) request.Headers.Add("X-Api-Key", apiKey);
        return _client.SendAsync(request);
    }

    static async Task AssertJson(string expected, HttpResponseMessage res)
    {
        var actual = JsonNode.Parse(await res.Content.ReadAsStringAsync());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), $"čekal jsem {expected}, přišlo {actual}");
    }

    [Fact]
    public async Task Health_IsPublic()
    {
        var res = await Get("/health");
        Assert.Equal(200, (int)res.StatusCode);
        Assert.Equal("ok", await res.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/reports")]
    [InlineData("/reports/5")]
    public async Task MissingKey_Is401WithChallenge(string url)
    {
        var res = await Get(url);
        Assert.Equal(401, (int)res.StatusCode);
        Assert.True(res.Headers.WwwAuthenticate.ToString() == "ApiKey",
            "401 bez WWW-Authenticate: chybí HandleChallengeAsync (nebo vracíš Unauthorized() z handleru endpointu)");
    }

    [Fact]
    public async Task UnknownKey_Is401()
    {
        var res = await Get("/reports", "nope");
        Assert.Equal(401, (int)res.StatusCode);
        Assert.Equal("ApiKey", res.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task ValidKey_ReachesHandlerWithTheUser()
    {
        var alice = await Get("/reports", "key-alice");
        Assert.Equal(200, (int)alice.StatusCode);
        await AssertJson("""{"owner":"alice"}""", alice);

        var bob = await Get("/reports/5", "key-bob");
        Assert.Equal(200, (int)bob.StatusCode);
        await AssertJson("""{"id":5,"owner":"bob"}""", bob);
    }

    [Fact]
    public async Task Health_IgnoresAnInvalidKey()
    {
        // Fail() jen říká „tohle schéma uživatele nezná"; veřejná routa autorizaci nechce
        var res = await Get("/health", "nope");
        Assert.Equal(200, (int)res.StatusCode);
    }
}
