# Task 03 — Retry s exponential backoff + jitter + zrušení

**Časový limit: 15 minut** · čisté C# / async · vzor: Go `Retry(ctx, attempts, fn)` přeložené do C#

Totéž jako Go úloha 8, TS task 03 a Python task 03. `CancellationToken` je tu
přesně Go `ctx`: předáváš ho explicitně do `fn` i do čekání a
`select { case <-time.After(d): case <-ctx.Done(): }` je
`await Task.Delay(d, time, ct)`.

## Zadání

`RetryOptions` je připravený (neměň). Doplň v `Retry.cs`:

```csharp
public static TimeSpan BackoffDelay(int n, TimeSpan baseDelay, TimeSpan maxDelay, Func<double> random)
public static bool IsTransient(Exception e)
public static Task<T> ExecuteAsync<T>(
    Func<int, CancellationToken, Task<T>> fn, RetryOptions options, CancellationToken ct = default)
```

- `BackoffDelay`: **full jitter** — `random() * min(maxDelay, baseDelay * 2^n)`.
  Nesmí spadnout ani vrátit nesmysl pro obří `n` (32, 1000, `int.MaxValue`).
- `IsTransient` — vyplatí se to zkusit znovu?

  | Výjimka | Přechodná |
  |---|---|
  | `HttpRequestException` se `StatusCode` `null` (odpověď nepřišla), 408, 429, ≥ 500 | ✅ |
  | `HttpRequestException` s ostatními 4xx | ❌ |
  | `TimeoutException`, `TaskCanceledException` (timeout `HttpClient`u) | ✅ |
  | cokoli jiného (`ArgumentException`, bug) | ❌ |

- `ExecuteAsync`: zavolá `fn(attempt, ct)` (attempt od 1). Při chybě, pro kterou
  `options.ShouldRetry(e, attempt)` vrátí `true` (default = `IsTransient`), počká
  `BackoffDelay(attempt - 1, ...)` a zkusí znovu, celkem nejvýš `Retries + 1` pokusů.
- Čeká **jen** přes `options.Time` (`Task.Delay(delay, options.Time, ct)`), náhoda
  jen z `options.Random`. Test podstrčí hodiny, které nečekají a zapisují si, oč se žádalo.
- Po vyčerpání pokusů vyhodí **poslední** chybu beze změny; po posledním pokusu už nečeká.
- `ShouldRetry` vrátí `false` → hned tu chybu vyhodí, bez čekání.
- **Zrušení volajícím (`ct`) se nikdy neopakuje ani nepolyká.** Zrušení během `fn`
  i během čekání ukončí `ExecuteAsync` hned s `OperationCanceledException` a
  `ShouldRetry` se na ni neptá. `OperationCanceledException` při **nezrušeném** `ct`
  (timeout `HttpClient`u) je obyčejná chyba a rozhodne `ShouldRetry`.

```bash
dotnet test tasks/03-retry-backoff            # tvoje řešení
dotnet test tasks/03-retry-backoff/solution   # referenční
```

## Co interviewer sleduje

- Proč jitter (thundering herd — všichni klienti se vrátí ve stejnou ms).
- Ne všechno se má opakovat: 4xx a validační chyby ne, 5xx / timeout / spadlé
  spojení ano; a bezpečně opakovat jde jen **idempotentní** operace (most
  k Idempotency-Key, úloha 05).
- `catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }`
  — exception filter `when` odliší „zrušil to volající" od „vypršel timeout
  HttpClientu". 🧨 `HttpClient.Timeout` hází `TaskCanceledException`, ne
  `TimeoutException` — kdo chytá „všechno kromě zrušení" přes typ, plete si je.
- Filtr `when` se vyhodnotí **před** odvinutím zásobníku; výjimky, které nechytíš,
  letí dál nedotčené. `throw;`, nikdy `throw e;` (ztratí stack trace).
- Deadline na celek dává volající: `new CancellationTokenSource(TimeSpan.FromSeconds(5))`
  nebo `CancelAfter` (≈ `context.WithTimeout`). Funguje jen proto, že retry token
  předává dál a zrušení propustí.
- Čas a náhoda jsou parametry → test nečeká a ví přesně, o kolik se žádalo.
  `TimeProvider` (.NET 8+) je standardní abstrakce hodin; v testu `FakeTimeProvider`
  nebo vlastní podtřída (≈ Go `clock` interface, TS `jest.useFakeTimers()`).
- 🧨 `1 << n` v C# **maskuje** počet bitů posunu (`1 << 32 == 1`), takže pro
  velké `n` delay tiše spadne zpátky na `baseDelay`. `TimeSpan * double.PositiveInfinity`
  hází `OverflowException`. V Go `base << n` přeteče na nulu.
- Bonus: `Retry-After` od serveru má přednost před vlastním backoffem. V produkci
  **Polly** / `Microsoft.Extensions.Http.Resilience` (`AddStandardResilienceHandler()`
  na `HttpClient`u: retry + circuit breaker + timeout). Tady ho nemáš a psát ho
  na pohovoru ručně je přesně ta otázka.

> Věta na pohovor: **„Opakuju jen přechodné chyby s full jitterem, čekám přes `Task.Delay` s tokenem a zrušení volajícího propustím filtrem `when (ct.IsCancellationRequested)`, takže deadline zvenku funguje."**

<details>
<summary>Hint 1 — smyčka</summary>

```csharp
for (var attempt = 1; ; attempt++)
{
    try
    {
        return await fn(attempt, ct);
    }
    catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
    catch (Exception e) when (attempt <= options.Retries && options.ShouldRetry(e, attempt)) { }

    await Task.Delay(BackoffDelay(attempt - 1, ...), options.Time, ct);
}
```

`return await` uvnitř `try`: bez `await` (`return fn(...)` v ne-async metodě)
by `catch` nikdy nic nechytil — výjimka žije v Tasku a vyletí až volajícímu.
</details>

<details>
<summary>Hint 2 — obří n</summary>

Omez exponent předem: `Math.Pow(2, Math.Min(n, 62))`. Počítej v `double` přes
`Ticks`, vezmi `Math.Min` se stropem a teprve výsledek převeď na
`TimeSpan.FromTicks((long)...)`.
</details>

<details>
<summary>Hint 3 — IsTransient jako switch expression</summary>

```csharp
public static bool IsTransient(Exception e) => e switch
{
    HttpRequestException { StatusCode: null } => true,
    HttpRequestException { StatusCode: >= HttpStatusCode.InternalServerError } => true,
    // + 408 a 429 stejným tvarem
    TimeoutException or TaskCanceledException => true,
    _ => false,
};
```

Property pattern + relational pattern na nullable enumu — ≈ Go `errors.As`
a `switch` v jednom.
</details>
