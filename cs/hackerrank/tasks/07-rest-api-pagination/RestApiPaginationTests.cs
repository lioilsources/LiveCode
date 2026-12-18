using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.WebUtilities;

public class RestApiPaginationTests
{
    private const string BaseUrl = "http://jsonmock.test";   // .test je rezervovaná doména; na síť se stejně nejde

    private sealed record Game(string Competition, int Year, string Round, string Team1, string Team2, string Goals1, string Goals2);

    private const string CL = "UEFA Champions League";

    private static readonly Game[] Fixtures =
    [
        new(CL, 2011, "GroupH", "Barcelona", "AC Milan", "2", "2"),
        new(CL, 2011, "GroupH", "Barcelona", "Viktoria Plzen", "2", "0"),
        new(CL, 2011, "GroupH", "BATE Borisov", "Barcelona", "0", "5"),
        new(CL, 2011, "GroupH", "AC Milan", "Barcelona", "2", "3"),
        new(CL, 2011, "GroupH", "Viktoria Plzen", "Barcelona", "0", "4"),
        new(CL, 2011, "R16", "Bayer Leverkusen", "Barcelona", "1", "3"),
        new(CL, 2011, "R16", "Barcelona", "Bayer Leverkusen", "7", "1"),
        new(CL, 2011, "QF", "AC Milan", "Barcelona", "0", "0"),
        new(CL, 2011, "QF", "Barcelona", "AC Milan", "3", "1"),
        new(CL, 2011, "SF", "Chelsea", "Barcelona", "1", "0"),
        new(CL, 2011, "SF", "Barcelona", "Chelsea", "2", "2"),
        new(CL, 2012, "GroupG", "Barcelona", "Spartak Moskva", "3", "2"),                       // jiný rok
        new(CL, 2011, "GroupA", "Real Madrid", "Lyon", "4", "0"),                               // jiný tým
        new("English Premier League", 2011, "R1", "Brighton & Hove Albion", "Chelsea", "1", "3"),
    ];

    // Barcelona 2011: team1 = 2+2+7+3+2 = 16, team2 = 5+3+4+3+0+0 = 15 → 31
    private const int Barcelona2011 = 31;

    /// <summary>Falešný transport: chová se jako jsonmock.hackerrank.com, bez sítě.
    /// Obdoba `httptest.Server` z Go verze a `MockTransport` z Python verze úlohy.</summary>
    private sealed class FakeApi(int perPage, int? failOnRequest = null) : HttpMessageHandler
    {
        public List<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var uri = request.RequestUri!;
            Urls.Add(uri.AbsoluteUri);
            if (Urls.Count > 50)
                throw new InvalidOperationException("přes 50 requestů — nekonečné stránkování? (total_pages může být 0)");
            if (Urls.Count == failOnRequest)
                return Respond(HttpStatusCode.InternalServerError, new { error = "boom" });
            if (uri.AbsolutePath != "/api/football_matches")
                return Respond(HttpStatusCode.NotFound, new { error = "not found" });

            var q = QueryHelpers.ParseQuery(uri.Query);   // dekóduje %20, %26 i +
            int year = q.TryGetValue("year", out var y) && int.TryParse(y.ToString(), out var yv) ? yv : 0;
            int page = q.TryGetValue("page", out var p) && int.TryParse(p.ToString(), out var pv) ? Math.Max(1, pv) : 1;
            var rows = Fixtures
                .Where(m => m.Year == year)
                .Where(m => !q.TryGetValue("team1", out var t1) || m.Team1 == t1.ToString())
                .Where(m => !q.TryGetValue("team2", out var t2) || m.Team2 == t2.ToString())
                .ToList();

            return Respond(HttpStatusCode.OK, new
            {
                page,
                per_page = perPage,
                total = rows.Count,
                total_pages = (rows.Count + perPage - 1) / perPage,
                data = rows.Skip((page - 1) * perPage).Take(perPage).Select(m => new
                {
                    competition = m.Competition,
                    year = m.Year,
                    round = m.Round,
                    team1 = m.Team1,
                    team2 = m.Team2,
                    team1goals = m.Goals1,   // záměrně string — tak to vrací jsonmock
                    team2goals = m.Goals2,
                }),
            });
        }

        private static Task<HttpResponseMessage> Respond(HttpStatusCode status, object payload) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
            });
    }

    [Fact]
    public async Task AllPagesForBothSides()
    {
        var api = new FakeApi(perPage: 2);

        var got = await Result.getTotalGoals(new HttpClient(api), BaseUrl, "Barcelona", 2011);

        Assert.True(got == Barcelona2011, $"čekám {Barcelona2011}, bylo {got} — prošel jsi VŠECHNY stránky pro team1 i team2? " +
            "(total_pages bez [JsonPropertyName(\"total_pages\")] zůstane 0 a skončíš po první stránce)");
        // team1: 5 zápasů → 3 stránky; team2: 6 zápasů → 3 stránky
        Assert.True(api.Urls.Count == 6, $"čekám 6 requestů (3 stránky team1 + 3 stránky team2), bylo jich {api.Urls.Count}");
    }

    [Fact]
    public async Task SinglePage()
    {
        var api = new FakeApi(perPage: 100);

        var got = await Result.getTotalGoals(new HttpClient(api), BaseUrl, "Barcelona", 2011);

        Assert.Equal(Barcelona2011, got);
        Assert.True(api.Urls.Count == 2, $"u total_pages = 1 nesmíš volat page=2; requestů bylo {api.Urls.Count}");
    }

    [Fact]
    public async Task UnknownTeamHasZeroPages()
    {
        var api = new FakeApi(perPage: 2);

        var got = await Result.getTotalGoals(new HttpClient(api), BaseUrl, "Sparta Praha", 2011);

        Assert.Equal(0, got);
        Assert.True(api.Urls.Count == 2,
            $"total_pages = 0: jedna stránka pro team1, jedna pro team2 a konec; requestů bylo {api.Urls.Count}");
    }

    [Theory]
    [InlineData("Real Madrid", 4)]                // mezeru Uri escapuje sám…
    [InlineData("Brighton & Hove Albion", 1)]     // …& ne: bez Uri.EscapeDataString server uvidí team1=Brighton
    public async Task TeamNameIsEscaped(string team, int want)
    {
        var api = new FakeApi(perPage: 2);

        var got = await Result.getTotalGoals(new HttpClient(api), BaseUrl, team, 2011);

        Assert.True(got == want, $"čekám {want}, bylo {got} — escapuješ jméno týmu v URL? Poslední URL: {api.Urls.LastOrDefault()}");
    }

    [Theory]
    [InlineData(1)]   // hned první request
    [InlineData(2)]   // druhá stránka: `catch { break; }` by tady vrátilo částečný součet
    public async Task Http500IsAnError(int failOnRequest)
    {
        var api = new FakeApi(perPage: 2, failOnRequest);

        // GetAsync na 500 NEHÁZÍ — potřebuješ EnsureSuccessStatusCode(), nebo GetFromJsonAsync
        await Assert.ThrowsAsync<HttpRequestException>(
            () => Result.getTotalGoals(new HttpClient(api), BaseUrl, "Barcelona", 2011));
    }

    [Fact]
    public async Task CancellationTokenIsPassedOn()
    {
        var api = new FakeApi(perPage: 2);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // bez předaného ct by request normálně proběhl
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Result.getTotalGoals(new HttpClient(api), BaseUrl, "Barcelona", 2011, cts.Token));
    }
}
