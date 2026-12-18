# Task 04 — Rate limit jako endpoint filtr (fixed window)

**Časový limit: 20 minut** · ASP.NET Core · vzor: `IEndpointFilter` + singleton se stavem + `TimeProvider`

Obdoba Nest guardu z TS tasku 04 a FastAPI dependency z Python tasku 04.
V minimal API rozhoduje „smí request dál?" **endpoint filtr**: běží po routingu
a bindingu, těsně před handlerem, a buď zavolá `next`, nebo vrátí vlastní výsledek.

## Zadání

Připraveno (neměň): `RateLimitOptions` (`PermitLimit`, `Window`) a `App.cs` —
registruje `FixedWindowLimiter` jako singleton, `TimeProvider` a options, mapuje
`GET /ping` s filtrem `RateLimitFilter` a `GET /health` bez něj.

Doplň:

```csharp
public sealed class FixedWindowLimiter(IOptions<RateLimitOptions> options, TimeProvider time)
{
    public bool TryAcquire(string clientKey, out TimeSpan retryAfter);
}

public sealed class RateLimitFilter(FixedWindowLimiter limiter) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next);
}
```

- Klíč klienta je hlavička `X-Api-Key`. Chybí nebo je prázdná → **401** (ProblemDetails).
  (Ne IP adresa: za proxy nebo NATem má půlka světa stejnou.)
- Každý klíč má vlastní **fixed window**: okno začne prvním requestem klienta
  a trvá `Window`. V okně projde nejvýš `PermitLimit` requestů. Request v čase
  `>= začátek + Window` založí nové okno.
- Přes limit → **429** (ProblemDetails) a hlavička `Retry-After` = za kolik
  **celých sekund (zaokrouhleno nahoru)** začne nové okno. Handler se nezavolá.
- Odmítnutý request se nepočítá a okno neposouvá.
- Čas **jen** z `TimeProvider` (test ho přebije `FakeTimeProvider`em).
  Limity jen z `IOptions<RateLimitOptions>` (test je mění přes `Configure`).
- Requesty běží souběžně: 50 paralelních requestů při limitu 10 → přesně 10× 200.
- Stav patří instanci aplikace: dvě `App.Build()` se neovlivňují.

```bash
dotnet test tasks/04-rate-limit            # tvoje řešení
dotnet test tasks/04-rate-limit/solution   # referenční
```

## Co interviewer sleduje

- Víš, kde filtr v pipeline je: middleware (`app.Use…`, pro všechno) → routing →
  autentizace/autorizace → **endpoint filtry** (jen pro endpoint nebo route group)
  → handler. `.AddEndpointFilter<T>()` na `MapGroup` platí pro celou skupinu
  (≈ `@UseGuards` na controlleru, `dependencies=[...]` na routeru).
- Stav nepatří do filtru, ale do **singletonu** v DI: instanci filtru vytváří
  framework a její lifetime ti nikdo neslibuje. Filtr je tenký, limiter testovatelný zvlášť.
- 🧨 **Souběh na víc vláknech**: na rozdíl od Node/asyncia tu dva requesty opravdu
  běží zároveň. „Přečti počet → zvyš" musí být pod `lock`. `ConcurrentDictionary`
  sám nestačí — chrání slovník, ne read-modify-write uvnitř hodnoty
  (`AddOrUpdate` může update delegát zavolat víckrát).
- Líný reset (dopočet z času) místo timeru na každý klíč.
- `TimeProvider` + `FakeTimeProvider.Advance(...)` místo `DateTime.UtcNow`
  (≈ `clock` interface v Go, `dependency_overrides[get_clock]` ve FastAPI).
- Options pattern: `IOptions<T>` (jednou za život aplikace), `IOptionsSnapshot<T>`
  (scoped, přečte znovu na request), `IOptionsMonitor<T>` (živé změny) — umíš říct rozdíl.
- `Retry-After` jako `int` přes `Math.Ceiling` a `CultureInfo.InvariantCulture`;
  `http.Response.Headers.RetryAfter = ...` (typed property na `IHeaderDictionary`).
- Fixed window má burst na hraně oken (limit na konci jednoho + limit na začátku
  dalšího = 2× limit za chvilku). **Sliding window** (log časů nebo dvě váhovaná
  okna) a **token bucket** to vyhlazují — umíš popsat oba.
- **Produkce**: .NET 7+ má vestavěný `builder.Services.AddRateLimiter(...)` +
  `app.UseRateLimiter()` + `.RequireRateLimiting("policy")` s
  `RateLimitPartition.GetFixedWindowLimiter` / `SlidingWindow` / `TokenBucket` /
  `Concurrency` a partition key z hlavičky. Na pohovoru ho zmiň jako první;
  napsat vlastní je přesně ta úloha. Víc instancí → stav v Redisu
  (`INCR` + `EXPIRE`, nebo Lua skript kvůli atomicitě), úklid neaktivních klíčů.

> Věta na pohovor: **„Filtr jen vytáhne klíč a vrátí 401/429, počítání je v singletonu pod zámkem s líným resetem okna podle `TimeProvider`; v produkci `AddRateLimiter` a s víc instancemi Redis."**

<details>
<summary>Hint 1 — filtr</summary>

```csharp
var key = context.HttpContext.Request.Headers["X-Api-Key"].ToString();
if (string.IsNullOrWhiteSpace(key))
    return TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Missing X-Api-Key header");

if (!limiter.TryAcquire(key, out var retryAfter))
{
    context.HttpContext.Response.Headers.RetryAfter =
        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
    return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
}

return await next(context);
```

Metoda je `async ValueTask<object?>` — kvůli `await next(context)`.
</details>

<details>
<summary>Hint 2 — okno</summary>

```csharp
sealed class Window(DateTimeOffset start)
{
    public DateTimeOffset Start { get; } = start;
    public int Count { get; set; }
}
```

Ve slovníku podle klíče. Pod zámkem: chybí nebo `now >= Start + Window` → nové
okno od `now`; `Count < PermitLimit` → `Count++` a `true`; jinak
`retryAfter = Start + Window - now` a `false`.
</details>
