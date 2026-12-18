using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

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
            b.Services.AddAuthentication(HeaderAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, HeaderAuthHandler>(HeaderAuthHandler.SchemeName, null);
        });
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    Task<HttpResponseMessage> Send(HttpMethod method, string url, string? user = null, string? roles = null, string? scopes = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (user is not null) request.Headers.Add("X-User", user);
        if (roles is not null) request.Headers.Add("X-Roles", roles);
        if (scopes is not null) request.Headers.Add("X-Scopes", scopes);
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task Public_NeedsNoUser()
    {
        var res = await Send(HttpMethod.Get, "/public");
        Assert.Equal(200, (int)res.StatusCode);
        Assert.Equal("hello", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Me_Anonymous_Is401()
    {
        Assert.Equal(401, (int)(await Send(HttpMethod.Get, "/me")).StatusCode);
    }

    [Fact]
    public async Task Me_ReturnsNameAndRoles()
    {
        var res = await Send(HttpMethod.Get, "/me", "alice", "editor,admin");
        Assert.Equal(200, (int)res.StatusCode);
        var expected = JsonNode.Parse("""{"name":"alice","roles":["editor","admin"]}""");
        var actual = JsonNode.Parse(await res.Content.ReadAsStringAsync());
        Assert.True(JsonNode.DeepEquals(expected, actual), $"přišlo {actual}");
    }

    [Fact]
    public async Task AdminRoute_Anonymous_Is401NotForbidden()
    {
        var res = await Send(HttpMethod.Delete, "/users/7");
        Assert.True((int)res.StatusCode == 401,
            $"anonym dostal {(int)res.StatusCode}: role kontroluješ v handleru přes Forbid()? Patří do policy.");
    }

    [Fact]
    public async Task AdminRoute_UserWithoutRole_Is403()
    {
        Assert.Equal(403, (int)(await Send(HttpMethod.Delete, "/users/7", "alice", "editor")).StatusCode);
    }

    [Fact]
    public async Task AdminRoute_Admin_Is204()
    {
        Assert.Equal(204, (int)(await Send(HttpMethod.Delete, "/users/7", "root", "admin")).StatusCode);
    }

    [Theory]
    [InlineData(null, "articles:publish", "bob")]   // jen scope
    [InlineData("admin", null, "root")]             // jen role
    public async Task Publish_RoleOrScope_IsEnough(string? roles, string? scopes, string user)
    {
        var res = await Send(HttpMethod.Post, "/articles/3/publish", user, roles, scopes);
        Assert.True((int)res.StatusCode == 200,
            $"{(int)res.StatusCode}: CanPublish má být role admin NEBO scope (RequireAssertion), ne obojí naráz");
        var actual = JsonNode.Parse(await res.Content.ReadAsStringAsync());
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse($$"""{"id":3,"publishedBy":"{{user}}"}"""), actual), $"přišlo {actual}");
    }

    [Fact]
    public async Task Publish_NeitherRoleNorScope_Is403()
    {
        var res = await Send(HttpMethod.Post, "/articles/3/publish", "alice", "editor", "articles:read");
        Assert.Equal(403, (int)res.StatusCode);
    }

    [Fact]
    public async Task Publish_Anonymous_Is401()
    {
        Assert.Equal(401, (int)(await Send(HttpMethod.Post, "/articles/3/publish")).StatusCode);
    }
}

// Hotová autentizace pro drill: hlavičky → ClaimsPrincipal. V reálu JWT nebo API klíč.
public sealed class HeaderAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Header";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var name = Request.Headers["X-User"].FirstOrDefault();
        if (string.IsNullOrEmpty(name)) return Task.FromResult(AuthenticateResult.NoResult());

        List<Claim> claims = [new(ClaimTypes.Name, name)];
        claims.AddRange(Split("X-Roles").Select(r => new Claim(ClaimTypes.Role, r)));
        claims.AddRange(Split("X-Scopes").Select(s => new Claim("scope", s)));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    IEnumerable<string> Split(string header) =>
        (Request.Headers[header].FirstOrDefault() ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
