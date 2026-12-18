# Task 05 — Idempotency-Key pro `POST /payments`

**Časový limit: 25 minut** · ASP.NET Core · vzor: endpoint filtr kolem handleru + atomický store · protějšek TS a Python úlohy 05

Klient pošle platbu, spojení spadne dřív, než dostane odpověď, a pošle ji
znovu. Bez idempotence zaplatí dvakrát. Řešení à la Stripe: klient posílá
hlavičku `Idempotency-Key`, server si první odpověď zapamatuje a opakování
ji jen přehraje.

## Kam s tím v ASP.NET Core

| Kandidát | Proč ne / proč ano |
|---|---|
| middleware | ❌ běží před routingem a validací: tělo by četl syrové ze streamu (`EnableBuffering`) a odpověď chytal podstrčeným `Response.Body` |
| handler | ❌ šlo by to, ale stavový automat by se kopíroval do každého endpointu |
| **endpoint filtr** | ✅ běží po bindingu a validaci, má zvalidovaný `PaymentRequest`, obalí handler **před i po** a v ruce má jeho `IResult` |

Endpoint filtr je nejbližší obdoba Nest interceptoru. Nasadíš ho na víc
endpointů přes `MapGroup(...).AddEndpointFilter<IdempotencyFilter>()`.

## Zadání

Připraveno (neměň): `Payments.cs` (`PaymentRequest` s validací, `Payment`, port
`IPaymentGateway`, `PaymentDeclinedException`), `IdempotencyStore.cs`
(`ConcurrentDictionary<string, IdempotencyEntry> Entries`, záznamy `InProgress`
a `Completed`, `Fingerprint(body)`), `App.cs` (handler, filtr na `POST /payments`,
`PaymentDeclinedException` → 402, ostatní výjimky → 500).

Doplň `IdempotencyFilter.InvokeAsync`:

| Situace | Výsledek |
|---|---|
| chybí nebo je prázdná `Idempotency-Key` | **400** (ProblemDetails), brána se nezavolá |
| nový klíč | handler proběhne, uloží se status + tělo, **201** |
| stejný klíč + stejné tělo, hotovo | **stejná odpověď** (201, stejné `id`), hlavička `Idempotent-Replayed: true`, brána **ne** |
| stejný klíč + stejné tělo, první request ještě běží | **409** hned, nečeká se |
| stejný klíč + **jiné** tělo | **422** |
| výjimka z handleru (402 odmítnutí, 500 pád brány) | nic se neukládá, klíč jde použít znovu |
| request zrušený uprostřed platby (klient to vzdal) | klíč se uvolní |
| 20 paralelních requestů se stejným klíčem | brána proběhne **právě jednou** |

„Stejné tělo" = stejný `IdempotencyStore.Fingerprint(body)`. Počítá se ze
zvalidovaného recordu, takže na pořadí klíčů v JSONu nezáleží. Chyby vracej
jako `TypedResults.Problem(statusCode: …)`.

```bash
dotnet test tasks/05-idempotency-key
dotnet test tasks/05-idempotency-key/solution
```

## Co interviewer sleduje

- Proč filtr a ne middleware (tabulka výš). A že víš, kde co v pipeline běží:
  nevalidní tělo vrátí 400 z `AddValidation` **dřív**, než se filtr spustí, takže
  klíč nespálí.
- 🧨 **Atomicita na víc vláknech**: `ContainsKey` + `Entries[key] = …` je
  check-then-act — dva souběžné requesty projdou oba a zaplatí dvakrát. Správně
  `TryAdd(key, new InProgress(fp))`: atomické „zamkni, pokud nikdo nemá"
  (Redis `SET key NX PX`, SQL `UNIQUE(key)` + `INSERT … ON CONFLICT DO NOTHING`).
  `GetOrAdd` s factory ne: factory může běžet víckrát a nevíš, jestli jsi vyhrál ty.
- Pořadí kontrol po neúspěšném `TryAdd`: jiný otisk → 422, `InProgress` → 409,
  `Completed` → replay. `switch` / `is not Completed done` pattern.
- Výsledek handleru: `IStatusCodeHttpResult` (status) a `IValueHttpResult` (tělo)
  — rozhraní, která implementují `TypedResults`. `Results<A, B>` je obalí;
  rozbalíš přes `INestedHttpResult.Result`.
- Replay: `TypedResults.Json(body, statusCode: status)` + hlavička na
  `HttpContext.Response.Headers` před návratem.
- 🧨 Úklid v `catch` **bez typu** (nebo `catch (Exception)`) + `throw;`. Zrušení
  requestu je `OperationCanceledException` — kdo uklízí jen v
  `catch (PaymentDeclinedException)`, nechá klíč navěky „in progress".
  (Rozdíl od Pythonu: tam `CancelledError` není `Exception`, tady ano.)
- 409, nebo počkat a přehrát? Tady 409 (jako Stripe): jednoduché, klient to zkusí
  znovu. Čekání = sdílený `Task` na klíč, tedy singleflight z úlohy 06.
- Co se ukládá: status + tělo (v produkci i vybrané hlavičky, `Location`), TTL
  (24 h), scope klíče per zákazník + endpoint. A hash těla, ne tělo samo.
- Proč se chyby necachují (nebo které ano: deterministické 4xx by šlo, 5xx nikdy).
- Stav v singletonu z DI, ne ve `static` poli: každá `App.Build()` má čistý stav.
- Vztah k at-least-once doručování a dedup na straně consumeru (stejný princip).
- Produkce: víc instancí → sdílený store (Redis, DB), ne `ConcurrentDictionary`.

> Věta na pohovor: **„Filtr si klíč atomicky zamkne přes `TryAdd` jako in-progress, po úspěchu uloží status a tělo, opakování se stejným otiskem přehraje, s jiným vrátí 422 a při jakékoli výjimce včetně zrušení klíč uvolní."**

<details>
<summary>Hint 1 — klíč a tělo</summary>

```csharp
var key = context.HttpContext.Request.Headers["Idempotency-Key"].ToString();
if (string.IsNullOrWhiteSpace(key))
    return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Idempotency-Key header is required");

var body = context.Arguments.OfType<PaymentRequest>().Single(); // nebo context.GetArgument<PaymentRequest>(0)
var fingerprint = IdempotencyStore.Fingerprint(body);
```

Metoda musí být `async ValueTask<object?>` kvůli `await next(context)`.
</details>

<details>
<summary>Hint 2 — klíč už existuje</summary>

```csharp
if (!store.Entries.TryAdd(key, new InProgress(fingerprint)))
{
    if (!store.Entries.TryGetValue(key, out var existing)) return Conflict(); // mezitím zmizel
    if (existing.Fingerprint != fingerprint) return /* 422 */;
    if (existing is not Completed done) return Conflict();                     // ještě běží
    context.HttpContext.Response.Headers["Idempotent-Replayed"] = "true";
    return TypedResults.Json(done.Body, statusCode: done.StatusCode);
}
```
</details>

<details>
<summary>Hint 3 — úspěch, neúspěch, zrušení</summary>

```csharp
try
{
    var result = await next(context);
    if (result is IStatusCodeHttpResult { StatusCode: >= 200 and < 300 } ok)
        store.Entries[key] = new Completed(fingerprint, ok.StatusCode.Value, (result as IValueHttpResult)?.Value);
    else
        store.Entries.TryRemove(key, out _);
    return result;
}
catch
{
    store.Entries.TryRemove(key, out _);
    throw;
}
```

`PaymentDeclinedException` nechytáš: probublá a na 402 ji přeloží `IExceptionHandler` v `App.cs`.
</details>
