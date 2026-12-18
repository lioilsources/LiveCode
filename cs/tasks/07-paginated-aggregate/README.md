# Task 07 — Stránkované REST API + agregace (`HttpClient`)

**Časový limit: 15 minut** · `HttpClient` + `Parallel.ForEachAsync` · vzor: HackerRank „REST API" otázka, TS a Python úloha 07

## Zadání

API vrací objednávky všech zákazníků stránkovaně:

```
GET orders?page={page}
```

```json
{
  "page": 1, "perPage": 3, "total": 11, "totalPages": 4,
  "data": [ { "id": 1, "customer": "Acme Corp", "amount": "10.10", "status": "paid" } ]
}
```

Recordy `Order` a `OrdersPage` jsou v kostře připravené. Doplň:

```csharp
public static long ToCents(string amount)

public static Task<Dictionary<string, long>> TotalByCustomerAsync(
    HttpClient client,        // BaseAddress už má nastavenou, včetně cesty: "http://api.test/v1/"
    int maxConcurrency,
    CancellationToken ct = default)  // zákazník → součet v centech
```

- Nejdřív stránka 1 (teprve z ní víš `totalPages`), pak stránky `2 … totalPages`
  **souběžně**, nejvýš `maxConcurrency` requestů naráz. Každou stránku právě jednou.
  `maxConcurrency < 1` → `ArgumentOutOfRangeException`, žádný request.
- Request je **relativní** k `BaseAddress`: `orders?page=N`.
- Sečti `amount` objednávek se `status == "paid"` **po zákaznících**. Zákazník
  bez zaplacené objednávky ve výsledku není.
- Výsledek v **centech** jako `long`. `amount` je string: `"10.10"`, `"5"`, `"1.5"`,
  `"-2.05"`. Formát: volitelné `-`, číslice `0-9`, volitelně `.` a 1–2 číslice.
  **Žádný `double`.** Cokoli jiného (`"abc"`, `"1.234"`, `""`, `"1,000"`, `" 5"`, `"+5"`)
  → `FormatException`. Výsledek nesmí záviset na kultuře vlákna.
- `totalPages: 0` → prázdný slovník po **jednom** requestu.
- Non-2xx odpověď → `HttpRequestException` (se `StatusCode`), ne částečný součet.
  Síťová chyba projde volajícímu beze změny.
- `ct` jde do každého requestu; zrušení ukončí i rozběhnuté requesty a metoda
  skončí `OperationCanceledException`.

```bash
dotnet test tasks/07-paginated-aggregate
dotnet test tasks/07-paginated-aggregate/solution
```

## Co interviewer sleduje

- **`HttpClient` na 4xx/5xx nehází**, stejně jako `fetch` a Go `http.Client`.
  Bez `response.EnsureSuccessStatusCode()` ti 500 spadne až na parsování těla,
  nebo vrátíš tichý částečný součet. Nejčastější chyba.
- Peníze ne jako `double`: `(long)(19.99 * 100) == 1998`. Centy v `long`, nebo
  `decimal` (128bit desítkový, na peníze stavěný).
- 🧨 Kultura: `decimal.Parse("10.10")` na stroji s `cs-CZ` hodí `FormatException`
  (desetinná čárka) a `decimal.Parse("1,000", CultureInfo.InvariantCulture)` je
  tisíc. Parsování dat zvenku vždy s `CultureInfo.InvariantCulture` a s
  přesným formátem — `NumberStyles.Number` toleruje mezery, znaménko `+` i oddělovače tisíců.
- 🧨 Regex v .NET: `\d` bere **všechny** Unicode číslice (arabské „١٢" projde)
  a `$` projde i před koncovým `\n`. Na validaci `[0-9]` a `\z`.
  `[GeneratedRegex]` (.NET 7+) zkompiluje regex při buildu.
- 🧨 `BaseAddress` + relativní cesta: `"orders"` k `http://api.test/v1/` →
  `/v1/orders`, ale `"/orders"` → `/orders` (lomítko na začátku = od kořene) a
  `BaseAddress` bez koncového `/` zahodí poslední segment. Klasika na půl hodiny ladění.
- `Parallel.ForEachAsync` s `MaxDegreeOfParallelism` = pool z úlohy 02 v knihovně:
  první chyba zruší token ostatním a vyletí ven (původní výjimka, ne `AggregateException`).
  `Parallel.ForEach` (bez `Async`) na async lambdu je bug — vrátí se hned, `async void`.
- Sčítání až po stažení všech stránek: žádný sdílený `Dictionary` mezi vlákny
  (`Dictionary` není thread-safe), žádný částečný výsledek při chybě.
- Timeout: `HttpClient.Timeout` je default **100 s** na request (Go `http.Client{}`
  nemá žádný). Deadline na celou operaci = token od volajícího
  (`CancelAfter`, ≈ `context.WithTimeout`).
- `HttpClient` dostáváš zvenku: v aplikaci z `IHttpClientFactory`
  (`AddHttpClient<T>()`), ne `new HttpClient()` na každý request (vyčerpané sockety,
  zastaralé DNS). V testu `HttpMessageHandler` místo sítě (≈ `httptest.Server`).
- Data zvenku deserializuješ do recordu (`ReadFromJsonAsync<OrdersPage>`), ne
  `JsonDocument` a `["data"][0]["amount"]` s nadějí.

> Věta na pohovor: **„První stránku stáhnu sám kvůli `totalPages`, zbytek přes `Parallel.ForEachAsync` s limitem a tokenem, na každé odpovědi `EnsureSuccessStatusCode` a peníze parsuju bez `double` a nezávisle na kultuře do centů v `long`."**

<details>
<summary>Hint 1 — jedna stránka</summary>

```csharp
using var response = await client.GetAsync($"orders?page={page}", ct);
response.EnsureSuccessStatusCode();
var body = await response.Content.ReadFromJsonAsync<OrdersPage>(ct);
```

`ReadFromJsonAsync` používá web defaulty (`camelCase` ↔ `PascalCase` sám).
</details>

<details>
<summary>Hint 2 — zbytek souběžně</summary>

```csharp
var pages = new OrdersPage[Math.Max(first.TotalPages, 1)];
pages[0] = first;
await Parallel.ForEachAsync(
    Enumerable.Range(2, Math.Max(first.TotalPages - 1, 0)),
    new ParallelOptions { MaxDegreeOfParallelism = maxConcurrency, CancellationToken = ct },
    async (page, token) => pages[page - 1] = await FetchPage(client, page, token));
```

Každé vlákno píše do jiného indexu pole — bez zámku v pořádku.
</details>

<details>
<summary>Hint 3 — ToCents bez double</summary>

Regex `^(-?)([0-9]+)(?:\.([0-9]{1,2}))?\z`, pak
`long.Parse(whole, CultureInfo.InvariantCulture) * 100 + int.Parse(frac.PadRight(2, '0'), ...)`
a znaménko **až nakonec**: `-2 * 100 + 5` je `-195`, ne `-205`.
</details>
