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
{base_url}/api/football_matches?year={year}&team1={team}&page={page}
{base_url}/api/football_matches?year={year}&team2={team}&page={page}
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

```python
def total_goals(base_url: str, team: str, year: int, opener: Optional[OpenerDirector] = None) -> int
```

Raise an exception if any request fails or returns a non-200 status.

### Sample

For `team = "Barcelona"`, `year = 2011` the function returns `28`
(the test data is smaller — see the test file).

## Jak je to tady postavené

Na ostrém HackerRanku bys napsal `urllib.request.urlopen(url)` (nebo
`requests.get`) a base URL bys měl napevno `https://jsonmock.hackerrank.com`.
Tady jsou obě věci parametry kvůli testu:

- `urlopen(url)` je jen zkratka za „výchozí opener a jeho `.open(url)`". Funkce
  proto bere `opener` a volá `opener.open(url)`; když nepřijde, vyrobí si
  výchozí přes `urllib.request.build_opener()`.
- Test podstrčí opener s **falešným transportem**, který odpovídá jako
  jsonmock. Je to obdoba `httptest.Server` z Go verze a `MockTransport` z lekce
  F6: tvůj kód projde celou cestu URL → HTTP → JSON, jen bez sítě. Skutečnou
  síť test blokuje.

## Na co si dát pozor

- **Čísla jsou v JSONu jako stringy** (`"team1goals": "2"`) → `int(m["team1goals"])`.
  Go ti na to vrátí chybu z `Decode`; `json.load` ochotně vrátí `str` a spadne
  až sčítání (`int + str` je `TypeError`).
- Stránkování: `page = 1`, `while True:` a konec, když `page >= body["total_pages"]`.
  🧨 S `==` se pro `total_pages == 0` (tým nenalezen) nikdy nezastavíš. Test
  takový cyklus utne po 50 requestech.
- Query string skládej přes `urllib.parse.urlencode({"year": year, "team1": team, "page": page})`:
  escapuje hodnoty za tebe (`Real Madrid` → `Real+Madrid`, `&` → `%26`).
  🧨 URL s mezerou `http.client` odmítne (`InvalidURL`) a `replace(" ", "%20")`
  nestačí na `&`.
- Chyby: `opener.open` (stejně jako `urlopen`) na 4xx/5xx **sám vyhodí**
  `urllib.error.HTTPError`. Status kontrolovat nemusíš — na rozdíl od Go, kde
  `http.Get` na 500 chybu nevrátí. 🧨 Jen výjimku nespolkni: `except Exception: break`
  vrátí částečný součet a tváří se jako úspěch.
- `with opener.open(url, timeout=10) as resp:` je `defer resp.Body.Close()`,
  který se ale vykoná na konci **bloku**, ne funkce. V cyklu je proto v pořádku
  (v Go `defer` v cyklu ne). `json.load(resp)` čte rovnou z odpovědi.
- Totéž s `requests`, když na testu je: `resp = requests.get(url, params={…}, timeout=10)`,
  `resp.raise_for_status()` (⚠️ `requests` na 4xx/5xx sám nehází), `resp.json()`.

```bash
uv run pytest hackerrank/tasks/07-rest-api-pagination            # tvoje řešení
uv run pytest hackerrank/tasks/07-rest-api-pagination/solution   # vzorové řešení
```
