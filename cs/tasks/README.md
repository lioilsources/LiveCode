# Live-coding úlohy na čas — C# / async / ASP.NET Core

Každá úloha: `README.md` (zadání, limit, co interviewer sleduje, hinty pod
`<details>`), kostra, testy a vzorové řešení v `solution/` (kopie testů,
vždy zelené). **`solution/` otevři až po vlastním pokusu**, i neúspěšném.

Každý adresář je samostatný projekt (`TodoCrud.csproj`, `MapConcurrency.csproj`…):
kód a testy vedle sebe jako Go balíček. Kostra se zkompiluje a hází
`NotImplementedException("TODO")`, takže testy rovnou běží a padají.

## Přehled

| # | Úloha | Limit | Co trénuje | Pravděpodobnost |
|---|---|---|---|---|
| 01 | [`01-todo-crud`](01-todo-crud/README.md) | 40 min | minimal API od nuly: `App.Build`, singleton service se zámkem, DTO + `AddValidation`, ProblemDetails, 201/204/400/404, TestServer | 🔥🔥🔥 skoro jistě něco takového |
| 02 | [`02-map-concurrency`](02-map-concurrency/README.md) | 15 min | `MapWithConcurrency` — pool nad `SemaphoreSlim`, pořadí výsledků, první chyba zruší linked token, `CancellationToken` | 🔥🔥🔥 klasická async otázka |
| 03 | [`03-retry-backoff`](03-retry-backoff/README.md) | 15 min | exponential backoff + full jitter, jen přechodné chyby, `TimeProvider`, `when (ct.IsCancellationRequested)` | 🔥🔥 |
| 04 | [`04-rate-limit`](04-rate-limit/README.md) | 20 min | `IEndpointFilter`, fixed window per klient, 429 + `Retry-After`, `IOptions`, souběh pod `lock`; zmínka o `AddRateLimiter` | 🔥🔥 |
| 05 | [`05-idempotency-key`](05-idempotency-key/README.md) | 25 min | `Idempotency-Key` jako endpoint filtr, replay odpovědi, 409/422, atomické `TryAdd`, úklid i po zrušení | 🔥🔥 (seniorní pozice) |
| 06 | [`06-lru-ttl-cache`](06-lru-ttl-cache/README.md) | 15 min | generická třída, `Dictionary` + `LinkedList` jako LRU, TTL přes `TimeProvider`, singleflight nad `Task` | 🔥🔥 |
| 07 | [`07-paginated-aggregate`](07-paginated-aggregate/README.md) | 15 min | `HttpClient`, stránkování, `EnsureSuccessStatusCode`, `Parallel.ForEachAsync` s limitem, peníze v centech bez `double` a kultury | 🔥🔥 (i HackerRank) |
| 08 | [`08-orders-service`](08-orders-service/README.md) | 35 min | service s async portem, kompenzace rezervací, compare-and-swap při rušení, doménové výjimky → `IExceptionHandler`, unit test s fake | 🔥🔥🔥 |

Doporučené pořadí v týdnu: **01 → 02 → 08 → 07 → 03 → 06 → 04 → 05**.
Den před pohovorem: 01 a 02 znovu z prázdné stránky, nic nového.

```bash
cd cs
dotnet test tasks/02-map-concurrency                                   # tvoje řešení
dotnet test tasks/02-map-concurrency/solution                          # referenční
bin/test --solutions                                                   # všechna referenční řešení
dotnet test tasks/01-todo-crud -- --filter "FullyQualifiedName~Patch"  # průběžně: jen testy s „Patch" v názvu
```

Pozn.: `dotnet test tasks/01-todo-crud` adresář `solution/` nekompiluje (je to
vlastní projekt). Spustí se, jen když na něj ukážeš cestou.

## Jak řešit (stejný rytmus jako na pohovoru)

1. **Stopky** na limit úlohy. Když vyprší, dopiš do `PROGRESS.md`, kde ses
   zasekl, a pak teprve `solution/`.
