using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Time.Testing;

public class TodoCrudTests : IAsyncLifetime
{
    static readonly DateTimeOffset Start = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    const string MissingId = "00000000-0000-4000-8000-000000000000";

    readonly FakeTimeProvider _time = new(Start);
    WebApplication _app = null!;
    HttpClient _client = null!;

    // xUnit staví novou instanci třídy pro každý test → nová aplikace, čistý in-memory stav.
    public async Task InitializeAsync()
    {
        _app = await StartApp(_time);
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    static async Task<WebApplication> StartApp(TimeProvider time)
    {
        var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Logging.ClearProviders();
            b.Services.AddSingleton(time); // poslední registrace vyhrává
        });
        await app.StartAsync();
        return app;
    }

    static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    static async Task<JsonElement> Body(HttpResponseMessage res) =>
        JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;

    async Task<JsonElement> Create(string json)
    {
        var res = await _client.PostAsync("/todos", Json(json));
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return await Body(res);
    }

    async Task<string[]> ListTitles(string query = "")
    {
        var res = await _client.GetAsync("/todos" + query);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return (await Body(res)).EnumerateArray().Select(t => t.GetProperty("title").GetString()!).ToArray();
    }

    static void AssertProblem(HttpResponseMessage res, HttpStatusCode status)
    {
        Assert.Equal(status, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
    }

    // --- POST /todos ---------------------------------------------------------------

    [Fact]
    public async Task Create_Returns201_WithLocation_AndDefaults()
    {
        var res = await _client.PostAsync("/todos", Json("""{"title":"Write tests"}"""));

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var body = await Body(res);
        Assert.Equal(
            ["createdAt", "description", "done", "id", "title", "updatedAt"],
            body.EnumerateObject().Select(p => p.Name).Order()); // camelCase ven
        Assert.Equal("Write tests", body.GetProperty("title").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("description").ValueKind);
        Assert.False(body.GetProperty("done").GetBoolean());
        var id = body.GetProperty("id").GetGuid();
        Assert.Equal($"/todos/{id}", res.Headers.Location?.OriginalString);
        // Čas z injektovaného TimeProvideru, ne DateTime.Now.
        Assert.Equal(Start, body.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(Start, body.GetProperty("updatedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Create_AcceptsDescriptionAndDone()
    {
        var todo = await Create("""{"title":"A","description":"d","done":true}""");

        Assert.Equal("A", todo.GetProperty("title").GetString());
        Assert.Equal("d", todo.GetProperty("description").GetString());
        Assert.True(todo.GetProperty("done").GetBoolean());
    }

    [Fact]
    public async Task Create_TrimsWhitespaceAroundTitle()
    {
        var todo = await Create("""{"title":"  Write tests \n"}""");

        Assert.Equal("Write tests", todo.GetProperty("title").GetString());
    }

    public static TheoryData<string> InvalidCreateBodies => new()
    {
        "{}",
        """{"title":""}""",
        """{"title":"   "}""",
        """{"title":null}""",
        $$"""{"title":"{{new string('a', 201)}}"}""",
        $$"""{"title":"a","description":"{{new string('a', 1001)}}"}""",
        """{"title":"a","done":"yes"}""", // System.Text.Json je u boolů striktní
        """{"title":123}""",
        """{"title":"a","id":"8a6d62f0-0000-4000-8000-000000000000"}""", // neznámé pole
        """{"title":"a","createdAt":"2020-01-01T00:00:00Z"}""",
        "not json",
    };

    [Theory]
    [MemberData(nameof(InvalidCreateBodies))]
    public async Task Create_RejectsInvalidBody_With400ProblemDetails(string json)
    {
        var res = await _client.PostAsync("/todos", Json(json));

        AssertProblem(res, HttpStatusCode.BadRequest);
        Assert.Empty(await ListTitles());
    }

    [Fact]
    public async Task ValidationError_NamesTheOffendingField()
    {
        var res = await _client.PostAsync("/todos", Json("""{"title":"   "}"""));

        AssertProblem(res, HttpStatusCode.BadRequest);
        Assert.True((await Body(res)).GetProperty("errors").TryGetProperty("Title", out _));
    }

    [Fact]
    public async Task EachTodoGetsItsOwnId()
    {
        var a = await Create("""{"title":"A"}""");
        var b = await Create("""{"title":"B"}""");

        Assert.NotEqual(a.GetProperty("id").GetGuid(), b.GetProperty("id").GetGuid());
    }

    // --- GET /todos ------------------------------------------------------------------

    [Fact]
    public async Task List_IsEmptyInitially()
    {
        var res = await _client.GetAsync("/todos");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("[]", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task List_ReturnsTodosInCreationOrder()
    {
        foreach (var title in new[] { "c", "a", "b" })
        {
            await Create($$"""{"title":"{{title}}"}""");
        }

        Assert.Equal(["c", "a", "b"], await ListTitles());
    }

    [Fact]
    public async Task List_KeepsCreationOrder_AfterADelete()
    {
        // Dictionary po Remove použije uvolněný slot znovu → "d" by se objevilo místo "b".
        var ids = new Dictionary<string, string>();
        foreach (var title in new[] { "a", "b", "c" })
        {
            ids[title] = (await Create($$"""{"title":"{{title}}"}""")).GetProperty("id").GetString()!;
        }

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/todos/{ids["b"]}")).StatusCode);
        await Create("""{"title":"d"}""");

        Assert.Equal(["a", "c", "d"], await ListTitles());
    }

    [Fact]
    public async Task List_FiltersByDone()
    {
        await Create("""{"title":"open"}""");
        await Create("""{"title":"closed","done":true}""");

        Assert.Equal(["closed"], await ListTitles("?done=true"));
        Assert.Equal(["open"], await ListTitles("?done=false"));
        Assert.Equal(["open", "closed"], await ListTitles());
    }

    [Fact]
    public async Task List_PaginatesWithLimitAndOffset()
    {
        for (var i = 0; i < 5; i++)
        {
            await Create($$"""{"title":"t{{i}}"}""");
        }

        Assert.Equal(["t1", "t2"], await ListTitles("?limit=2&offset=1"));
        Assert.Equal(["t4"], await ListTitles("?limit=2&offset=4"));
        Assert.Empty(await ListTitles("?offset=10"));
    }

    [Fact]
    public async Task List_FiltersFirst_AndPaginatesSecond()
    {
        for (var i = 0; i < 6; i++)
        {
            await Create($$"""{"title":"t{{i}}","done":{{(i % 2 == 0 ? "true" : "false")}}}""");
        }

        Assert.Equal(["t2", "t4"], await ListTitles("?done=true&limit=2&offset=1"));
    }

    [Fact]
    public async Task List_HasADefaultPageSizeOf50()
    {
        for (var i = 0; i < 55; i++)
        {
            await Create($$"""{"title":"t{{i}}"}""");
        }

        Assert.Equal(50, (await ListTitles()).Length);
    }

    [Theory]
    [InlineData("?limit=0")]
    [InlineData("?limit=101")]
    [InlineData("?offset=-1")]
    [InlineData("?limit=abc")]
    [InlineData("?done=maybe")]
    public async Task List_RejectsInvalidQuery_With400ProblemDetails(string query)
    {
        AssertProblem(await _client.GetAsync("/todos" + query), HttpStatusCode.BadRequest);
    }

    // --- GET /todos/{id} ------------------------------------------------------------------

    [Fact]
    public async Task Get_ReturnsTheTodo()
    {
        var created = await Create("""{"title":"A","description":"d"}""");

        var res = await _client.GetAsync($"/todos/{created.GetProperty("id").GetString()}");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(created.GetRawText(), (await Body(res)).GetRawText());
    }

    [Fact]
    public async Task Get_UnknownId_Is404ProblemDetails()
    {
        AssertProblem(await _client.GetAsync($"/todos/{MissingId}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Get_MalformedId_Is404_FromTheRouteConstraint()
    {
        AssertProblem(await _client.GetAsync("/todos/not-a-guid"), HttpStatusCode.NotFound);
    }

    // --- PATCH /todos/{id} -------------------------------------------------------------------

    [Fact]
    public async Task Patch_ChangesOnlyTheSentFields()
    {
        var id = (await Create("""{"title":"A","description":"d"}""")).GetProperty("id").GetString();

        var res = await _client.PatchAsync($"/todos/{id}", Json("""{"done":true}"""));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var todo = await Body(res);
        Assert.Equal("A", todo.GetProperty("title").GetString());
        Assert.Equal("d", todo.GetProperty("description").GetString());
        Assert.True(todo.GetProperty("done").GetBoolean());
    }

    [Fact]
    public async Task Patch_WithNull_LeavesTheFieldAsItWas()
    {
        // V tomhle zadání null = „neměnit" (viz README: rozlišit null od chybějícího pole stojí extra práci).
        var id = (await Create("""{"title":"A","description":"d","done":true}""")).GetProperty("id").GetString();

        var todo = await Body(await _client.PatchAsync($"/todos/{id}", Json("""{"title":null,"description":null,"done":null}""")));

        Assert.Equal("A", todo.GetProperty("title").GetString());
        Assert.Equal("d", todo.GetProperty("description").GetString());
        Assert.True(todo.GetProperty("done").GetBoolean());
    }

    [Fact]
    public async Task Patch_TrimsWhitespaceAroundTitle()
    {
        var id = (await Create("""{"title":"A"}""")).GetProperty("id").GetString();

        var todo = await Body(await _client.PatchAsync($"/todos/{id}", Json("""{"title":"  B  "}""")));

        Assert.Equal("B", todo.GetProperty("title").GetString());
    }

    public static TheoryData<string> InvalidPatchBodies => new()
    {
        """{"title":""}""",
        """{"title":"   "}""",
        $$"""{"title":"{{new string('a', 201)}}"}""",
        $$"""{"description":"{{new string('a', 1001)}}"}""",
        """{"done":"yes"}""",
        """{"id":"8a6d62f0-0000-4000-8000-000000000000"}""",
        "not json",
    };

    [Theory]
    [MemberData(nameof(InvalidPatchBodies))]
    public async Task Patch_RejectsInvalidBody_With400ProblemDetails(string json)
    {
        var id = (await Create("""{"title":"A"}""")).GetProperty("id").GetString();

        AssertProblem(await _client.PatchAsync($"/todos/{id}", Json(json)), HttpStatusCode.BadRequest);
        Assert.Equal(["A"], await ListTitles());
    }

    [Fact]
    public async Task Patch_KeepsCreatedAt_AndMovesUpdatedAtForward()
    {
        var id = (await Create("""{"title":"A"}""")).GetProperty("id").GetString();
        _time.Advance(TimeSpan.FromMinutes(5));

        var todo = await Body(await _client.PatchAsync($"/todos/{id}", Json("""{"title":"B"}""")));

        Assert.Equal(Start, todo.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(Start.AddMinutes(5), todo.GetProperty("updatedAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Patch_WithEmptyBody_ChangesNoField()
    {
        var id = (await Create("""{"title":"A","description":"d"}""")).GetProperty("id").GetString();

        var res = await _client.PatchAsync($"/todos/{id}", Json("{}"));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var todo = await Body(res);
        Assert.Equal("A", todo.GetProperty("title").GetString());
        Assert.Equal("d", todo.GetProperty("description").GetString());
        Assert.False(todo.GetProperty("done").GetBoolean());
    }

    [Fact]
    public async Task Patch_UnknownId_Is404()
    {
        AssertProblem(await _client.PatchAsync($"/todos/{MissingId}", Json("""{"done":true}""")), HttpStatusCode.NotFound);
    }

    // --- DELETE /todos/{id} ------------------------------------------------------------------

    [Fact]
    public async Task Delete_Returns204WithEmptyBody_ThenGetIs404()
    {
        var id = (await Create("""{"title":"A"}""")).GetProperty("id").GetString();

        var res = await _client.DeleteAsync($"/todos/{id}");

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Empty(await res.Content.ReadAsByteArrayAsync());
        AssertProblem(await _client.GetAsync($"/todos/{id}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Delete_RemovesOnlyThatTodo()
    {
        var id = (await Create("""{"title":"A"}""")).GetProperty("id").GetString();
        await Create("""{"title":"B"}""");

        await _client.DeleteAsync($"/todos/{id}");

        Assert.Equal(["B"], await ListTitles());
    }

    [Fact]
    public async Task Delete_UnknownId_Is404()
    {
        AssertProblem(await _client.DeleteAsync($"/todos/{MissingId}"), HttpStatusCode.NotFound);
    }

    // --- aplikace jako celek ---------------------------------------------------------------------

    [Fact]
    public async Task EachAppInstance_HasItsOwnStorage()
    {
        await Create("""{"title":"A"}""");

        // Statický slovník by sdílely všechny aplikace (a všechny testy).
        await using var other = await StartApp(TimeProvider.System);
        var res = await other.GetTestClient().GetAsync("/todos");

        Assert.Equal("[]", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ConcurrentCreates_AreAllStored()
    {
        // Singleton obsluhuje requesty souběžně z thread poolu (žádný event loop jako v Node/Pythonu).
        var creates = Enumerable.Range(0, 100)
            .Select(i => _client.PostAsync("/todos", Json($$"""{"title":"t{{i}}"}""")));

        var responses = await Task.WhenAll(creates);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var titles = await ListTitles("?limit=100");
        Assert.Equal(100, titles.Distinct().Count());
    }
}
