// Drill 04 — DTO, validace a výstup bez hesla.
using System.Net;
using System.Text;
using System.Text.Json;

public class DrillTests : IAsyncLifetime
{
    const string Valid = """{"email":"ada@example.com","name":"Ada","password":"correct-horse","age":36}""";

    WebApplication _app = null!;
    HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = App.Build(b => b.WebHost.UseTestServer());
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    Task<HttpResponseMessage> Post(string json) =>
        _client.PostAsync("/users", new StringContent(json, Encoding.UTF8, "application/json"));

    [Fact]
    public async Task ValidUser_Is201_WithLocation_AndWithoutPassword()
    {
        var res = await Post(Valid);

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal("/users/1", res.Headers.Location?.ToString());
        Assert.Equal(
            """{"id":1,"email":"ada@example.com","name":"Ada","age":36}""",
            await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Age_IsOptional()
    {
        var res = await Post("""{"email":"ada@example.com","name":"Ada","password":"correct-horse"}""");

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var json = await res.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, json.GetProperty("age").ValueKind);
        Assert.False(json.TryGetProperty("password", out _), "heslo nesmí odejít ven");
    }

    [Theory]
    [InlineData("""{"name":"Ada","password":"correct-horse"}""", "Email")]
    [InlineData("""{"email":"ada.example.com","name":"Ada","password":"correct-horse"}""", "Email")]
    [InlineData("""{"email":"ada@example.com","name":"A","password":"correct-horse"}""", "Name")]
    [InlineData("""{"email":"ada@example.com","name":"","password":"correct-horse"}""", "Name")]
    [InlineData("""{"email":"ada@example.com","name":"Ada","password":"short"}""", "Password")]
    [InlineData("""{"email":"ada@example.com","name":"Ada","password":"correct-horse","age":-1}""", "Age")]
    [InlineData("""{"email":"ada@example.com","name":"Ada","password":"correct-horse","age":151}""", "Age")]
    public async Task InvalidField_IsValidationProblem(string json, string field)
    {
        var res = await Post(json);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var errors = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out _), $"čekám chybu pro {field}, přišlo {errors}");
    }

    [Fact]
    public async Task AllErrors_AreReportedAtOnce()
    {
        var res = await Post("""{"email":"x","name":"","password":"1","age":-5}""");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var errors = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        var fields = errors.EnumerateObject().Select(p => p.Name).Order().ToArray();
        Assert.Equal(["Age", "Email", "Name", "Password"], fields);
    }

    [Fact]
    public async Task UnknownField_Is400()
    {
        // bez JsonUnmappedMemberHandling.Disallow by "isAdmin" tiše zmizelo a request prošel
        var res = await Post("""{"email":"ada@example.com","name":"Ada","password":"correct-horse","isAdmin":true}""");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task MalformedJson_Is400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Post("""{"email":""")).StatusCode);
    }
}
