// API testy: celá appka na TestServeru, každý test vlastní appku = vlastní SQLite :memory:.

using System.Net;

// Tvar ProblemDetails pro čtení v testu (errors jen u validace).
public record Problem(string? Detail, Dictionary<string, string[]>? Errors);

public sealed class StubUserRepository : IUserRepository
{
    public static readonly User Ghost = new() { Id = 777, Name = "Ghost", Email = "ghost@x.cz", Role = "member" };

    public Task<(List<User> Items, int Total)> FindPageAsync(string? role, int offset, int limit, CancellationToken ct = default) =>
        Task.FromResult((new List<User> { Ghost }, 1));

    public Task<User?> GetAsync(int id, CancellationToken ct = default) => Task.FromResult(id == Ghost.Id ? Ghost : null);

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) => Task.FromResult<User?>(null);

    public Task<User> AddAsync(User user, CancellationToken ct = default) => throw new InvalidOperationException("tenhle test nic nevytváří");
}

public class ApiTests : IAsyncLifetime
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        _app = App.Build(b => b.WebHost.UseTestServer());
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    /// <summary>12 uživatelů: id 1..12, každý třetí (3, 6, 9, 12) je admin.</summary>
    private async Task SeedAsync()
    {
        for (var i = 1; i <= 12; i++)
        {
            var res = await _client.PostAsJsonAsync("/users", new { name = $"user-{i}", email = $"user{i}@x.cz", role = i % 3 == 0 ? "admin" : "member" });
            Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        }
    }

    private async Task<Paged<UserDto>> ListAsync(string url)
    {
        var res = await _client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<Paged<UserDto>>())!;
    }

    // --- GET /users ------------------------------------------------------------------

    [Fact]
    public async Task List_DefaultsToFirstPageOfTen()
    {
        await SeedAsync();

        var page = await ListAsync("/users");

        Assert.Equal((12, 1, 10), (page.Total, page.Page, page.Size));
        Assert.Equal(Enumerable.Range(1, 10), page.Items.Select(u => u.Id));
        Assert.Equal(new UserDto(1, "user-1", "user1@x.cz", "member"), page.Items[0]);
    }

    [Fact]
    public async Task List_SecondPage()
    {
        await SeedAsync();

        Assert.Equal([11, 12], (await ListAsync("/users?page=2")).Items.Select(u => u.Id));
    }

    [Fact]
    public async Task List_FiltersByRoleBeforePaging()
    {
        await SeedAsync();

        var page = await ListAsync("/users?role=admin&size=2&page=2");

        Assert.Equal((4, 2, 2), (page.Total, page.Page, page.Size));   // total = všichni admini, ne délka stránky
        Assert.Equal([9, 12], page.Items.Select(u => u.Id));
    }

    [Fact]
    public async Task List_PagePastTheEnd_IsEmptyNot404()
    {
        await SeedAsync();

        var json = await _client.GetStringAsync("/users?page=50");

        Assert.Equal("""{"items":[],"total":12,"page":50,"size":10}""", json);
    }

    [Theory]
    [InlineData("page=0", "Page")]
    [InlineData("size=0", "Size")]
    [InlineData("size=101", "Size")]
    [InlineData("role=root", "Role")]
    public async Task List_InvalidQuery_Is400WithErrorForTheParameter(string query, string parameter)
    {
        var res = await _client.GetAsync($"/users?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal([parameter], (await res.Content.ReadFromJsonAsync<Problem>())?.Errors?.Keys);
    }

    [Fact]
    public async Task List_PageNotANumber_Is400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/users?page=abc")).StatusCode);
    }

    // --- GET /users/{id} ---------------------------------------------------------------

    [Fact]
    public async Task Get_ReturnsTheUser()
    {
        await SeedAsync();

        Assert.Equal(new UserDto(3, "user-3", "user3@x.cz", "admin"), await _client.GetFromJsonAsync<UserDto>("/users/3"));
    }

    [Fact]
    public async Task Get_Unknown_Is404WithTheDomainMessage()
    {
        var res = await _client.GetAsync("/users/999");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        Assert.Equal("user 999 not found", (await res.Content.ReadFromJsonAsync<Problem>())?.Detail);   // ne prázdná 404 z routingu
    }

    [Fact]
    public async Task Get_NonNumericId_IsRouteMismatch404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/users/abc")).StatusCode);
    }

    // --- POST /users ---------------------------------------------------------------------

    [Fact]
    public async Task Create_Returns201WithUserAndLocation()
    {
        var res = await _client.PostAsJsonAsync("/users", new { name = "Eva", email = "eva@y.cz", role = "member" });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal("/users/1", res.Headers.Location?.ToString());
        var created = await res.Content.ReadFromJsonAsync<UserDto>();
        Assert.Equal(new UserDto(1, "Eva", "eva@y.cz", "member"), created);
        Assert.Equal(created, await _client.GetFromJsonAsync<UserDto>("/users/1"));
    }

    [Fact]
    public async Task Create_NormalizesNameAndEmail()
    {
        var res = await _client.PostAsJsonAsync("/users", new { name = "  Eva  ", email = "  Eva@Y.cz ", role = "admin" });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal(new UserDto(1, "Eva", "eva@y.cz", "admin"), await res.Content.ReadFromJsonAsync<UserDto>());
    }

    [Fact]
    public async Task Create_TakenEmailInAnotherCase_Is409()
    {
        await SeedAsync();

        var res = await _client.PostAsJsonAsync("/users", new { name = "Impostor", email = "USER1@x.cz", role = "member" });

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("email user1@x.cz is already taken", (await res.Content.ReadFromJsonAsync<Problem>())?.Detail);
        Assert.Equal(12, (await ListAsync("/users")).Total);   // nic se neuložilo
    }

    public static TheoryData<object, string> InvalidBodies => new()
    {
        { new { email = "a@x.cz", role = "member" }, "Name" },
        { new { name = "   ", email = "a@x.cz", role = "member" }, "Name" },
        { new { name = new string('x', 101), email = "a@x.cz", role = "member" }, "Name" },
        { new { name = "A", email = "not-an-email", role = "member" }, "Email" },
        { new { name = "A", email = "a b@x.cz", role = "member" }, "Email" },
        { new { name = "A", email = "a@x.cz", role = "root" }, "Role" },
        { new { name = "A", email = "a@x.cz" }, "Role" },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Create_InvalidBody_Is400WithErrorForTheField(object body, string field)
    {
        var res = await _client.PostAsJsonAsync("/users", body);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal([field], (await res.Content.ReadFromJsonAsync<Problem>())?.Errors?.Keys);
        Assert.Equal(0, (await ListAsync("/users")).Total);
    }

    // --- izolace a výměna závislostí -------------------------------------------------------

    [Fact]
    public async Task EachApp_HasItsOwnDatabase()
    {
        await SeedAsync();
        await using var other = App.Build(b => b.WebHost.UseTestServer());
        await other.StartAsync();

        var page = await other.GetTestClient().GetFromJsonAsync<Paged<UserDto>>("/users");

        Assert.Equal(0, page?.Total);   // druhá appka vidí cizí data? Sdílená DB nebo statický stav.
    }

    [Fact]
    public async Task Repository_CanBeSwappedThroughConfigure()
    {
        await using var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Services.AddScoped<IUserRepository, StubUserRepository>();   // poslední registrace vyhrává
        });
        await app.StartAsync();
        var client = app.GetTestClient();

        Assert.Equal(StubUserRepository.Ghost.ToDto(), await client.GetFromJsonAsync<UserDto>("/users/777"));
        var page = await client.GetFromJsonAsync<Paged<UserDto>>("/users");
        Assert.Equal([StubUserRepository.Ghost.ToDto()], page?.Items);
    }
}
