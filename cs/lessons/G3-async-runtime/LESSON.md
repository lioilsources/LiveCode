# G3 — async/await & runtime

> `async`/`await` v C# vypadá jako TypeScript a `Task` je jako Promise **hot**. Pod
> tím ale není event loop, ale **thread pool** jako v Go: continuation běží na
> libovolném vlákně, takže máš skutečný paralelismus i data races. Zrušení je
> **explicitní parametr** `CancellationToken`, přesně jako `ctx`: co ho nedostane,
> nezrušíš. A `await Task.WhenAll` vyhodí **jen první** výjimku a ostatní **neruší**.
> Na těch čtyřech větách stojí většina otázek na pohovoru.

## 1. Model běhu — thread pool, žádný event loop

| | Go | Node | Python asyncio | C# / .NET |
|---|---|---|---|---|
| Jednotka práce | goroutina (~2 kB stack) | Promise + callback | korutina / Task | `Task` (objekt na heapu) |
| Kdo ji pouští | M:N scheduler runtime (G na M přes P) | 1 vlákno, event loop | 1 vlákno, event loop | **thread pool** (vlákna OS, work-stealing) |
| Běží kód paralelně? | ano, `GOMAXPROCS` jader | ne | ne | **ano**, na všech jádrech |
| Kde se přepíná | kdekoli (preempce) | jen na `await` | jen na `await` | `await` vlákno **uvolní**; kód mezi awaity běží na vlákně OS a souběžně s ostatními |
| Blokující volání | runtime ho odstaví, vlákno dotvoří | zastaví všechno | zastaví všechno | drží vlákno z poolu → **hladovění poolu** |
| Data race na sdílené proměnné | ano (`-race`) | ne | ne (mezi awaity atomické) | **ano** — `lock`, `Interlocked`, concurrent kolekce |

Co se děje při `await`, který opravdu čeká (I/O, `Task.Delay`): metoda se
**zaparkuje**, vlákno se vrátí do poolu a obslouží jiný request. Až I/O doběhne
(na Linuxu přes epoll, na Macu kqueue — stejně jako Go netpoller), naplánuje se
**continuation** — zbytek metody za `await` — a ten poběží na **libovolném** volném
vlákně z poolu (`examples/01`, bod 2: start na vlákně 1, po await vlákno 4).

**Analogie:** Node a asyncio jsou jeden číšník. .NET je **parta číšníků** (thread
pool): objednávku předá do kuchyně jeden, jídlo ti donese **kterýkoli** volný. Go
taky, jen šéf rychle přibere dalšího, když jeden usne u telefonu (blokující
syscall). V .NET přibírá pomalu — proto blokování bolí (sekce 9).

> Věta na pohovor: **„.NET nemá event loop; Task běží na thread poolu, await vlákno
> uvolní a continuation pokračuje na jakémkoli vlákně. Takže mám paralelismus
> jako v Go, ale i data races — sdílený stav chráním zámkem nebo Interlocked."**

## 2. `Task` je HOT — a `async` je stavový automat

```csharp
async Task<User> GetUserAsync(int id, CancellationToken ct) { ... }

var task = GetUserAsync(1, ct);                // 🔥 UŽ BĚŽÍ — až do prvního skutečného čekání
var user = await GetUserAsync(1, ct);          // spusť a počkej
var t2 = Task.Run(() => Crunch(data));         // CPU práce na vlákno z poolu (≈ go f())
Func<Task<User>> later = () => GetUserAsync(1, ct);   // odložená práce = delegát
```

| | Go | TS | Python | C# |
|---|---|---|---|---|
| zavolání `f()` | proběhne celá | **běží hned** do prvního `await` | vrátí korutinu, **neběží nic** | **běží hned** do prvního nehotového `await` |
| start na pozadí | `go f()` | samotné `f()` | `asyncio.create_task(f())` | samotné `f()`; CPU práce `Task.Run(f)` |
| odložená práce | `func()` | `() => f()` | korutina `f()` | `Func<Task<T>>` |
| čekání na výsledek | channel / `wg.Wait()` | `await p` | `await task` | `await task` |

