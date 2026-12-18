# Task 02 — Pool se `SemaphoreSlim` (`MapWithConcurrency`)

**Časový limit: 15 minut** · čisté C# / async · vzor: worker pool = `errgroup.WithContext` + `SetLimit`

Klasika na C# pohovoru: „máme 10 000 URL, stáhni je, ale max 5 naráz".
`await Task.WhenAll(items.Select(x => fn(x)))` spustí **všech 10 000 hned** — `Task`
je eager, startuje už voláním `fn(x)`. Přesně tuhle odpověď interviewer chce
slyšet, že nedáš.

## Zadání

```csharp
public static class Pool
{
    public static Task<TOut[]> MapWithConcurrency<TIn, TOut>(
        IReadOnlyList<TIn> items,
        int limit,
        Func<TIn, CancellationToken, Task<TOut>> fn,
        CancellationToken ct = default)
}
```

- Nejvýš `limit` volání `fn` běží zároveň a limit se opravdu využije: jakmile
  jedno volání doběhne, startuje další (pool, ne dávky po `limit`).
- Výsledek ve **stejném pořadí** jako `items`, bez ohledu na pořadí dokončení.
- `limit < 1` → `ArgumentOutOfRangeException`, dřív než se cokoli spustí. Prázdný vstup → `[]`.
- Při první chybě z `fn`:
  1. volající dostane **tu samou výjimku** (stejnou instanci), ne `AggregateException`
     ani `OperationCanceledException` sourozence;
  2. token předaný rozběhnutým `fn` se zruší a **počká se na ně** — když
     `MapWithConcurrency` skončí, na pozadí neběží nic;
  3. žádná další položka už **nezačne** (`fn` se pro ni nezavolá).
- `OperationCanceledException` z `fn`, kterou nezpůsobilo zrušení (timeout
  `HttpClient`u hází `TaskCanceledException`), je obyčejná chyba podle bodu výš.
- Zrušení `ct` volajícím zruší rozběhnutá volání, nic dalšího nezačne a metoda
  skončí `OperationCanceledException` — zrušení se nepolyká.

```bash
dotnet test tasks/02-map-concurrency            # tvoje řešení
dotnet test tasks/02-map-concurrency/solution   # referenční
```

## Co interviewer sleduje

- Víš, že `Task` startuje **při vytvoření** (jako `go f()` a JS Promise, na rozdíl
  od Python korutiny). Limit proto musí řídit, *kdy* `fn` zavoláš, ne kdy na
  výsledek čekáš.
- `SemaphoreSlim(limit)` + `await sem.WaitAsync(ct)` + `Release()` ve `finally`.
  Bez `finally` jedna výjimka navždy sebere jedno místo a pool se časem zasekne.
- `Task.WhenAll` při chybě **nic neruší** — jen počká na všechny a `await` vyhodí
  první výjimku (zbytek je v `task.Exception.InnerExceptions`). Rušit musíš sám:
  `CancellationTokenSource.CreateLinkedTokenSource(ct)` ≈ `errgroup.WithContext`.
- Dávky (`items.Chunk(limit)` + `WhenAll` po dávkách) nejsou pool: nejpomalejší
  položka drží celou dávku. Test `IsAPool_NotBatchesOfLimit` to pozná.
- `catch (OperationCanceledException) when (cts.IsCancellationRequested)` —
  filtr `when` odliší „zrušili jsme to my" od „fn hodila timeout".
- `ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1)` — guard clause z .NET 8.
  ⚠️ V `async` metodě nevyletí synchronně z volání, ale až při `await` vráceného
  Tasku. Chceš-li ji hned, rozděl metodu na synchronní obal + `async` jádro.
- Žádné `.Result` ani `.Wait()` — blokuje vlákno z thread poolu (a ve starém
  ASP.NET / WinForms se synchronization contextem rovnou deadlock).
- Bonus: v produkci `Parallel.ForEachAsync(items, new ParallelOptions
  { MaxDegreeOfParallelism = limit, CancellationToken = ct }, ...)` — pool
  s rušením zadarmo, jen pořadí výsledků si držíš sám (index). Semafor = O(n)
  tasků, `limit` workerů nad sdíleným indexem (`Interlocked.Increment`) = O(limit).
  Pro proud dat bez konce: `Channel<T>` (bounded = backpressure).

> Věta na pohovor: **„Tasky jsou eager, takže limit dělám semaforem kolem volání fn, chyba zruší linked token a počkám na všechny přes `WhenAll`, aby nic nezůstalo běžet."**

<details>
<summary>Hint 1 — tvar</summary>

```csharp
using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
using var sem = new SemaphoreSlim(limit);
var results = new TOut[items.Count];

async Task RunOne(int i)
{
    await sem.WaitAsync(cts.Token);
    try { results[i] = await fn(items[i], cts.Token); }
    finally { sem.Release(); }
}

await Task.WhenAll(Enumerable.Range(0, items.Count).Select(RunOne));
return results;
```

Pořadí drží pole indexované vstupem. Zápis do různých indexů pole z různých
vláken je bezpečný bez zámku.
</details>

<details>
<summary>Hint 2 — chyba a zrušení</summary>

```csharp
catch (Exception e) when (e is not OperationCanceledException || !cts.IsCancellationRequested)
{
    Interlocked.CompareExchange(ref first, e, null); // zapamatuj první
    cts.Cancel();                                    // dřív než Release ve finally
    throw;
}
```

Kolem `await Task.WhenAll(...)`: `catch when (first is not null)` →
`ExceptionDispatchInfo.Throw(first)` (vyhodí ji znovu i s původním stack trace).
</details>

<details>
<summary>Hint 3 — proč „nezačne" chce ještě jednu kontrolu</summary>

`SemaphoreSlim` může čekateli předat místo dřív, než zpracuje zrušení jeho
tokenu (`Release` předběhne cancellation callback). Proto hned po
`WaitAsync` ještě `cts.Token.ThrowIfCancellationRequested()` — uvnitř `try`,
aby se místo ve `finally` vrátilo. V Go je to stejné: `g.Go` čekající na
místo v `errgroup.SetLimit` se po chybě spustí taky a `ctx.Err()` si musí
zkontrolovat sám.
</details>