2. **Nahlas zopakuj zadání** a polož 2–3 doplňující otázky (co když je vstup
   prázdný? co vrací chyba? je to idempotentní? běží to na víc vláknech?).
   Zapiš si edge cases jako komentáře — interviewer vidí, že na ně myslíš, i když
   na ně nezbude čas.
3. **Kostra** — recordy, signatury, těla `throw new NotImplementedException()`.
   U ASP.NET: DTO → service → registrace v DI → endpointy v `App.Build`.
   `dotnet build`, ať to „žije".
4. **Happy path** — nejjednodušší funkční verze, pusť testy.
5. **Validace a chyby** — atributy na DTO, 400/404/409/422, hraniční případy.
6. **Testy / úklid** — u live codingu stačí říct, co bys testoval; tady
   je máš hotové, tak je pouštěj průběžně, ne až na konci.
7. Poslední 2–3 minuty: **co bys udělal v produkci** (EF Core a transakce,
   Redis, Polly, logování, metriky, víc instancí).

## Co interviewer na C#/ASP.NET live codingu chce slyšet

- [ ] Nullable reference types zapnuté a bez varování; `string?` přiznané v signatuře.
      NRT jsou **jen varování kompilátoru**, za běhu nic nehlídají.
- [ ] Proto validace vstupu na hranici: public DTO record + DataAnnotations +
      `AddValidation()` → 400 ProblemDetails. Víš, že System.Text.Json neznámá pole
      tiše zahodí a web defaulty berou čísla ze stringů.
- [ ] Tenký handler, logika v service, závislosti z DI konstruktorem nebo parametrem;
      čas (`TimeProvider`), náhoda a externí API injektovatelné kvůli testům.
- [ ] **DI lifetimes**: singleton / scoped / transient, captive dependency, proč
      `DbContext` je scoped a in-memory úložiště singleton.
- [ ] Správné HTTP kódy: 201 + `Location`, 204 bez těla, **400** validace (ASP.NET,
      ne 422 jako FastAPI), 404, 409 konflikt stavu, 422 doménové pravidlo, 429.
- [ ] Doménové výjimky vs. HTTP výsledky — a kde se mapují (`IExceptionHandler`,
      endpoint filtr, `Results<Ok<T>, NotFound>`).
- [ ] Thread pool: requesty běží **opravdu paralelně**, sdílený stav v singletonu
      chce `lock` / `ConcurrentDictionary` s atomickými operacemi (`TryAdd`,
      `TryUpdate`), ne check-then-act. V `lock` nejde `await` → `SemaphoreSlim`.
- [ ] `Task` je eager, `WhenAll` nemá limit ani nic neruší, `async void` jen pro
      event handlery, žádné `.Result` / `.Wait()` (blokuje vlákno, ve starém
      ASP.NET deadlock).
- [ ] `CancellationToken` všude jako Go `ctx`; `OperationCanceledException` se nepolyká,
      `when (ct.IsCancellationRequested)` ji odliší od timeoutu; úklid s `CancellationToken.None`.
- [ ] Odchozí HTTP: `IHttpClientFactory`, `EnsureSuccessStatusCode()` (na 4xx/5xx sám
      nehází), timeout, Polly / `AddStandardResilienceHandler`.
- [ ] Idempotence a retry: co je bezpečné opakovat, jitter, Idempotency-Key.
- [ ] Testy: xUnit `[Fact]`/`[Theory]`, nová aplikace na TestServeru pro každý test,
      fake místo mocku, `FakeTimeProvider`, přebití služeb v `configure` (poslední
      registrace vyhrává).
- [ ] C# pasti, které v Go nejsou: `Dictionary` bez slíbeného pořadí, LINQ je líný
      (materializuj uvnitř zámku), kultura při parsování čísel, `1 << 32 == 1`,
      `throw ex;` místo `throw;`, `class` se porovnává referencí, `record` hodnotou.
- [ ] Peníze jako `long` v centech nebo `decimal`, nikdy `double`; ID jako `Guid`;
      čas jako `DateTimeOffset` v UTC z `TimeProvider`.
