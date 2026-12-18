// Drill 03 — binding parametrů a validace query přes [AsParameters].
using System.Net;
using System.Text.Json;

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
    public async Task Defaults_AreApplied()
    {
        var res = await _client.GetAsync("/search?q=dune");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(
            """{"q":"dune","limit":20,"offset":0,"sort":"asc","tag":[],"requestId":null}""",
            await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task AllSources_AreBound()
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/search?q=dune&limit=5&offset=10&sort=desc&tag=a&tag=b");
        request.Headers.Add("X-Request-Id", "req-1");

        var res = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(
            """{"q":"dune","limit":5,"offset":10,"sort":"desc","tag":["a","b"],"requestId":"req-1"}""",
            await res.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/search", "chybí povinné q")]
    [InlineData("/search?q=dune&limit=abc", "limit není číslo")]
    [InlineData("/search?q=dune&offset=1.5", "offset není celé číslo")]
    public async Task BindingFailure_Is400(string url, string why)
    {
        var res = await _client.GetAsync(url);
        Assert.True(res.StatusCode == HttpStatusCode.BadRequest, $"{why}: čekám 400, přišlo {(int)res.StatusCode}");
    }

    [Theory]
    [InlineData("q=d", "Q")]
    [InlineData("q=" + "abcdefghijabcdefghijabcdefghijabcdefghijabcdefghijX", "Q")]
    [InlineData("q=dune&limit=0", "Limit")]
    [InlineData("q=dune&limit=101", "Limit")]
    [InlineData("q=dune&offset=-1", "Offset")]
    [InlineData("q=dune&sort=up", "Sort")]
    public async Task InvalidValue_IsValidationProblem(string query, string field)
    {
        var res = await _client.GetAsync("/search?" + query);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var errors = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out _), $"čekám chybu pro {field}, přišlo {errors}");
    }

    [Fact]
    public async Task Sort_IsCaseSensitiveString_NotEnum()
    {
        // enum SortOrder { Asc, Desc } by "desc" z query odmítl (400)
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/search?q=dune&sort=desc")).StatusCode);
        // … a "5" by pustil jako (SortOrder)5
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/search?q=dune&sort=5")).StatusCode);
    }
}