**Co z `async` udělá kompilátor:** **stavový automat** — typ s polem `state`
(u kterého `await` jsi), lokálními proměnnými jako poli a metodou `MoveNext()`.
`await x` znamená „je-li `x` hotový, pokračuj synchronně; jinak ulož stav,
zaregistruj `MoveNext` jako continuation na `x` a vrať se". Žádný zelený thread,
jen callback, který napsal kompilátor. Proto async metoda běží **synchronně**, dokud
nenarazí na nehotový awaitable (cache hit proběhne celý na volajícím vlákně),
a výjimka v ní nevyletí při zavolání, ale **uloží se do Tasku** a vyletí na `await`.

### „Co to vypíše?"

```csharp
static async Task Child(string name)
{
    Console.WriteLine($"{name}1");
    await Task.Yield();                        // skutečné přerušení: zbytek jde do fronty poolu
    Console.WriteLine($"{name}2");
}

var a = Child("A");                            // A1 se vypíše HNED
Console.WriteLine("M1");
await a;
Console.WriteLine("M2");
```

Výstup: `A1 M1 A2 M2` (`examples/01`, bod 1). Tělo `Child` běží synchronně až po
`Task.Yield()`, teprve pak dostane slovo `M1`. V Pythonu by bylo `M1 A1 A2 M2`
(korutina je líná), v JS stejně jako tady.

### Zapomenutý `await` 🧨

```csharp
SaveAsync(order);                              // warning CS4014 — ber ho jako chybu
```

Práce běží dál a výjimka skončí v Tasku, na který nikdo nečeká — **nikdo se o ní
nedozví** (`examples/01`, bod 4). Fire-and-forget v ASP.NET Core patří do
`BackgroundService` nebo fronty (G5), ne do `_ = SaveAsync(...)`.

> Věta na pohovor: **„Task je hot jako Promise: zavolání async metody ji rozběhne
> synchronně až po první nehotový await. Kompilátor z metody udělá stavový automat,
> await je registrace continuation. Odloženou práci předávám jako Func<Task>."**

## 3. Sekvenčně vs souběžně

```csharp
// 🐢 sekvenčně — 3 × 50 ms
foreach (var id in ids) users.Add(await GetUserAsync(id, ct));

// 🚀 souběžně — ~50 ms, výsledky v pořadí vstupu
var users = await Task.WhenAll(ids.Select(id => GetUserAsync(id, ct)));

// 🚀 taky souběžně: oba Tasky už běží, dva await za sebou jen sbírají výsledky
var userTask = GetUserAsync(id, ct);
var ordersTask = GetOrdersAsync(id, ct);
var (user, orders) = (await userTask, await ordersTask);
```

`examples/01`, bod 3: 156 / 51 / 50 ms. Třetí tvar je v Pythonu past, v C# je OK —
**pokud Tasky vzniknou dřív, než na ně čekáš**. 🧨 LINQ je líný (G2):
`foreach (var t in ids.Select(Get)) await t;` vytváří Task až při výčtu → **sekvenční**.

## 4. Kombinátory — tabulka, kterou chceš umět naslepo

