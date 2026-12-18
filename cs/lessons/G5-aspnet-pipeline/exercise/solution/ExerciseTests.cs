using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

public sealed class ExerciseTests : IAsyncLifetime
{
    const string Alice = "key-alice"; // u1, vlastní p1 (Apollo)
    const string Bob = "key-bob";     // u2, vlastní p2 (Gemini)

    WebApplication _app = null!;
    HttpClient _client = null!;

    // čerstvá appka pro každý test = čerstvý stav, testy se navzájem neovlivní
    public async Task InitializeAsync() => (_app, _client) = await Start();
    public async Task DisposeAsync() => await _app.DisposeAsync();

    static async Task<(WebApplication, HttpClient)> Start(Action<WebApplicationBuilder>? extra = null)
    {
        var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Logging.ClearProviders();
            extra?.Invoke(b);
        });
        await app.StartAsync();
        return (app, app.GetTestClient());
    }

    static Task<HttpResponseMessage> Send(HttpClient client, string method, string url, string? apiKey = null, string? json = null, string? requestId = null)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (apiKey is not null) request.Headers.Add("X-Api-Key", apiKey);
        if (requestId is not null) request.Headers.Add("X-Request-Id", requestId);
        if (json is not null) request.Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
        return client.SendAsync(request);
    }

    Task<HttpResponseMessage> Send(string method, string url, string? apiKey = null, string? json = null, string? requestId = null) =>
        Send(_client, method, url, apiKey, json, requestId);

    static async Task<JsonNode> Json(HttpResponseMessage res) => JsonNode.Parse(await res.Content.ReadAsStringAsync())!;

    static async Task AssertJson(string expected, HttpResponseMessage res)
    {
        var actual = await Json(res);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), actual), $"čekal jsem {expected}, přišlo {actual}");
    }

    static async Task<JsonNode> AssertProblem(HttpResponseMessage res, int status)
    {
        Assert.Equal(status, (int)res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var body = await Json(res);
        Assert.Equal(status, body["status"]?.GetValue<int>());
        return body;
    }

    static string? RequestIdHeader(HttpResponseMessage res) =>
        res.Headers.TryGetValues("X-Request-Id", out var values) ? values.Single() : null;

    // ── auth: API klíč, RequireAuthorization na skupině ─────────────────────

    [Fact]
    public async Task Health_IsPublic_WithoutEnvelope()
    {
        var res = await Send("GET", "/health");
        Assert.Equal(200, (int)res.StatusCode);
        await AssertJson("""{"status":"ok"}""", res);
    }

    [Theory]
    [InlineData("/me")]
    [InlineData("/projects")]
    [InlineData("/projects/p1")]
    public async Task MissingKey_Is401WithChallenge(string url)
    {
        var res = await Send("GET", url);
        await AssertProblem(res, 401);
        Assert.True(res.Headers.WwwAuthenticate.ToString() == "ApiKey",
            "401 bez WWW-Authenticate: chybí HandleChallengeAsync v ApiKeyHandler");
    }

    [Fact]
    public async Task UnknownKey_Is401()
    {
        var res = await Send("GET", "/projects", "nope");
        await AssertProblem(res, 401);
        Assert.Equal("ApiKey", res.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task AuthRunsBeforeBodyValidation()
    {
        // nepřihlášený s nesmyslným tělem dostane 401, ne 400: autorizace je middleware před endpointem
        var res = await Send("POST", "/projects", json: "{}");
        Assert.Equal(401, (int)res.StatusCode);
    }

    // ── current user ────────────────────────────────────────────────────────

    [Fact]
    public async Task Me_ReturnsTheUserBehindTheKey()
    {
        var res = await Send("GET", "/me", Bob);
        Assert.Equal(200, (int)res.StatusCode);
        await AssertJson("""{"data":{"id":"u2","name":"bob"}}""", res);
    }

    [Fact]
    public async Task EveryoneSeesOnlyTheirOwnProjects()
    {
        var alice = await Send("GET", "/projects", Alice);
        Assert.Equal(200, (int)alice.StatusCode);
        await AssertJson("""{"data":[{"id":"p1","name":"Apollo","ownerId":"u1"}]}""", alice);
        await AssertJson("""{"data":[{"id":"p2","name":"Gemini","ownerId":"u2"}]}""", await Send("GET", "/projects", Bob));
    }

    [Fact]
    public async Task Create_TakesTheOwnerFromTheCurrentUser()
    {
        var res = await Send("POST", "/projects", Alice, """{"name":"Artemis"}""");
        Assert.Equal(201, (int)res.StatusCode);
        Assert.Equal("/projects/p3", res.Headers.Location?.ToString());
        await AssertJson("""{"data":{"id":"p3","name":"Artemis","ownerId":"u1"}}""", res);

        var mine = (await Json(await Send("GET", "/projects", Alice)))["data"]!.AsArray();
        Assert.Equal(["p1", "p3"], mine.Select(p => p!["id"]!.GetValue<string>()));
        var theirs = (await Json(await Send("GET", "/projects", Bob)))["data"]!.AsArray();
        Assert.Equal(["p2"], theirs.Select(p => p!["id"]!.GetValue<string>()));
    }

    [Fact]
    public async Task EveryAppHasItsOwnState()
    {
        // service je singleton registrovaný v App.Build, ne statické pole
        var (first, firstClient) = await Start();
        var (second, secondClient) = await Start();
        await using (first)
        await using (second)
        {
            var a = await Json(await Send(firstClient, "POST", "/projects", Alice, """{"name":"A"}"""));
            var b = await Json(await Send(secondClient, "POST", "/projects", Alice, """{"name":"B"}"""));
            Assert.Equal("p3", a["data"]!["id"]!.GetValue<string>());
            Assert.True(b["data"]!["id"]!.GetValue<string>() == "p3", "druhá appka vidí projekt z první → stav je statický");
        }
    }

    // ── obálka + výstupní DTO ───────────────────────────────────────────────

    [Fact]
    public async Task OwnProject_ComesInTheEnvelope()
    {
        var res = await Send("GET", "/projects/p1", Alice);
        Assert.Equal(200, (int)res.StatusCode);
        await AssertJson("""{"data":{"id":"p1","name":"Apollo","ownerId":"u1"}}""", res);
    }

    [Fact]
    public async Task DeployToken_NeverLeavesTheApi()
    {
        HttpResponseMessage[] responses =
        [
            await Send("POST", "/projects", Alice, """{"name":"Artemis"}"""),
            await Send("GET", "/projects", Alice),
            await Send("GET", "/projects/p1", Alice),
        ];
        foreach (var res in responses)
        {
            Assert.True(res.IsSuccessStatusCode);
            var text = await res.Content.ReadAsStringAsync();
            Assert.DoesNotContain("deployToken", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("tok-", text);
        }
    }

    // ── doménové chyby → ProblemDetails ─────────────────────────────────────

    [Fact]
    public async Task NotFoundException_MapsTo404()
    {
        var body = await AssertProblem(await Send("GET", "/projects/p99", Alice, requestId: "req-1"), 404);
        Assert.Equal("project p99 not found", body["detail"]?.GetValue<string>());
        Assert.Equal("NOT_FOUND", body["code"]?.GetValue<string>());
        Assert.Equal("req-1", body["requestId"]?.GetValue<string>());
    }

    [Fact]
    public async Task AccessDeniedException_MapsTo403()
    {
        var body = await AssertProblem(await Send("GET", "/projects/p2", Alice, requestId: "req-2"), 403);
        Assert.Equal("project p2 belongs to someone else", body["detail"]?.GetValue<string>());
        Assert.Equal("FORBIDDEN", body["code"]?.GetValue<string>());
        Assert.Equal("req-2", body["requestId"]?.GetValue<string>());
    }

    [Fact]
    public async Task Errors_AreNotWrappedInTheEnvelope()
    {
        // obálka je tvar úspěchu; chyba jde přes exception handler a má tvar ProblemDetails
        Assert.Null((await Json(await Send("GET", "/projects/p99", Alice)))["data"]);
        Assert.Null((await Json(await Send("GET", "/projects")))["data"]);
    }

    [Fact]
    public async Task UnknownException_Is500WithoutDetails_ButWithRequestId()
    {
        var (app, client) = await Start(b => b.Services.AddSingleton<IProjectService, ExplodingProjectService>());
        await using (app)
        {
            var res = await Send(client, "GET", "/projects", Alice, requestId: "req-500");
            var body = await AssertProblem(res, 500);
            Assert.DoesNotContain("hunter2", body.ToJsonString());
            Assert.Equal("req-500", body["requestId"]?.GetValue<string>());
            Assert.True(RequestIdHeader(res) == "req-500",
                "500 bez X-Request-Id: UseExceptionHandler vyčistí hlavičky nastavené před next → nastav ji v OnStarting");
        }
    }

    // ── validace ve stejném tvaru jako ostatní chyby ────────────────────────

    [Theory]
    [InlineData("""{}""")]
    [InlineData("""{"name":""}""")]
    public async Task InvalidBody_Is400ValidationProblem(string json)
    {
        var body = await AssertProblem(await Send("POST", "/projects", Alice, json, "req-3"), 400);
        Assert.True(body["errors"]?["Name"] is not null, $"errors má říct, které pole je špatně; přišlo {body}");
        Assert.Equal("req-3", body["requestId"]?.GetValue<string>());
    }

    [Fact]
    public async Task WrongJsonType_Is400Problem_WithRequestId()
    {
        // binding selže ještě před validací a vrátí prázdnou 400; tělo doplní UseStatusCodePages
        var body = await AssertProblem(await Send("POST", "/projects", Alice, """{"name":7}""", "req-4"), 400);
        Assert.Equal("req-4", body["requestId"]?.GetValue<string>());
    }

    [Fact]
    public async Task InvalidProject_IsNotCreated()
    {
        await Send("POST", "/projects", Alice, """{"name":""}""");
        Assert.Single((await Json(await Send("GET", "/projects", Alice)))["data"]!.AsArray());
    }

    // ── request id ──────────────────────────────────────────────────────────

    [Fact]
    public async Task IncomingRequestId_IsEchoed()
    {
        Assert.Equal("abc-123", RequestIdHeader(await Send("GET", "/health", requestId: "abc-123")));
    }

    [Fact]
    public async Task RequestId_IsGeneratedPerRequest()
    {
        var first = RequestIdHeader(await Send("GET", "/health"));
        var second = RequestIdHeader(await Send("GET", "/health"));
        Assert.NotNull(first);
        Assert.Matches(new Regex("^[0-9a-f-]{32,36}$"), first);
        Assert.NotEqual(first, second);
    }

    [Fact]
    public async Task ErrorBodyAndHeader_CarryTheSameGeneratedId()
    {
        var res = await Send("GET", "/projects/p99", Alice);
        var body = await AssertProblem(res, 404);
        Assert.Equal(RequestIdHeader(res), body["requestId"]?.GetValue<string>());
    }

    [Fact]
    public async Task ResponsesThatNeverReachAHandler_HaveTheIdToo()
    {
        // 401 vznikne v UseAuthorization, 404 na konci pipeline — request-id middleware obaluje obojí
        var unauthorized = await Send("GET", "/projects", requestId: "r-401");
        Assert.Equal("r-401", RequestIdHeader(unauthorized));
        Assert.Equal("r-401", (await AssertProblem(unauthorized, 401))["requestId"]?.GetValue<string>());

        var unknown = await Send("GET", "/nope", requestId: "r-404");
        Assert.Equal("r-404", RequestIdHeader(unknown));
        Assert.Equal("r-404", (await AssertProblem(unknown, 404))["requestId"]?.GetValue<string>());
    }
}

// Náhradní service pro test 500: v produkci by to byla spadlá DB.
sealed class ExplodingProjectService : IProjectService
{
    public IReadOnlyList<Project> ListFor(string ownerId) => throw new InvalidOperationException("db password=hunter2");
    public Project GetFor(string ownerId, string projectId) => throw new InvalidOperationException("db password=hunter2");
    public Project Create(string ownerId, string name) => throw new InvalidOperationException("db password=hunter2");
}
