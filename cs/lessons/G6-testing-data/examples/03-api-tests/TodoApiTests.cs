// EXAMPLE 03 — API testy na TestServeru: čerstvá appka na test, status + tělo + hlavičky,
//              výměna služeb přes configure, sdílená appka přes IClassFixture
//
//   dotnet test lessons/G6-testing-data/examples/03-api-tests
//
// TestServer = httptest v Go, supertest v Nestu, TestClient ve FastAPI: celá pipeline (routing,
// binding, validace, DI) běží v procesu, žádný port. HttpClient z GetTestClient() mluví přímo s ní.

using System.Net;
using Microsoft.Extensions.Time.Testing;

public class TodoApiTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Start = new(2030, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Start);
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = App.Build(b =>
        {
            b.WebHost.UseTestServer();                         // místo Kestrelu: žádný port
            b.Services.AddSingleton<TimeProvider>(_time);      // poslední registrace vyhrává
        });
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Post_Returns201WithBodyAndLocation()
    {
        var res = await _client.PostAsJsonAsync("/todos", new { title = "  buy milk " });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal("/todos/1", res.Headers.Location?.ToString());
        // tělo jako typ: ReadFromJsonAsync čte camelCase do PascalCase vlastností recordu
        Assert.Equal(new Todo(1, "buy milk", Start), await res.Content.ReadFromJsonAsync<Todo>());
    }

    [Fact]
    public async Task Post_ThenGet_ReturnsTheSameTodo()
    {
        await _client.PostAsJsonAsync("/todos", new { title = "buy milk" });

        // když záleží na přesném JSONu (jména polí, formát data), porovnej string
        var json = await _client.GetStringAsync("/todos/1");
        Assert.Equal("""{"id":1,"title":"buy milk","createdAt":"2030-01-01T09:00:00+00:00"}""", json);
    }

    [Fact]
    public async Task Get_Unknown_Is404ProblemDetails()
    {
        var res = await _client.GetAsync("/todos/99");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var problem = await res.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal("todo 99 not found", problem?.Detail);
    }

    [Fact]
    public async Task Get_NonNumericId_IsRouteMismatch404()
    {
        // {id:int} nesedí → routa se nenajde → 404 bez těla (ne 400 jako ve FastAPI 422)
        var res = await _client.GetAsync("/todos/abc");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    public static TheoryData<object> InvalidBodies => new()
    {
        new { title = "" },
        new { title = "   " },
        new { },
        new { title = new string('x', 101) },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Post_InvalidBody_Is400WithErrorForTitle(object body)
    {
        var res = await _client.PostAsJsonAsync("/todos", body);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var problem = await res.Content.ReadFromJsonAsync<ProblemBody>();
        Assert.Equal(["Title"], problem?.Errors?.Keys);   // ptej se na KLÍČ, ne na text hlášky
    }

    [Fact]
    public async Task Post_MalformedJson_Is400()
    {
        var res = await _client.PostAsync("/todos", new StringContent("{oops", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}

// Tvar ProblemDetails pro čtení v testu (errors jen u validace).
public record ProblemBody(string? Title, int? Status, string? Detail, Dictionary<string, string[]>? Errors);

// --- výměna repozitáře: test podstrčí stub a ověří, že endpoint jde přes DI ---------

public sealed class OneTodoStub : ITodoRepository
{
    public static readonly Todo Ghost = new(777, "seeded in the stub", new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero));

    public Todo Add(string title, DateTimeOffset createdAt) => throw new InvalidOperationException("nic nevytváříme");

    public Todo? Get(int id) => id == Ghost.Id ? Ghost : null;
}

public class SwappedRepositoryTests
{
    [Fact]
    public async Task Get_ReadsFromTheRegisteredRepository()
    {
        // await using: appka se zastaví a uklidí i při pádu assertu (≈ defer srv.Close())
        await using var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Services.AddSingleton<ITodoRepository, OneTodoStub>();
        });
        await app.StartAsync();

        var todo = await app.GetTestClient().GetFromJsonAsync<Todo>("/todos/777");

        Assert.Equal(OneTodoStub.Ghost, todo);
    }

    [Fact]
    public async Task TwoApps_DoNotShareData()
    {
        await using var first = App.Build(b => b.WebHost.UseTestServer());
        await using var second = App.Build(b => b.WebHost.UseTestServer());
        await first.StartAsync();
        await second.StartAsync();

        await first.GetTestClient().PostAsJsonAsync("/todos", new { title = "only in first" });

        var res = await second.GetTestClient().GetAsync("/todos/1");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);   // statický slovník by tady protekl
    }
}

// --- sdílená appka pro celou třídu: rychlejší, ale jen pro testy, které NIC nemění ---

public sealed class SharedAppFixture : IAsyncLifetime
{
    public WebApplication App { get; private set; } = null!;
    public HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        App = global::App.Build(b => b.WebHost.UseTestServer());
        await App.StartAsync();
        Client = App.GetTestClient();
    }

    public async Task DisposeAsync() => await App.DisposeAsync();
}

public class ReadOnlyApiTests(SharedAppFixture fixture) : IClassFixture<SharedAppFixture>
{
    [Theory]
    [InlineData("/todos/1")]
    [InlineData("/todos/2")]
    public async Task Get_OnEmptyApp_Is404(string url)
    {
        // 🧨 kdyby jiný test této třídy něco POSTnul, výsledek by závisel na pořadí testů
        Assert.Equal(HttpStatusCode.NotFound, (await fixture.Client.GetAsync(url)).StatusCode);
    }
}