| C# | Čeká na | Výsledek | Při chybě | Go | TS | Python |
|---|---|---|---|---|---|---|
| `await Task.WhenAll(ts)` | všechny | `T[]` ve **stejném pořadí** | počká na **všechny**, pak vyhodí **první** výjimku; nic neruší | `WaitGroup` + první chyba | `Promise.all` (ten nečeká) | `gather` |
| `WhenAll` + `try { await t }` pro každý | všechny | hodnoty i chyby, pořadí vstupu | nevyhodí | `WaitGroup` + slice chyb | `Promise.allSettled` | `gather(return_exceptions=True)` |
| `await Task.WhenAny(ts)` | první hotový (i chybou) | ten **Task** (`await` ho rozbal) | nevyhodí; ostatní běží dál | `select` | `Promise.race` | `wait(FIRST_COMPLETED)` |
| `await foreach (var t in Task.WhenEach(ts))` (.NET 9+) | postupně | Tasky v pořadí **doběhnutí** | vyletí na `await t` | `for r := range results` | — | `as_completed` |
| `Parallel.ForEachAsync(src, opts, body)` | všechny | nic — zapisuj přes index | zruší ostatní, vyhodí první | `errgroup` + `SetLimit` | — | semafor + `TaskGroup` |
| linked CTS + `WhenAll` (sekce 4.1) | všechny | `T[]` | **zruší sourozence**, počká, vyhodí původní | `errgroup.WithContext` | `AbortController` ručně | `TaskGroup` |

### 4.1 `await WhenAll` vyhodí jen první výjimku a NIC NERUŠÍ ⚠️

```csharp
var all = Task.WhenAll(FailAsync("a", 40), FailAsync("b", 5), OkAsync("c", 1));
try { await all; }
catch (Exception e)                            // InvalidOperationException: fail a — JEN jedna
{
    var every = all.Exception!.InnerExceptions;   // AggregateException se všemi (tady 2)
}
```

- `await` z `AggregateException` vybalí **první** vnitřní výjimku (ať jde chytat
  `catch (HttpRequestException)`); všechny jsou v `all.Exception`. Pořadí nespoléhej:
  v `examples/02` je první „a", ačkoli „b" spadlo dřív. `.Wait()`/`.Result` hodí celou `AggregateException`.
- `WhenAll` při chybě **počká na všechny ostatní** a nic neruší: requesty letí dál
  a jejich výsledky se zahodí (`examples/02`, bod 2: chyba po 5 ms, catch po 60 ms).

**Oprava = linked `CancellationTokenSource`** — obdoba `errgroup.WithContext`:

```csharp
using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);

async Task<T> One(Func<CancellationToken, Task<T>> fn)
{
    try { return await fn(cts.Token); }
    catch { cts.Cancel(); throw; }             // první chyba → zruš ostatní, výjimku pusť dál
}

return await Task.WhenAll(fns.Select(One));    // počká i na úklid zrušených
```

Ven vyletí původní chyba, ne OCE sourozenců: zrušené Tasky jsou **Canceled**, ne
Faulted, a `WhenAll` nese jen výjimky Faulted (`examples/02`, bod 4).

> Věta na pohovor: **„await WhenAll hodí jen první výjimku, všechny jsou v task.Exception
> jako AggregateException. A WhenAll nic neruší — na fail-fast se zrušením si udělám
> linked CancellationTokenSource a v catch ho zruším, jako errgroup.WithContext."**

## 5. `CancellationToken` — Go `ctx`, jen jménem

Tady C# a Go myslí **stejně**: zrušení je signál předávaný **explicitně parametrem**
každou vrstvou; co token nedostane, nezrušíš. (V Pythonu přiletí `CancelledError` sám.)

| Go | C# |
|---|---|
| `ctx context.Context` jako první parametr | `CancellationToken ct = default` jako **poslední** parametr |
| `ctx, cancel := context.WithCancel(parent)` | `using var cts = CancellationTokenSource.CreateLinkedTokenSource(parent)` |
| `cancel()` | `cts.Cancel()` / `await cts.CancelAsync()` |
| `context.WithTimeout(ctx, d)` | `cts.CancelAfter(d)` nebo `new CancellationTokenSource(d)` |
| `<-ctx.Done()` v `select` | `ct.IsCancellationRequested`, `ct.Register(...)`, nebo nechat hodit API |
| `if err := ctx.Err(); err != nil { return err }` | `ct.ThrowIfCancellationRequested()` |
| `errors.Is(err, context.Canceled)` | `catch (OperationCanceledException)` |
| `r.Context()` v handleru | parametr `CancellationToken ct` v minimal API endpointu (= `HttpContext.RequestAborted`) |
| `defer cancel()` | `using var cts = …` — CTS drží timer, **Dispose**! |

