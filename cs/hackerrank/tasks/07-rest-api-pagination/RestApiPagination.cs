// Hodí se: HttpClient.GetFromJsonAsync<T>, Uri.EscapeDataString, records,
// [JsonPropertyName("...")] z System.Text.Json.Serialization.

class Result
{
    /// <summary>Sečte góly týmu team v roce year jako team1 i team2 přes všechny stránky
    /// API na baseUrl (viz README). Selhání requestu nebo odpověď 4xx/5xx nechá propadnout
    /// jako výjimku (HttpRequestException).
    ///
    /// HTTP volej přes předaný `http` — test do něj podstrčí falešný HttpMessageHandler
    /// (obdoba httptest.Server), na síť se nejde. `ct` předávej dál do každého volání.</summary>
    public static Task<int> getTotalGoals(HttpClient http, string baseUrl, string team, int year, CancellationToken ct = default)
    {
        throw new NotImplementedException("TODO");
    }
}
