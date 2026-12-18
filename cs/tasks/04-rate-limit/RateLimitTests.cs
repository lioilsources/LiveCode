using System.Net;
using Microsoft.Extensions.Time.Testing;

public class RateLimitTests : IAsyncLifetime
{
    readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero));
    WebApplication _app = null!;
    HttpClient _client = null!;

    // Každý test: nová aplikace, limit 3 requesty za 10 s.
    public async Task InitializeAsync()
    {
        _app = await StartApp(_time, permitLimit: 3);
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    static async Task<WebApplication> StartApp(TimeProvider time, int permitLimit)
    {
        var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Logging.ClearProviders();
            b.Services.AddSingleton(time);
            b.Services.Configure<RateLimitOptions>(o =>
            {
                o.PermitLimit = permitLimit;
                o.Window = TimeSpan.FromSeconds(10);
            });
        });
        await app.StartAsync();
        return app;
    }

    static Task<HttpResponseMessage> Ping(HttpClient client, string? apiKey = "alice")
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/ping");
        if (apiKey is not null)
        {
            request.Headers.Add("X-Api-Key", apiKey);
        }

        return client.SendAsync(request);
    }

    Task<HttpResponseMessage> Ping(string? apiKey = "alice") => Ping(_client, apiKey);

    static string? RetryAfter(HttpResponseMessage res) =>
        res.Headers.TryGetValues("Retry-After", out var values) ? values.Single() : null;

    async Task UseUpTheWindow(string apiKey = "alice")
    {
        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await Ping(apiKey)).StatusCode);
        }
    }

    // --- klíč klienta ------------------------------------------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task MissingApiKey_Is401(string? apiKey)
    {
        var res = await Ping(apiKey);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task AllowedRequest_ReachesTheHandler()
    {
        var res = await Ping();

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("pong", await res.Content.ReadAsStringAsync());
    }

    // --- okno ----------------------------------------------------------------------------

    [Fact]
    public async Task UpToTheLimit_Then429_WithRetryAfter()
    {
        await UseUpTheWindow();

        var res = await Ping();

        Assert.Equal(HttpStatusCode.TooManyRequests, res.StatusCode);
        Assert.Equal("10", RetryAfter(res));
        Assert.NotEqual("pong", await res.Content.ReadAsStringAsync()); // handler se nespustil
    }

    [Fact]
    public async Task RetryAfter_IsRoundedUpToWholeSeconds()
    {
        await UseUpTheWindow();

        _time.Advance(TimeSpan.FromSeconds(4.5)); // do konce okna zbývá 5,5 s
        Assert.Equal("6", RetryAfter(await Ping()));

        _time.Advance(TimeSpan.FromSeconds(5.3)); // zbývá 0,2 s → 1, ne 0
        Assert.Equal("1", RetryAfter(await Ping()));
    }

    [Fact]
    public async Task NewWindowStarts_WhenTheOldOneEnds_ByTheInjectedClock()
    {
        await UseUpTheWindow();
        _time.Advance(TimeSpan.FromSeconds(10) - TimeSpan.FromMilliseconds(1));
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Ping()).StatusCode);

        // DateTime.UtcNow místo TimeProvideru by FakeTimeProvider.Advance nikdy neviděl.
        _time.Advance(TimeSpan.FromMilliseconds(1)); // přesně start + 10 s → nové okno

        await UseUpTheWindow(); // nové okno = zase celé 3
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Ping()).StatusCode);
    }

    [Fact]
    public async Task RejectedRequests_DoNotMoveTheWindow()
    {
        await UseUpTheWindow();
        for (var i = 0; i < 5; i++)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            Assert.Equal(HttpStatusCode.TooManyRequests, (await Ping()).StatusCode);
        }

        _time.Advance(TimeSpan.FromSeconds(5)); // 10 s od začátku okna

        Assert.Equal(HttpStatusCode.OK, (await Ping()).StatusCode);
    }

    [Fact]
    public async Task WindowsAreIndependentPerApiKey()
    {
        await UseUpTheWindow("alice");

        Assert.Equal(HttpStatusCode.TooManyRequests, (await Ping("alice")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Ping("bob")).StatusCode);
    }

    [Fact]
    public async Task EndpointsWithoutTheFilter_AreNotLimited()
    {
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/health")).StatusCode); // ani klíč nechce
        }
    }

    // --- stav a konfigurace -------------------------------------------------------------------

    [Fact]
    public async Task EachAppInstance_HasItsOwnWindows()
    {
        await UseUpTheWindow();

        await using var other = await StartApp(_time, permitLimit: 3);

        Assert.Equal(HttpStatusCode.OK, (await Ping(other.GetTestClient())).StatusCode);
    }

    [Fact]
    public async Task LimitComesFromTheOptions()
    {
        await using var strict = await StartApp(_time, permitLimit: 1);
        var client = strict.GetTestClient();

        Assert.Equal(HttpStatusCode.OK, (await Ping(client)).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Ping(client)).StatusCode);
    }

    [Fact]
    public async Task ConcurrentRequests_NeverExceedTheLimit()
    {
        // Requesty běží paralelně na thread poolu. „Přečti počet → zvyš" bez zámku pustí víc než 10.
        await using var app = await StartApp(_time, permitLimit: 10);
        var client = app.GetTestClient();

        var responses = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => Task.Run(() => Ping(client))));

        Assert.Equal(10, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(40, responses.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
    }
}