- **Typy výjimek:** základ je `OperationCanceledException` (OCE). `Task.Delay`,
  `HttpClient` a spol. hází jeho podtřídu `TaskCanceledException`;
  `ThrowIfCancellationRequested` hází čistou OCE. **Chytej vždy OCE** — chytá obě.
- Async metoda, ze které vyletí OCE, skončí jako **Canceled**, ne Faulted.
- **Nespolkni ho.** `catch (Exception)` chytí i OCE 🧨. Ve smyčce workera to
  znamená, že zrušení zapadne a smyčka jede dál — v `examples/04`, bod 4 se po
  zrušení točila naprázdno a za 100 ms udělala přes 17 000 kol. Správně:

```csharp
catch (Exception e) when (e is not OperationCanceledException) { log(e); }   // zrušení proletí
catch (Exception e) when (!ct.IsCancellationRequested) { log(e); }           // přesnější: jen NAŠE zrušení
```

  Druhý tvar je lepší, když voláš `HttpClient`: jeho timeout hází
  `TaskCanceledException` (od .NET 5 s `InnerException` typu `TimeoutException`),
  ačkoli tvůj token zrušený není — a to je normální chyba requestu, ne zrušení.
- **CPU smyčka** bez await zrušit nejde, dokud se sama nezeptá:
  `if (i % 100_000 == 0) ct.ThrowIfCancellationRequested();` (`examples/04`, bod 5).

> Věta na pohovor: **„CancellationToken je Go ctx: předávám ho explicitně jako poslední
> parametr až do I/O. Zrušení je OperationCanceledException — chytám ji filtrem
> when, aby ji catch (Exception) nespolkl."**

## 6. Timeout — `CancelAfter` vs `WaitAsync` 🧨

```csharp
// ✅ timeout, který práci OPRAVDU zruší (≈ context.WithTimeout)
using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
cts.CancelAfter(TimeSpan.FromSeconds(2));
try
{
    return await client.GetFromJsonAsync<User>(url, cts.Token);
}
catch (OperationCanceledException) when (!ct.IsCancellationRequested)
{
    throw new TimeoutException("user service timeout");   // zrušil to NÁŠ timeout, ne volající
}

// 🧨 jen přestane čekat; request letí dál (≈ Promise.race)
var user = await client.GetFromJsonAsync<User>(url).WaitAsync(TimeSpan.FromSeconds(2));
```

`Task.WaitAsync(timeout, ct)` (.NET 6+) hodí `TimeoutException`, ale **o práci nic
neví** — nemá jak ji zrušit. V `examples/04`, bod 2 vyletí timeout po 22 ms a request
doběhne po 104 ms; výsledek nikdo nechce. `WaitAsync` patří jen nad operaci, která
token nebere (cizí knihovna) — víš, že ji necháváš běžet.

Linked token rozliší **kdo** to zrušil: `ct.IsCancellationRequested` → klient
odešel, propusť OCE; jinak vypršel tvůj timeout → 504 (`examples/04`, bod 3).
`HttpClient.Timeout` (výchozí 100 s) platí navíc ke tvému tokenu.

## 7. Concurrency limit — worker pool v C#

`await Task.WhenAll(ids.Select(FetchAsync))` na 10 000 ID = **10 000 requestů
naráz** (`examples/03`: max souběžně 50 z 50). „API snese 5 souběžně" je nejčastější
async live-coding úloha; C# verze `errgroup.SetLimit(5)` má tři tvary.

**Tvar A — `SemaphoreSlim` + `WhenAll`** (umět naslepo; drill 04):

