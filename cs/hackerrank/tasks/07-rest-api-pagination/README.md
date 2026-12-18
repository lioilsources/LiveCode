# Task 07 — REST API: total goals by a team

**Časový limit: 20 minut** · HackerRank *„REST API" (backend)* · vzor: stránkované volání + JSON ·
[Go verze](../../../../hackerrank/tasks/07-rest-api-pagination/README.md)

Tenhle typ úlohy HackerRank dává na backendové pozice velmi často. Není to
algoritmus, je to „umíš zavolat HTTP, projít všechny stránky a nesplést se
v JSONu".

## Zadání

In this challenge, the REST API contains information about football matches.
Given a team name and a year, compute the **total number of goals** the team
scored in that year, both as home team (`team1`) and as away team (`team2`).

To access the collection of matches, perform HTTP GET requests to

```
{baseUrl}/api/football_matches?year={year}&team1={team}&page={page}
{baseUrl}/api/football_matches?year={year}&team2={team}&page={page}
```

The response is a JSON object:

```json
{
  "page": 1,
  "per_page": 10,
  "total": 25,
  "total_pages": 3,
  "data": [
    {
      "competition": "UEFA Champions League",
      "year": 2011,
      "round": "GroupH",
      "team1": "Barcelona",
      "team2": "AC Milan",
      "team1goals": "2",
      "team2goals": "2"
    }
  ]
}
```

- `page` — the current page, `total_pages` — number of pages, `data` — matches on this page.
- The data is **paginated**: you must request every page.
- Use `team1goals` when the team is `team1` and `team2goals` when the team is `team2`.

```csharp
public static Task<int> getTotalGoals(HttpClient http, string baseUrl, string team, int year, CancellationToken ct = default)
```

Throw an exception if any request fails or returns a non-success status.

### Sample

For `team = "Barcelona"`, `year = 2011` the function returns `28`
(the test data is smaller — see the test file).

## Jak je to tady postavené

Na HackerRanku bývá C# stub REST úlohy **synchronní**, typicky
`public static int getTotalGoals(string team, int year)`, a base URL
`https://jsonmock.hackerrank.com` píšeš napevno. Tady je funkce `async`
a `HttpClient` i base URL jsou parametry kvůli testu:

- Test vyrobí `new HttpClient(new FakeApi(...))`. `FakeApi` je
  `HttpMessageHandler` — spodní vrstva `HttpClient`u, která jinak posílá bajty
  po síti — a odpovídá jako jsonmock. Obdoba `httptest.Server` z Go verze:
  tvůj kód projde celou cestu URL → HTTP → JSON, jen bez sítě. Stejný vzor
  použiješ v testech služeb, které volají cizí API.
- Ve synchronním stubu na HackerRanku zavoláš async kód přes
  `.GetAwaiter().GetResult()`. V konzolové aplikaci nehrozí deadlock (není tu
  `SynchronizationContext`), a na rozdíl od `.Result` ti nezabalí výjimku do
  `AggregateException`. Druhá cesta je synchronní `http.Send(request)`.
- `HttpClient` si na HackerRanku vyrob jednou (`static readonly`), ne
  `using var http = new HttpClient()` v cyklu — v produkci tím vyčerpáš sockety.

## Na co si dát pozor

- **Čísla jsou v JSONu jako stringy** (`"team1goals": "2"`).
  `JsonSerializer.Deserialize<T>(json)` s výchozími options na `int` vlastnosti
  hodí `JsonException`. `GetFromJsonAsync` / `ReadFromJsonAsync` používají
  `JsonSerializerOptions.Web`: názvy bez ohledu na velikost písmen a čísla
  i ze stringů. Proto je jednodušší než ruční `Deserialize`.
- 🧨 **`total_pages` tiše zůstane 0.** Case-insensitive shoda spáruje
  `team1goals` s `Team1Goals`, ale `total_pages` s `TotalPages` ne
  (podtržítko). Chybějící vlastnost není chyba, jen výchozí hodnota → po
  první stránce skončíš a vrátíš částečný součet. Fix:
  `[property: JsonPropertyName("total_pages")] int TotalPages` (nebo
  `PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower` — ta ale z `Team1Goals`
  udělá `team1_goals` a góly tiše vyjdou 0). Ruční `Deserialize` bez options
  je ještě horší: case-sensitive, takže nespáruje vůbec nic.
- Stránkování: `for (int page = 1; ; page++)` a konec, když `page >= body.TotalPages`.
  🧨 S `==` se pro `total_pages == 0` (tým nenalezen) nikdy nezastavíš. Test
  takový cyklus utne po 50 requestech.
- **Escapování:** `Uri.EscapeDataString(team)`. 🧨 Mezeru ti `Uri` opraví sám
  (`%20`), takže „Real Madrid" projde i bez escapování a ty si chyby nevšimneš.
  `&` ale ukončí parametr: z `team1=Brighton & Hove Albion` server uvidí
  `team1=Brighton `.
- **Chyby:** `GetFromJsonAsync` na 4xx/5xx sám hodí `HttpRequestException`.
  🧨 `GetAsync` **nehází** (stejně jako Go `http.Get`) — potřebuješ
  `resp.EnsureSuccessStatusCode()`. A výjimku nespolkni: `catch { break; }`
  vrátí částečný součet a tváří se jako úspěch.
- `CancellationToken` předávej do každého volání (`GetFromJsonAsync(url, ct)`).
  Je to `context.Context` z Go a interviewer se na něj dívá. Test to ověří
  předem zrušeným tokenem.
- `HttpResponseMessage` je `IDisposable`; s `GetAsync` piš
  `using var resp = await http.GetAsync(url, ct);` (≈ `defer resp.Body.Close()`).

```bash
dotnet test hackerrank/tasks/07-rest-api-pagination            # tvoje řešení
dotnet test hackerrank/tasks/07-rest-api-pagination/solution   # vzorové řešení
```
