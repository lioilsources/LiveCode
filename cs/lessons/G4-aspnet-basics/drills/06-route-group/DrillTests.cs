// Drill 06 — route group a endpoint modul.
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Metadata;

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
    public async Task Todo_Lifecycle()
    {
        Assert.Equal("[]", await _client.GetStringAsync("/api/todos"));

        var created = await _client.PostAsJsonAsync("/api/todos", new { title = "buy milk" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("/api/todos/1", created.Headers.Location?.ToString());
        Assert.Equal("""{"id":1,"title":"buy milk","done":false}""", await created.Content.ReadAsStringAsync());

        await _client.PostAsJsonAsync("/api/todos", new { title = "write tests" });

        var done = await _client.PutAsync("/api/todos/1/done", null);
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        Assert.Equal("""{"id":1,"title":"buy milk","done":true}""", await done.Content.ReadAsStringAsync());

        Assert.Equal("""{"id":1,"title":"buy milk","done":true}""", await _client.GetStringAsync("/api/todos/1"));
        Assert.Equal(
            """[{"id":1,"title":"buy milk","done":true},{"id":2,"title":"write tests","done":false}]""",
            await _client.GetStringAsync("/api/todos"));
    }

    [Theory]
    [InlineData("GET", "/api/todos/99")]
    [InlineData("PUT", "/api/todos/99/done")]
    [InlineData("GET", "/api/todos/abc")]
    [InlineData("GET", "/todos")]
    public async Task Missing_Is404(string method, string url)
    {
        var res = await _client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task EmptyTitle_Is400()
    {
        var res = await _client.PostAsJsonAsync("/api/todos", new { title = "" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("[]", await _client.GetStringAsync("/api/todos"));
    }

    [Fact]
    public void AllGroupEndpoints_AreTagged()
    {
        var endpoints = ((IEndpointRouteBuilder)_app).DataSources
            .SelectMany(s => s.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.StartsWith("/api/todos"))
            .ToList();

        Assert.Equal(4, endpoints.Count);
        Assert.All(endpoints, e => Assert.Contains("todos", e.Metadata.GetMetadata<ITagsMetadata>()?.Tags ?? []));
    }

    [Fact]
    public async Task MapTodos_WorksOnAnyApp()
    {
        // modul je znovupoužitelný: stačí mu TodoStore v DI.
        // (Bez AddValidation(): druhé volání v témže projektu rozbije jeho source generator, CS8785.)
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<TodoStore>();
        await using var app = builder.Build();
        RouteGroupBuilder group = app.MapTodos();
        Assert.NotNull(group);
        await app.StartAsync();

        var res = await app.GetTestClient().PostAsJsonAsync("/api/todos", new { title = "x" });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
    }

    [Fact]
    public void Store_WorksWithoutHttp()
    {
        var store = new TodoStore();
        var first = store.Add("a");
        var second = store.Add("b");

        Assert.Equal(new Todo(1, "a", false), first);
        Assert.Equal(2, second.Id);
        Assert.Equal(new Todo(1, "a", true), store.MarkDone(1));
        Assert.Null(store.MarkDone(42));
        Assert.Null(store.Find(42));
        Assert.Equal([1, 2], store.All().Select(t => t.Id));
    }

    [Fact]
    public async Task ConcurrentPosts_GetUniqueIds()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 50)
            .Select(i => _client.PostAsJsonAsync("/api/todos", new { title = $"t{i}" })));

        var ids = new List<int>();
        foreach (var res in responses)
            ids.Add((await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32());
        Assert.Equal(Enumerable.Range(1, 50), ids.Order());
    }
}