```csharp
static async Task<TOut[]> MapWithConcurrency<TIn, TOut>(
    IReadOnlyList<TIn> items, int limit,
    Func<TIn, CancellationToken, Task<TOut>> fn, CancellationToken ct = default)
{
    using var sem = new SemaphoreSlim(limit);

    async Task<TOut> One(TIn item)
    {
        await sem.WaitAsync(ct);               // nejdřív slot…
        try
        {
            ct.ThrowIfCancellationRequested(); // slot mohl uvolnit právě zrušený worker
            return await fn(item, ct);         // …teprve pak fn
        }
        finally { sem.Release(); }             // vždy, i při chybě
    }

    return await Task.WhenAll(items.Select(One));   // pořadí drží WhenAll
}
```

- 🧨 **Semafor musí stát PŘED zavoláním `fn`.** `items.Select(x => fn(x, ct))`
  a semafor až kolem `await` je pozdě — Task je hot, všechny už běží.
- Dávky po `limit` **nejsou pool**: jedna pomalá položka zdrží celou dávku.
- 🧨 **`WaitAsync(ct)` sám nestačí:** zrušený worker ve `finally` uvolní slot dřív,
  než se zruší čekající, a ten slot vyhraje. Změřeno: bez kontroly po získání slotu
  po zrušení startovaly další položky v 1 901 z 2 000 běhů, s ní v žádném.

**Tvar B — `Parallel.ForEachAsync`** (.NET 6+), vestavěný pool:

```csharp
var results = new TOut[items.Count];
await Parallel.ForEachAsync(Enumerable.Range(0, items.Count),
    new ParallelOptions { MaxDegreeOfParallelism = 5, CancellationToken = ct },
    async (i, token) => results[i] = await fn(items[i], token));
```

Při první chybě zruší ostatní, po zrušení nic nového nespustí. Výchozí
`MaxDegreeOfParallelism` je počet jader — na I/O ho nastav vždy. **Tvar C** = N
workerů nad `Channel<T>` (sekce 8, drill 05), když práce přitéká průběžně.

> Věta na pohovor: **„WhenAll přes všechno je neomezená souběžnost. Limit je
> SemaphoreSlim kolem volání uvnitř každého Tasku, Parallel.ForEachAsync
> s MaxDegreeOfParallelism, nebo N workerů nad channelem."**

## 8. `System.Threading.Channels` — Go channely

| Go | C# |
|---|---|
| `make(chan T, 100)` | `Channel.CreateBounded<T>(100)` |
| `make(chan T)` (unbuffered) | nemá přesnou obdobu; nejblíž `CreateBounded<T>(1)` |
| `ch <- v` (blokuje, když je plno) | `await ch.Writer.WriteAsync(v, ct)` |
| `v := <-ch` | `await ch.Reader.ReadAsync(ct)` |
| `for v := range ch` | `await foreach (var v in ch.Reader.ReadAllAsync(ct))` |
| `close(ch)` | `ch.Writer.Complete()` (nebo `Complete(exception)`) |
| `select { case ch <- v: default: }` | `ch.Writer.TryWrite(v)` → `false`, když je plno |

```csharp
var jobs = Channel.CreateBounded<Job>(100);    // plný channel = producent čeká (backpressure)

var workers = Enumerable.Range(0, 5).Select(_ => Task.Run(async () =>
{
    await foreach (var job in jobs.Reader.ReadAllAsync(ct))   // ≈ for job := range jobs
    {
        try { await HandleAsync(job, ct); }
        catch (Exception e) when (!ct.IsCancellationRequested) { log(e); }  // chyba nezabije workera
    }
})).ToArray();

foreach (var job in source) await jobs.Writer.WriteAsync(job, ct);
jobs.Writer.Complete();                        // ≈ close(jobs) — bez toho workeři visí navždy
await Task.WhenAll(workers);                   // ≈ wg.Wait()
```

- `ReadAllAsync` končí, až je channel **zavřený a prázdný** — prázdný chvilku
  nestačí. `while (reader.TryRead(out var x))` skončí při první prázdné chvíli 🧨.
- Bounded = backpressure: producent zapisuje jen tak rychle, jak se čte
  (`examples/05`, bod 1). Jinou politiku nastavíš přes `FullMode` (`DropOldest`…).
