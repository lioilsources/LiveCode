// Drill 01 — routing a binding. Appka nemá stav, ale TestServer si stejně staví
// každý test čerstvý: je to levné a test pak nezávisí na pořadí.
using System.Net;

public class DrillTests : IAsyncLifetime
{
    WebApplication _app = null!;
    HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = App.Build(b => b.WebHost.UseTestServer());
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var res = await _client.GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("""{"status":"ok"}""", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PathParam_IsConvertedToInt()
    {
        var res = await _client.GetAsync("/items/21");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        // JSON je camelCase: vlastnost `Double` vyjde jako "double"
        Assert.Equal("""{"id":21,"double":42,"q":null}""", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OptionalQueryParam_IsBound()
    {
        var res = await _client.GetAsync("/items/21?q=dune");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("""{"id":21,"double":42,"q":"dune"}""", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task NonNumericId_IsNotFound_BecauseOfRouteConstraint()
    {
        var res = await _client.GetAsync("/items/abc");
        // bez {id:int} by routa sedla a binding "abc" → int skončil na 400
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task LiteralRoute_WinsOverParameterRoute()
    {
        var res = await _client.GetAsync("/items/count");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("""{"count":0}""", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task UnmappedMethod_Is405()
    {
        var res = await _client.PostAsync("/items/21", null);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, res.StatusCode);
    }

    [Fact]
    public async Task UnknownPath_Is404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/nope")).StatusCode);
    }
}
