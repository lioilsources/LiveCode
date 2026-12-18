# Drills — async/await do prstů

> Nejsou na pochopení, ale na **psaní**. Každý `Drill.cs` je prázdný (jen zadání
> v komentáři), píše se z prázdné stránky a má test. Cíl: napsat `WhenAll`, linked
> `CancellationTokenSource`, `SemaphoreSlim` a workery nad `Channel<T>` **bez
> přemýšlení nad syntaxí**.

## Jak drilovat

1. Otevři `Drill.cs` — je prázdný. Napiš řešení **bez koukání** do LESSON.md.
2. `dotnet test lessons/G3-async-runtime/drills/0N-…` — dokud tam třída není, hlásí
   kompilátor `CS0103: The name '…' does not exist`. To je záměr.
3. Zelená → další drill.
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 3–5 minut, třetí kolo naslepo.

```bash
cd cs
dotnet test lessons/G3-async-runtime/drills/04-map-concurrency   # jeden
bin/test lessons/G3-async-runtime/drills                         # všechny
```

Testy skoro neměří čas — **počítají, kolik volání běží zároveň**, a sledují, jestli
zrušená práce opravdu dostala zrušený token. Tak poznají dávky od poolu, spolknuté
zrušení od propuštěného a token, který nedošel dolů. Špatné řešení se typicky
zasekne; testy proto čekají přes `WaitAsync(2 s)` a spadnou na `TimeoutException`.

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | `FetchSequential` / `FetchParallel` | `foreach … results.Add(await f(id))` vs `await Task.WhenAll(ids.Select(f))` | smyčka vs goroutiny + `WaitGroup` |
| 02 | `WhenAllSettled` | `tasks.ToList()`, pak `try { await t } catch (Exception e)` pro každý | `WaitGroup` + slice chyb |
| 03 | `WithTimeout` + `OperationTimeoutException` | `CreateLinkedTokenSource(ct)`, `CancelAfter`, `catch (OperationCanceledException) when (!ct.IsCancellationRequested)` | `context.WithTimeout` |
| 04 | `MapWithConcurrency` | `SemaphoreSlim(limit)`, `WaitAsync(ct)` → `try { ThrowIfCancellationRequested(); fn } finally { Release() }`, `WhenAll` | `errgroup.SetLimit` |
| 05 | `RunWorkers` nad `ChannelReader<T>` | `await foreach (… ReadAllAsync(ct))`, `catch … when (!ct.IsCancellationRequested)`, `lock` na seznam chyb | N goroutin nad `jobs` + `wg.Wait()` |
| 06 | `RunAll` (první chyba ruší ostatní) | linked CTS, `catch { cts.Cancel(); throw; }`, `WhenAll` | `errgroup.WithContext` |

## 6 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```csharp
// 1) sekvenčně vs souběžně
foreach (var id in ids) results.Add(await Get(id));
var all = await Task.WhenAll(ids.Select(Get));

// 2) sesbírej úspěchy i chyby
var tasks = source.ToList();                       // jednou vyčíslit = všechno běží
foreach (var t in tasks)
{
    try { values.Add(await t); }
    catch (Exception e) { errors.Add($"{e.GetType().Name}: {e.Message}"); }
}

// 3) timeout, který práci opravdu zruší
using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
cts.CancelAfter(timeout);
try { return await op(cts.Token); }
catch (OperationCanceledException e) when (!ct.IsCancellationRequested)
{
    throw new OperationTimeoutException(timeout, e);
}

// 4) limit souběžnosti
using var sem = new SemaphoreSlim(limit);
async Task<TOut> One(TIn item)
{
    await sem.WaitAsync(ct);
    try
    {
        ct.ThrowIfCancellationRequested();         // slot mohl uvolnit právě zrušený worker
        return await fn(item, ct);
    }
    finally { sem.Release(); }
}
return await Task.WhenAll(items.Select(One));

// 5) workeři nad channelem
async Task Worker()
{
    await foreach (var item in reader.ReadAllAsync(ct))
    {
        try { await handler(item, ct); }
        catch (Exception e) when (!ct.IsCancellationRequested) { lock (gate) errors.Add(e); }
    }
}
await Task.WhenAll(Enumerable.Range(0, n).Select(_ => Worker()));

// 6) první chyba zruší sourozence
using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
async Task<T> One(Func<CancellationToken, Task<T>> fn)
{
    try { return await fn(cts.Token); }
    catch { cts.Cancel(); throw; }
}
return await Task.WhenAll(fns.Select(One));
```
