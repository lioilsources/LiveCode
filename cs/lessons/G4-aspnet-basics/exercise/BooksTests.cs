// Books CRUD přes HTTP (TestServer) a pár unit testů service bez HTTP.
// Každý test dostane čerstvou appku z App.Build(), takže si testy nevidí do dat.
using System.Net;
using System.Text;
using System.Text.Json;

public class BooksTests : IAsyncLifetime
{
    const string Dune = """{"title":"Dune","author":"Frank Herbert","isbn":"9780441013593","year":1965}""";
    const string DuneOut = """{"id":1,"title":"Dune","author":"Frank Herbert","isbn":"9780441013593","year":1965,"tags":[]}""";
    const string Hyperion = """{"title":"Hyperion","author":"Dan Simmons","isbn":"9780553283686","year":1989,"tags":["sci-fi","classic"]}""";
    const string HyperionOut = """{"id":2,"title":"Hyperion","author":"Dan Simmons","isbn":"9780553283686","year":1989,"tags":["sci-fi","classic"]}""";

    WebApplication _app = null!;
    HttpClient _client = null!;

    public async Task InitializeAsync() => (_app, _client) = await Start();

    public async Task DisposeAsync() => await _app.DisposeAsync();

    static async Task<(WebApplication, HttpClient)> Start(Action<WebApplicationBuilder>? extra = null)
    {
        var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            extra?.Invoke(b);
        });
        await app.StartAsync();
        return (app, app.GetTestClient());
    }

    static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    Task<HttpResponseMessage> Post(string json) => _client.PostAsync("/books", Json(json));
    Task<HttpResponseMessage> Patch(string url, string json) => _client.PatchAsync(url, Json(json));
    Task<string> Body(string url) => _client.GetStringAsync(url);

    async Task Seed()
    {
        Assert.Equal(HttpStatusCode.Created, (await Post(Dune)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await Post(Hyperion)).StatusCode);
    }

    static async Task<string?> Detail(HttpResponseMessage res)
    {
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        return (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("detail").GetString();
    }

    // --- POST /books ---------------------------------------------------------

    [Fact]
    public async Task Create_Returns201_WithLocation_IdsFrom1_AndDefaultTags()
    {
        var first = await Post(Dune);
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal("/books/1", first.Headers.Location?.ToString());
        Assert.Equal(DuneOut, await first.Content.ReadAsStringAsync());

        var second = await Post(Hyperion);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(HyperionOut, await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_WithExistingIsbn_Is409()
    {
        await Post(Dune);
        var res = await Post("""{"title":"Dune (reprint)","author":"Frank Herbert","isbn":"9780441013593","year":1965}""");

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("isbn 9780441013593 already exists", await Detail(res));
        Assert.Equal($"[{DuneOut}]", await Body("/books"));
    }

    [Theory]
    [InlineData("prázdný title", """{"title":"","author":"A","isbn":"9780441013593","year":1965}""")]
    [InlineData("chybí author", """{"title":"Dune","isbn":"9780441013593","year":1965}""")]
    [InlineData("isbn není 13 číslic", """{"title":"Dune","author":"A","isbn":"978-0441013593","year":1965}""")]
    [InlineData("year není celé číslo", """{"title":"Dune","author":"A","isbn":"9780441013593","year":1965.5}""")]
    [InlineData("year pod 1450", """{"title":"Dune","author":"A","isbn":"9780441013593","year":1200}""")]
    [InlineData("year jako string: web default JSON by ho převedl, chce to NumberHandling.Strict", """{"title":"Dune","author":"A","isbn":"9780441013593","year":"1965"}""")]
    [InlineData("tags nejsou seznam stringů", """{"title":"Dune","author":"A","isbn":"9780441013593","year":1965,"tags":[1,2]}""")]
    [InlineData("pole navíc: bez JsonUnmappedMemberHandling.Disallow tiše zmizí", """{"title":"Dune","author":"A","isbn":"9780441013593","year":1965,"price":10}""")]
    [InlineData("rozbitý JSON", """{"title":""")]
    public async Task Create_RejectsInvalidBody(string label, string json)
    {
        var res = await Post(json);
        Assert.True(res.StatusCode == HttpStatusCode.BadRequest, $"{label}: čekám 400, přišlo {(int)res.StatusCode}");
        Assert.Equal("[]", await Body("/books")); // nevalidní kniha se nesmí uložit
    }

    [Theory]
    [InlineData(200, HttpStatusCode.Created)]
    [InlineData(201, HttpStatusCode.BadRequest)]
    public async Task Create_TitleLength_IsLimitedTo200(int length, HttpStatusCode expected)
    {
        var res = await Post($$"""{"title":"{{new string('x', length)}}","author":"A","isbn":"9780441013593","year":1965}""");
        Assert.Equal(expected, res.StatusCode);
    }

    [Fact]
    public async Task Create_ValidationErrors_AreProblemDetails_KeyedByProperty()
    {
        var res = await Post("""{"title":"","author":"A","isbn":"1","year":1200}""");

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var errors = (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal(["Isbn", "Title", "Year"], errors.EnumerateObject().Select(p => p.Name).Order().ToArray());
    }

    // --- GET -----------------------------------------------------------------

    [Fact]
    public async Task List_ReturnsBooksInInsertionOrder()
    {
        await Seed();
        Assert.Equal($"[{DuneOut},{HyperionOut}]", await Body("/books"));
    }

    [Fact]
    public async Task List_FiltersByAuthor_CaseInsensitively()
    {
        await Seed();
        Assert.Equal($"[{HyperionOut}]", await Body("/books?author=dan%20simmons"));
        Assert.Equal("[]", await Body("/books?author=nobody"));
    }

    [Fact]
    public async Task GetOne()
    {
        await Seed();
        Assert.Equal(DuneOut, await Body("/books/1"));
    }

    [Fact]
    public async Task GetUnknown_Is404_WithProblemDetail()
    {
        await Seed();
        var res = await _client.GetAsync("/books/99");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal("book 99 not found", await Detail(res));
    }

    [Fact]
    public async Task GetNonNumericId_Is404_BecauseOfRouteConstraint()
    {
        await Seed();
        // bez {id:int} by routa sedla a binding "abc" → int skončil na 400
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/books/abc")).StatusCode);
    }

    // --- PATCH /books/{id} ---------------------------------------------------

    [Fact]
    public async Task Patch_ChangesOnlyTheSentFields()
    {
        await Seed();
        const string expected = """{"id":1,"title":"Dune","author":"Frank Herbert","isbn":"9780441013593","year":1966,"tags":["desert"]}""";

        var res = await Patch("/books/1", """{"year":1966,"tags":["desert"]}""");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(expected, await res.Content.ReadAsStringAsync());

        Assert.Equal(expected, await Body("/books/1"));
        Assert.Equal(HyperionOut, await Body("/books/2"));
    }

    [Fact]
    public async Task Patch_CannotOverwriteTheId()
    {
        await Seed();
        Assert.Equal(HttpStatusCode.BadRequest, (await Patch("/books/1", """{"id":5}""")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/books/5")).StatusCode);
    }

    [Theory]
    [InlineData("""{"year":"x"}""")]
    [InlineData("""{"year":"1966"}""")]
    [InlineData("""{"year":3000}""")]
    [InlineData("""{"title":""}""")]
    [InlineData("""{"isbn":"123"}""")]
    public async Task Patch_ValidatesTheFieldsThatArePresent(string json)
    {
        await Seed();
        Assert.Equal(HttpStatusCode.BadRequest, (await Patch("/books/1", json)).StatusCode);
        Assert.Equal(DuneOut, await Body("/books/1"));
    }

    [Fact]
    public async Task Patch_WithIsbnOfAnotherBook_Is409()
    {
        await Seed();
        var res = await Patch("/books/1", """{"isbn":"9780553283686"}""");
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal(DuneOut, await Body("/books/1"));
    }

    [Fact]
    public async Task Patch_WithItsOwnIsbn_IsNotAConflict()
    {
        await Seed();
        var res = await Patch("/books/1", """{"isbn":"9780441013593","year":1966}""");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(1966, (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("year").GetInt32());
    }

    [Fact]
    public async Task Patch_UnknownBook_Is404()
    {
        await Seed();
        Assert.Equal(HttpStatusCode.NotFound, (await Patch("/books/99", """{"year":2000}""")).StatusCode);
    }

    [Fact]
    public async Task Patch_WithExplicitNull_DoesNotCorruptTheBook()
    {
        await Seed();
        var res = await Patch("/books/1", """{"title":null}""");

        Assert.True(res.StatusCode is HttpStatusCode.OK or HttpStatusCode.BadRequest,
            $"explicitní null: buď ignoruj (200), nebo odmítni (400); přišlo {(int)res.StatusCode}");
        Assert.Equal(DuneOut, await Body("/books/1")); // v úložišti nesmí zůstat title=null
    }

    // --- DELETE /books/{id} --------------------------------------------------

    [Fact]
    public async Task Delete_Returns204_ThenNotFound()
    {
        await Post(Dune);

        var res = await _client.DeleteAsync("/books/1");
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal("", await res.Content.ReadAsStringAsync()); // 204 nemá tělo

        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/books/1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync("/books/1")).StatusCode);
    }

    [Fact]
    public async Task IsbnIsFreeAfterDelete_AndIdsAreNotRecycled()
    {
        await Post(Dune);
        await _client.DeleteAsync("/books/1");

        var res = await Post(Dune);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        // Count + 1 by tu vrátilo zase 1
        Assert.Equal(2, (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32());
    }

    // --- DI, lifetime a souběh -----------------------------------------------

    [Fact]
    public async Task State_IsSharedBetweenRequests_ButNotBetweenApps()
    {
        await Post(Dune);
        Assert.Equal($"[{DuneOut}]", await Body("/books")); // AddScoped by tu vrátil []

        var (other, otherClient) = await Start();
        await using var _ = other;
        Assert.Equal("[]", await otherClient.GetStringAsync("/books")); // static stav by prosakoval
    }

    [Fact]
    public async Task Service_CanBeReplacedThroughConfigure()
    {
        var stub = new BooksService();
        stub.Create(new BookCreate("Hyperion", "Dan Simmons", "9780553283686", 1989));

        var (app, client) = await Start(b => b.Services.AddSingleton(stub));
        await using var _ = app;

        var books = await client.GetFromJsonAsync<JsonElement>("/books");
        Assert.Equal(["Hyperion"], books.EnumerateArray().Select(b => b.GetProperty("title").GetString()!).ToArray());
    }

    [Fact]
    public async Task Graph_PassesScopeValidation()
    {
        var (app, client) = await Start(b => b.Host.UseDefaultServiceProvider(o =>
        {
            o.ValidateScopes = true;
            o.ValidateOnBuild = true;
        }));
        await using var _ = app;
        Assert.Equal("[]", await client.GetStringAsync("/books"));
    }

    [Fact]
    public async Task ConcurrentCreates_GetUniqueIds()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 50).Select(i =>
            Post($$"""{"title":"Book {{i}}","author":"A","isbn":"{{9780000000000L + i}}","year":2000}""")));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var ids = new List<int>();
        foreach (var r in responses)
            ids.Add((await r.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt32());
        Assert.Equal(Enumerable.Range(1, 50), ids.Order());
    }

    [Fact]
    public async Task ConcurrentCreatesOfSameIsbn_OnlyOneWins()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, 20).Select(_ => Post(Dune)));

        // kontrola ISBN a zápis bez zámku: dva requesty projdou kontrolou zároveň
        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(19, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    // --- service bez HTTP ----------------------------------------------------

    [Fact]
    public void Service_WorksWithoutHttp()
    {
        var service = new BooksService();
        var book = service.Create(new BookCreate("Dune", "Frank Herbert", "9780441013593", 1965));

        Assert.Equal(1, book.Id);
        Assert.Empty(book.Tags);
        Assert.Same(book, service.Find(book.Id));
        Assert.Equal([book], service.FindAll());
        Assert.Null(service.Find(42));
        Assert.Null(service.Update(42, new BookUpdate(Year: 2000)));
        Assert.False(service.Remove(42));

        var conflict = Assert.Throws<IsbnConflictException>(() =>
            service.Create(new BookCreate("Copy", "X", "9780441013593", 2000)));
        Assert.Equal("isbn 9780441013593 already exists", conflict.Message);
    }
}
