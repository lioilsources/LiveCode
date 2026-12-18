// Drill 05 — stavové kódy přes TypedResults. Appka má stav → čerstvá na každý test.
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Metadata;

public class DrillTests : IAsyncLifetime
{
    static readonly object Hello = new { slug = "hello", text = "world" };

    WebApplication _app = null!;
    HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = App.Build(b => b.WebHost.UseTestServer());
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    static async Task AssertProblem(HttpResponseMessage res, HttpStatusCode status, string detail)
    {
        Assert.Equal(status, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, json.GetProperty("status").GetInt32());
        Assert.Equal(detail, json.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Note_Lifecycle()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/notes/hello")).StatusCode);

        var created = await _client.PostAsJsonAsync("/notes", Hello);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("/notes/hello", created.Headers.Location?.ToString());
        Assert.Equal("""{"slug":"hello","text":"world"}""", await created.Content.ReadAsStringAsync());

        var conflict = await _client.PostAsJsonAsync("/notes", new { slug = "hello", text = "again" });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        // konflikt nesmí nic přepsat
        Assert.Equal("""{"slug":"hello","text":"world"}""", await _client.GetStringAsync("/notes/hello"));

        var deleted = await _client.DeleteAsync("/notes/hello");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal("", await deleted.Content.ReadAsStringAsync()); // 204 nemá tělo

        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync("/notes/hello")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/notes/hello")).StatusCode);
    }

    [Fact]
    public async Task Errors_AreProblemDetails_WithDetail()
    {
        await AssertProblem(await _client.GetAsync("/notes/missing"), HttpStatusCode.NotFound, "note missing not found");
        await AssertProblem(await _client.DeleteAsync("/notes/missing"), HttpStatusCode.NotFound, "note missing not found");

        await _client.PostAsJsonAsync("/notes", Hello);
        await AssertProblem(await _client.PostAsJsonAsync("/notes", Hello), HttpStatusCode.Conflict, "note hello already exists");
    }

    [Fact]
    public async Task ConcurrentPostsOfSameSlug_OnlyOneWins()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(i => _client.PostAsJsonAsync("/notes", new { slug = "race", text = $"t{i}" })));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task EachApp_HasItsOwnNotes()
    {
        await _client.PostAsJsonAsync("/notes", Hello);

        await using var other = App.Build(b => b.WebHost.UseTestServer());
        await other.StartAsync();
        var res = await other.GetTestClient().GetAsync("/notes/hello");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode); // store patří do DI appky, ne do static pole
    }

    [Theory]
    [InlineData("POST", "/notes", 201, typeof(Note))]
    [InlineData("GET", "/notes/{slug}", 200, typeof(Note))]
    [InlineData("DELETE", "/notes/{slug}", 204, null)]
    public void Handlers_ReturnTypedResults(string method, string route, int status, Type? body)
    {
        var endpoint = ((IEndpointRouteBuilder)_app).DataSources
            .SelectMany(s => s.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == route
                && e.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods.Contains(method));

        var produces = endpoint.Metadata.OfType<IProducesResponseTypeMetadata>().ToList();
        // Results<Created<Note>, …> to metadata dodá sám; IResult z Results.Created(...) ne
        Assert.Contains(produces, m => m.StatusCode == status && (body is null || m.Type == body));
    }
}
