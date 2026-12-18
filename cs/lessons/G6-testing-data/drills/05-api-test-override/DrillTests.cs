using System.Net;

// Fake, který test podstrčí místo skutečného repozitáře. Má předem jednu poznámku (id 7).
public sealed class FakeNotesRepository : INotesRepository
{
    public Dictionary<int, Note> Notes { get; } = new() { [7] = new Note(7, "seeded in the fake") };
    public List<string> Added { get; } = [];

    public Note Add(string title)
    {
        Added.Add(title);
        var note = new Note(100 + Added.Count, title);
        Notes[note.Id] = note;
        return note;
    }

    public Note? Get(int id) => Notes.GetValueOrDefault(id);
}

public class DrillTests
{
    private static async Task<(WebApplication App, HttpClient Client)> StartAsync(FakeNotesRepository? fake = null)
    {
        var app = App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Logging.ClearProviders();
            if (fake is not null)
                b.Services.AddSingleton<INotesRepository>(fake);   // poslední registrace vyhrává
        });
        await app.StartAsync();
        return (app, app.GetTestClient());
    }

    // --- s podstrčeným fakem -----------------------------------------------------

    [Fact]
    public async Task Get_ReadsFromTheOverriddenRepository()
    {
        var (app, client) = await StartAsync(new FakeNotesRepository());
        await using var _ = app;

        var res = await client.GetAsync("/notes/7");

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);   // 404? configure se volá PŘED tvými registracemi
        Assert.Equal(new Note(7, "seeded in the fake"), await res.Content.ReadFromJsonAsync<Note>());
    }

    [Fact]
    public async Task Post_WritesToTheOverriddenRepository()
    {
        var fake = new FakeNotesRepository();
        var (app, client) = await StartAsync(fake);
        await using var _ = app;

        var res = await client.PostAsJsonAsync("/notes", new { title = "buy milk" });

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        Assert.Equal("/notes/101", res.Headers.Location?.ToString());
        Assert.Equal(new Note(101, "buy milk"), await res.Content.ReadFromJsonAsync<Note>());
        Assert.Equal(["buy milk"], fake.Added);
    }

    [Fact]
    public async Task Post_InvalidBody_Is400AndNeverReachesTheRepository()
    {
        var fake = new FakeNotesRepository();
        var (app, client) = await StartAsync(fake);
        await using var _ = app;

        var empty = await client.PostAsJsonAsync("/notes", new { title = "" });
        var tooLong = await client.PostAsJsonAsync("/notes", new { title = new string('x', 101) });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);   // 201? Chybí AddValidation(), nebo NoteIn není public.
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Empty(fake.Added);
    }

    // --- s výchozím in-memory repozitářem ---------------------------------------

    [Fact]
    public async Task DefaultApp_PostThenGet()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        var created = await client.PostAsJsonAsync("/notes", new { title = "first" });
        var res = await client.GetAsync("/notes/1");

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("/notes/1", created.Headers.Location?.ToString());
        Assert.Equal(new Note(1, "first"), await res.Content.ReadFromJsonAsync<Note>());
    }

    [Fact]
    public async Task DefaultApp_UnknownId_Is404()
    {
        var (app, client) = await StartAsync();
        await using var _ = app;

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/notes/999")).StatusCode);
    }

    [Fact]
    public async Task TwoApps_DoNotShareNotes()
    {
        var (first, firstClient) = await StartAsync();
        await using var _ = first;
        var (second, secondClient) = await StartAsync();
        await using var __ = second;

        await firstClient.PostAsJsonAsync("/notes", new { title = "only in first" });
        var res = await secondClient.GetAsync("/notes/1");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);   // 200? Úložiště je static, nebo sdílená instance.
    }

    [Fact]
    public void InMemoryRepository_StartsAtOne_PerInstance()
    {
        var a = new InMemoryNotesRepository();
        var b = new InMemoryNotesRepository();

        Assert.Equal(new Note(1, "a"), a.Add("a"));
        Assert.Equal(new Note(1, "b"), b.Add("b"));
        Assert.Null(a.Get(2));
    }
}
