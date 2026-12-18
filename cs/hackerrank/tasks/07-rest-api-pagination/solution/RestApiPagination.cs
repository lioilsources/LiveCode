using System.Text.Json.Serialization;

class Result
{
    /// <summary>Sečte góly týmu team v roce year jako team1 i team2 přes všechny stránky
    /// API na baseUrl (viz README). Selhání requestu nebo odpověď 4xx/5xx nechá propadnout
    /// jako výjimku (HttpRequestException).
    ///
    /// HTTP volej přes předaný `http` — test do něj podstrčí falešný HttpMessageHandler
    /// (obdoba httptest.Server), na síť se nejde. `ct` předávej dál do každého volání.</summary>
    public static async Task<int> getTotalGoals(HttpClient http, string baseUrl, string team, int year, CancellationToken ct = default)
    {
        int total = 0;
        foreach (var side in (string[])["team1", "team2"])
        {
            for (int page = 1; ; page++)
            {
                // EscapeDataString: "Brighton & Hove Albion" → Brighton%20%26%20Hove%20Albion
                var url = $"{baseUrl}/api/football_matches?year={year}&{side}={Uri.EscapeDataString(team)}&page={page}";
                // GetFromJsonAsync: 4xx/5xx → HttpRequestException samo; JSON čte s JsonSerializerOptions.Web
                // (case-insensitive názvy, čísla i ze stringů "2")
                var body = await http.GetFromJsonAsync<MatchPage>(url, ct)
                    ?? throw new InvalidOperationException("API vrátilo null");
                foreach (var m in body.Data)
                    total += side == "team1" ? m.Team1Goals : m.Team2Goals;
                if (page >= body.TotalPages) break;   // `>=`, ne `==`: neznámý tým má total_pages 0
            }
        }
        return total;
    }
}

record MatchPage(
    int Page,
    [property: JsonPropertyName("total_pages")] int TotalPages,   // snake_case — case-insensitive shoda na to nestačí
    List<FootballMatch> Data);

record FootballMatch(string Team1, string Team2, int Team1Goals, int Team2Goals);   // góly jsou v JSONu "2" (string)