- `Complete(ex)` je „close s chybou", čtenář ji dostane na konci čtení (bod 3).
- V ASP.NET Core typická fronta mezi endpointem a `BackgroundService` (G5).

## 9. Blokování: `.Result`, `.Wait()` a `async void` 🧨

```csharp
var user = GetUserAsync(1).Result;             // 🧨 sync-over-async
GetUserAsync(1).Wait();                        // 🧨 totéž, hází AggregateException
GetUserAsync(1).GetAwaiter().GetResult();      // 🧨 totéž, jen hodí původní výjimku
```

Dva různé problémy:

1. **Deadlock se `SynchronizationContext`.** WinForms/WPF a starý ASP.NET (.NET
   Framework) pouští continuation **zpátky na původní vlákno**. `.Result` to vlákno
   zablokuje a continuation, která by Task dokončila, na něj čeká navždy.
   Klasická otázka, i když ASP.NET Core kontext **nemá**.
2. **Hladovění thread poolu** (ASP.NET Core). Blokované vlákno nedělá nic jiného,
   pool přidává nová jen postupně a requesty čekají na vlákno, ne na I/O.
   `examples/04`, bod 6 (pool zmenšený na 4 vlákna): 32 × 50 ms přes `await`
   **53 ms**, přes `.Wait()` **1 015 ms**. V produkci roste latence všech endpointů naráz.

Pravidlo: **async all the way** — od endpointu po driver; synchronně nejvýš jednou na kraji.

**`async void` 🧨** — Task neexistuje, takže výjimku nemá kam uložit. Vyletí přímo
na thread pool a **shodí celý proces** (ověřeno: `Unhandled exception`, exit 134);
`try/catch` kolem volání ji nechytí. Volající ani neví, kdy metoda skončila.
`async void` jen pro event handlery (`button.Click += async (s, e) => …`). Pozor
i na lambdy: `Action a = async () => …` je `async void`; `list.ForEach(async x => …)`
taky — použij `foreach` + `await`.

> Věta na pohovor: **„.Result je sync-over-async: s SynchronizationContextem
> deadlock, v ASP.NET Core bez kontextu thread pool starvation. Async all the way,
> a async void jen pro event handlery, protože jeho výjimka shodí proces."**

## 10. Zámky a races — tady jsou vlákna skutečná

V asyncio je kód mezi awaity atomický. **V C# ne** — continuations běží paralelně
na víc vláknech, takže `count++` ze dvou Tasků je data race jako v Go.

| Go | C# | Pozn. |
|---|---|---|
| `sync.Mutex` | `lock (gate) { … }`; od C# 13 `private readonly Lock _gate = new();` | **nesmí obsahovat `await`** |
| `atomic.AddInt64` | `Interlocked.Increment(ref n)`, `Interlocked.CompareExchange` | |
| `sync.Map` | `ConcurrentDictionary<K,V>` | `GetOrAdd` factory může běžet víckrát |
| `chan struct{}` s kapacitou N | `SemaphoreSlim(N)` | async: `WaitAsync` |
| `singleflight.Group` | `ConcurrentDictionary<K, Lazy<Task<V>>>` | |

**`lock` s `await` nejde:** `error CS1996: Cannot await in the body of a lock
statement`. Důvod: `lock` (Monitor) patří **vláknu**, a po `await` můžeš být na
jiném. Async mutex = **`SemaphoreSlim(1, 1)`**:

```csharp
private readonly SemaphoreSlim _gate = new(1, 1);

await _gate.WaitAsync(ct);
try
{
    if (!_cache.TryGetValue(key, out var value))
        _cache[key] = value = await LoadAsync(key, ct);   // await uvnitř je OK
    return value;
}
finally { _gate.Release(); }                   // vždy ve finally
```

Není reentrantní (druhé `WaitAsync` v tomtéž toku = deadlock) a serializuje i jiné klíče.
**Check-then-act přes `await`** je race i bez víc vláken (`examples/03`, bod 4):

