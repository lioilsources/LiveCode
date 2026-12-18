# Exercise G3 — retry + batch processor s limitem a zrušením

**Časový limit: 30 minut** (realistická live-coding úloha: „zpracuj 10 000 položek
proti křehkému API, max 5 souběžně, s retry a zrušitelně").

Implementuj v `Batch.cs` dvě metody. Kostra se zkompiluje a hází
`NotImplementedException("TODO")`; typy (`RetryOptions`, `BatchResult`) jsou hotové.

## 1) `Retry.RunAsync(fn, options, ct)`

```csharp
public static Task<T> RunAsync<T>(
    Func<int, CancellationToken, Task<T>> fn,   // dostane číslo pokusu: 0, 1, 2, …
    RetryOptions? options = null,               // null = výchozí: Retries 3, BaseDelay 100 ms, MaxDelay 5 s
    CancellationToken ct = default)
```

- Zavolej `fn(0, ct)`; při chybě počkej a zkus `fn(1, ct)`, … — celkem nejvýš `1 + Retries` pokusů.
- Čekání před pokusem `n + 1`: **full jitter** — `Rand() * min(MaxDelay, BaseDelay * 2^n)`,
  přes **`Task.Delay(delay, options.Time, ct)`**. Po posledním pokusu už se nečeká.
- `ShouldRetry(error)` vrátí `false` → chybu hned vyhoď, bez čekání.
- Po vyčerpání pokusů vyhoď **poslední** chybu — beze změny (`throw;` nebo filtr `when`, ne `throw e;`).
- **Zrušení se neretryuje.** Když je `ct` zrušený, `OperationCanceledException` proletí
  ven, ať přijde během `fn`, nebo během čekání mezi pokusy; další pokus už nezačne.
- `TaskCanceledException` z `fn`, když `ct` zrušený **není** (tak hlásí timeout
  `HttpClient`), je obyčejná chyba a retryuje se.

## 2) `Batch.ProcessAsync(items, worker, concurrency, retry, ct)`

```csharp
public static Task<BatchResult<TIn, TOut>> ProcessAsync<TIn, TOut>(
    IReadOnlyList<TIn> items,
    Func<TIn, CancellationToken, Task<TOut>> worker,
    int concurrency,
    RetryOptions? retry = null,                 // null = bez opakování
    CancellationToken ct = default)
```

- Nejvýš `concurrency` souběžně běžících `worker` volání — pool, ne dávky.
- Každá položka jde přes `Retry.RunAsync` (s `retry`; `null` = `Retries = 0`).
- **Selhání jedné položky nezastaví ostatní** — sesbírej je:
  `BatchResult(Ok: [(item, value)], Failed: [(item, error)])`, obojí **v pořadí vstupu**.
- **Zrušení celé dávky není selhání položky.** Když volající zruší `ct` (třeba
  `new CancellationTokenSource(TimeSpan)` jako deadline): rozběhnuté workery dostanou
  zrušený token, žádná další položka se nespustí a z `ProcessAsync` vyletí
  `OperationCanceledException`.
- `items` neměň; `null` i `0` jsou platný výsledek workera.

### Rozdíl proti Pythonu (F3)

V asyncio zrušení přiletí samo jako `CancelledError` na `await` a tvoje práce byla
ho **nerozbít**. V C# je zrušení **parametr**, přesně jako Go `ctx`: když token
nepředáš do `worker`, do `Task.Delay` a do `SemaphoreSlim.WaitAsync`, nic se
nezruší a testy se zaseknou. A když `catch (Exception)` nemá filtr `when`, spolkne
zrušení stejně jako holé `except:` v Pythonu.

## Co interviewer sleduje

- Respektuješ limit souběžnosti — ne `Task.WhenAll` přes všechny položky.
- Token jde **všude**: do `worker`, do `Task.Delay`, do `WaitAsync`.
- Rozlišíš „položka selhala" (sesbírat) vs „celé zrušeno" (propustit ven):
  `catch (Exception e) when (!ct.IsCancellationRequested)`.
- `fn` je funkce, ne `Task`: Task je hot a na jedno spuštění, každý pokus potřebuje nový.
- Čas a náhoda jsou injektované (`TimeProvider`, `Func<double>`) — test backoffu
  nečeká ani milisekundu (`FakeTimeProvider.Advance`).
- Umíš říct, proč retry patří jen na idempotentní operace (POST platby bez
  idempotency key = dvojí platba) a že v produkci na to je Polly / `Microsoft.Extensions.Http.Resilience`.

```bash
cd cs
dotnet test lessons/G3-async-runtime/exercise             # tvoje řešení
dotnet test lessons/G3-async-runtime/exercise/solution    # vzorové (až po pokusu)
```
