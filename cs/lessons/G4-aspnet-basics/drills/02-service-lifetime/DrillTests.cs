// Drill 02 — DI lifetimes. Každý test má vlastní appku z App.Build(), takže
// singleton je singleton jedné appky, ne celého procesu.
using System.Text.Json;

public class DrillTests : IAsyncLifetime
{
    WebApplication _app = null!;
    HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        (_app, _client) = await Start();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    static async Task<(WebApplication, HttpClient)> Start(Action<WebApplicationBuilder>? extra = null)
    {
        var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            extra?.Invoke(b);
        });
        await app.StartAsync();
        return (app, app.GetTestClient());
    }

    static async Task<int> Value(HttpResponseMessage res)
    {
        res.EnsureSuccessStatusCode();
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("value").GetInt32();
    }

    [Fact]
    public void Counter_WorksWithoutHttp()
    {
        ICounter counter = new Counter();
        Assert.Equal(0, counter.Get());
        Assert.Equal(1, counter.Increment());
        Assert.Equal(2, counter.Increment());
        Assert.Equal(2, counter.Get());
    }

    [Fact]
    public async Task Counter_StateIsSharedBetweenRequests()
    {
        Assert.Equal(0, await Value(await _client.GetAsync("/counter")));
        Assert.Equal(1, await Value(await _client.PostAsync("/counter/inc", null)));
        Assert.Equal(2, await Value(await _client.PostAsync("/counter/inc", null)));
        // AddScoped / AddTransient by tu vrátil 0: nová instance na každý request
        Assert.Equal(2, await Value(await _client.GetAsync("/counter")));
    }

    [Fact]
    public async Task EachApp_HasItsOwnCounter()
    {
        await _client.PostAsync("/counter/inc", null);
        var (other, otherClient) = await Start();
        await using var _ = other;
        Assert.Equal(0, await Value(await otherClient.GetAsync("/counter"))); // static pole by prosakovalo mezi appkami
    }

    [Fact]
    public async Task ConcurrentIncrements_AreNotLost()
    {
        await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => _client.PostAsync("/counter/inc", null)));
        Assert.Equal(200, await Value(await _client.GetAsync("/counter")));
    }

    [Fact]
    public async Task RequestContext_IsScoped_SameWithinRequest_DifferentAcrossRequests()
    {
        var first = await _client.GetFromJsonAsync<JsonElement>("/request-id");
        var second = await _client.GetFromJsonAsync<JsonElement>("/request-id");

        var a = first.GetProperty("first").GetGuid();
        Assert.Equal(a, first.GetProperty("second").GetGuid()); // transient by dal dvě různé
        Assert.NotEqual(a, second.GetProperty("first").GetGuid()); // singleton by dal pořád stejnou
    }

    [Fact]
    public async Task Counter_CanBeReplacedThroughConfigure()
    {
        var (app, client) = await Start(b => b.Services.AddSingleton<ICounter>(new FakeCounter()));
        await using var _ = app;

        Assert.Equal(41, await Value(await client.GetAsync("/counter")));
        Assert.Equal(42, await Value(await client.PostAsync("/counter/inc", null)));
    }

    [Fact]
    public async Task Graph_PassesScopeValidation()
    {
        // Mimo Development je kontrola vypnutá; v testu si ji zapneš sám.
        var (app, client) = await Start(b => b.Host.UseDefaultServiceProvider(o =>
        {
            o.ValidateScopes = true;
            o.ValidateOnBuild = true;
        }));
        await using var _ = app;

        Assert.Equal(0, await Value(await client.GetAsync("/counter")));
        (await client.GetAsync("/request-id")).EnsureSuccessStatusCode();
    }

    sealed class FakeCounter : ICounter
    {
        public int Get() => 41;
        public int Increment() => 42;
    }
}