```csharp
if (!_cache.TryGetValue(key, out var hit))     // check
    _cache[key] = hit = await LoadAsync(key);  // 🧨 act až po await — tři volání = tři Load
```

Opravy: `SemaphoreSlim(1,1)` výše, nebo **ukládej Task, ne hodnotu** (singleflight):

```csharp
private readonly ConcurrentDictionary<string, Lazy<Task<User>>> _flights = new();

Task<User> GetAsync(string key) =>
    _flights.GetOrAdd(key, k => new Lazy<Task<User>>(() => LoadAsync(k))).Value;
```

Proč `Lazy`: `GetOrAdd` je atomický jen pro **zápis**, factory může běžet souběžně
víckrát (`examples/03`: factory 4×, ve slovníku 1 hodnota). Factory s `LoadAsync`
by ho spustila 4×; `Lazy` vznikne víckrát, ale `.Value` dostane jen vítěz.
Selhaný Task z cache vyhoď.

> Věta na pohovor: **„V C# běží continuations paralelně, takže sdílený stav je
> data race jako v Go. lock nejde přes await (CS1996), async zámek je SemaphoreSlim(1,1);
> check-then-act přes await řeším zámkem nebo cache Tasků přes Lazy."**

## 11. Retry s exponential backoff + jitter

Stejné jako v Go, TS i Pythonu: `delay = base * 2^attempt`, strop, náhodný jitter
(„thundering herd"). C# specifika: čas přes **`TimeProvider`** (.NET 8+), filtr `when`
a token všude.

```csharp
public static async Task<T> RetryAsync<T>(
    Func<int, CancellationToken, Task<T>> fn,  // funkce, ne Task — Task je hot a jednorázový
    RetryOptions o, CancellationToken ct = default)
{
    for (var attempt = 0; ; attempt++)
    {
        ct.ThrowIfCancellationRequested();
        try
        {
            return await fn(attempt, ct);
        }
        catch (Exception e) when (!ct.IsCancellationRequested && attempt < o.Retries && o.ShouldRetry(e))
        {
            // filtr false → výjimka letí ven beze změny: zrušení, poslední pokus, 4xx
        }
        var capMs = Math.Min(o.MaxDelay.TotalMilliseconds, o.BaseDelay.TotalMilliseconds * Math.Pow(2, attempt));
        await Task.Delay(TimeSpan.FromMilliseconds(o.Rand() * capMs), o.Time, ct);   // full jitter
    }
}
```

Na co se ptají:

- **Filtr `when` místo `catch` + `throw;`**: při `false` se výjimka vůbec nechytí,
  zásobník se neodvine a crash dump ukáže místo vzniku.
- **Zrušení:** token jde do `fn` **i** do `Task.Delay`, jinak zrušení během backoffu
  počká, až backoff doběhne. Zrušení se neretryuje (`!ct.IsCancellationRequested`).
- **Testovatelnost:** `Task.Delay(delay, timeProvider, ct)`; v testu `FakeTimeProvider`
  a `fake.Advance(…)` — timery vyprší bez čekání. Náhoda jako `Func<double>`.
- Retryuj jen **retryable** chyby (síť, 5xx, 429), ne 400/404 → `ShouldRetry`.
- Retry **neidempotentní** operace (POST platby) bez idempotency key = dvojí platba.
- V produkci **Polly** / `Microsoft.Extensions.Http.Resilience` (`AddStandardResilienceHandler`).
  Na pohovoru napiš ručně (exercise).

## 12. `ValueTask`, `ConfigureAwait(false)`, `AsyncLocal` — jeden odstavec každé

**`ValueTask<T>`** je struct: buď hotová hodnota, nebo obal Tasku. Šetří alokaci,
když metoda většinou skončí synchronně (cache hit) — vrací ho třeba
`Stream.ReadAsync(Memory<byte>)`. Cena: **awaitnout jen jednou**, nikdy souběžně,
`.Result` na nehotový je nedefinované chování; víc potřeb → `.AsTask()`. Ve vlastním
kódu vracej `Task`, dokud profiler neřekne jinak.

**`ConfigureAwait(false)`** = „continuation nemusí zpátky na zachycený
`SynchronizationContext`". V **knihovnách** za každým `await`: zrychlí to a brání
deadlocku ze sekce 9, když knihovnu někdo zavolá přes `.Result` z UI. V ASP.NET Core
aplikaci kontext není, nedělá nic a nepíše se.

**`AsyncLocal<T>`** — hodnota vázaná na logický tok volání, obdoba `ctx.Value(key)`
a `contextvars`. Teče přes `await` i do `Task.Run`; dítě dostane kopii, jeho změna
se rodiči nevrátí (ověřeno). Stojí na něm `Activity.Current` (trace id),
`IHttpContextAccessor` a logovací scopes. Sám ho píšeš zřídka — parametr je lepší.

## 13. Shrnutí — pravidla do kapsy

1. Žádný event loop: Task běží na **thread poolu**, continuation na libovolném vlákně → skutečné data races.
2. `Task` je **hot**: async metoda běží synchronně do prvního nehotového `await`. Odložená práce = `Func<Task<T>>`.
3. `async` = stavový automat; výjimka se uloží do Tasku a vyletí na `await`. Zapomenutý `await` (CS4014) = tichá ztráta chyby.
4. `await WhenAll` = počká na všechny, hodí **první** výjimku; všechny jsou v `task.Exception`. **Nic neruší.**
5. Fail-fast se zrušením = linked `CancellationTokenSource` + `catch { cts.Cancel(); throw; }` (≈ `errgroup.WithContext`).
6. `CancellationToken` = Go `ctx`: poslední parametr, předat **až do I/O**. Chytej `OperationCanceledException`, CTS dispose.
7. `catch (Exception)` spolkne zrušení → `when (!ct.IsCancellationRequested)`.
8. Timeout = `CancelAfter` na linked tokenu. `WaitAsync(timeout)` jen přestane čekat 🧨.
9. Limit = `SemaphoreSlim` **před** voláním (+ kontrola tokenu po získání slotu), `Parallel.ForEachAsync`, nebo workeři nad `Channel<T>`.
10. Channel: bounded = backpressure, `Complete()` = `close`, `ReadAllAsync` = `range`.
11. `.Result`/`.Wait()` = deadlock (s kontextem) nebo starvation (ASP.NET Core). `async void` shodí proces.
12. `lock` bez `await` (CS1996) → `SemaphoreSlim(1,1)`. `GetOrAdd` factory běží víckrát → `Lazy<Task<T>>`.
13. Retry: funkce, filtr `when`, jitter, `TimeProvider` + token do `Task.Delay`.

## Kontrolní otázky

1. Napíšeš `var users = await Task.WhenAll(ids.Select(id => FetchAsync(id, ct)));`
   a třetí `FetchAsync` selže po 5 ms, zatímco ostatní trvají sekundu. Kdy se
   dostaneš do `catch`, co v něm chytíš, kde najdeš ostatní chyby — a jak kód
   změníš, aby se choval jako `errgroup.WithContext`?
2. Co vypíše tenhle kód a proč? Čím se liší Python?
   `static async Task F() { Console.WriteLine("f"); await Task.Delay(10); Console.WriteLine("g"); }`
   a v `Main`: `var t = F(); Console.WriteLine("a"); await t; Console.WriteLine("b");`
   (Odpověď: `f a g b` — Task je hot, tělo běží synchronně do prvního nehotového
   `await`. V Pythonu `a f g b`, korutina je líná.)
3. Endpoint v ASP.NET Core volá `_client.GetAsync(url).WaitAsync(TimeSpan.FromSeconds(2))`
   a worker ve smyčce má `try { await ProcessAsync(job, ct); } catch (Exception e) { log(e); }`.
   Při deployi se worker neukončí a downstream služba hlásí requesty, které nikdo
   nečte. Proč — a jak oba řádky opravíš?
