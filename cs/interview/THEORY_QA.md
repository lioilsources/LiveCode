# THEORY Q&A — C# / .NET / ASP.NET Core backend

> Otázky, které padají na ústní části a „mezi řečí" při live codingu.
> Odpovědi jsou psané tak, **jak je říct nahlas**: nejdřív jedna věta
> (jádro), pak 2–4 body detailu, pak případně příklad. Česky s anglickými
> termíny — tak, jak se o tom mluví v týmu.
>
> Trénink: přečti otázku, **odpověz nahlas** (klidně do telefonu), pak porovnej.
> Jádro řekni celé a **zastav se** — detail přidej, až když se interviewer doptá.
> Kdo zná Go, má výhodu — u každé otázky je, jak ji využít.

---

## Q1. Co znamená „managed" kód? CLR, IL a JIT?

**Jádro:** *„Kompilátor C# nevyrábí strojový kód, ale IL v assembly; za běhu ho
CLR přeloží JITem na nativní kód metodu po metodě a „managed" znamená, že
paměť, typovou bezpečnost a výjimky hlídá runtime — hlavně garbage collector."*

- **Roslyn** → `.dll` s IL a metadaty (typy, signatury). Metadata čte i reflexe
  a z nich staví DI kontejner, model binding nebo serializace.
- **JIT** přeloží metodu při prvním volání. **Tiered compilation**: nejdřív
  rychlý neoptimalizovaný překlad (rychlý start), horké metody pak znovu
  s optimalizacemi a **Dynamic PGO** (podle skutečného běhu) — služba se po
  startu „zahřívá".
- Na start: **ReadyToRun** (předkompilovaný kód, JIT zůstává) nebo **Native
  AOT** — jedna binárka bez JITu, rychlý start a malá paměť, ale omezená
  reflexe a dynamický kód (proto source generátory pro JSON a minimal API).
- Generika jsou **reified**: `List<int>` má vlastní nativní kód bez boxingu,
  referenční typy sdílí jednu kopii. Typ `T` je za běhu známý (`typeof(T)`).

**Go most:** *„Go kompiluje rovnou do nativní binárky — to je v .NET Native AOT.
Běžná .NET služba je spíš jako JVM: IL plus JIT, který optimalizuje podle toho,
co kód za běhu opravdu dělá. Cena je pomalejší start, výhoda reflexe, na které
stojí celé ASP.NET Core."*

---

## Q2. Jak funguje garbage collector? A k čemu je `IDisposable`? ⚠️

**Past:** říct „`Dispose` uvolní paměť" nebo „`using` je kvůli GC". Paměť
uvolňuje jen GC; `IDisposable` je o **jiných zdrojích**.

**Jádro:** *„GC je generační a kompaktující — nové objekty jdou do gen 0, které se
uklízí často a levně, přeživší postupují do gen 1 a 2; `IDisposable` s pamětí
nemá nic společného, slouží k deterministickému uvolnění zdrojů, o kterých GC
neví — spojení, souborů, zámků."*

- Generační hypotéza: většina objektů umře mladá (DTO requestu, stringy) →
  gen 0 kolekce je rychlá. Drahá je **gen 2** (full GC). Živé objekty se
  **přesouvají** (compaction), proto žádná fragmentace — kromě LOH.
- **LOH** (large object heap): objekty od 85 000 bajtů jdou rovnou do gen 2
  (ověřeno: `GC.GetGeneration(new byte[85_000])` → 2) a ve výchozím stavu se
  nekompaktují. Velké buffery opakovaně → `ArrayPool<T>.Shared`.
- **Workstation vs Server GC**: ASP.NET Core projekty (`Microsoft.NET.Sdk.Web`)
  mají ve výchozím stavu Server GC — heap a GC vlákno na jádro, propustnost
  za cenu paměti; od .NET 9 se velikost přizpůsobuje zátěži (DATAS).
- `using var conn = ...` = `try…finally { conn.Dispose(); }` — vrátí spojení do
  poolu **teď**, ne až při příští GC. Finalizer je jen záchranná síť.
  Leaky v .NET nejsou „zapomenutý free", ale **živé reference**: statický
  `Dictionary` jako cache, nepřihlášené odběry `event`, captive dependency (Q11).
- ⚠️ `HttpClient` je výjimka z „vždy `using`": `new HttpClient()` na každý request
  vyčerpá sockety → `IHttpClientFactory` nebo jedna sdílená instance.

**Go most:** *„Go má konkurentní mark-and-sweep bez generací a bez přesouvání
a hodně alokací schová escape analýza na stack. .NET GC je generační
a kompaktující. `using` je `defer x.Close()` — v obou jazycích GC zavře
spojení až „někdy", proto se zavírá explicitně."*

---

## Q3. Value vs reference typy — a co je boxing?

**Jádro:** *„`struct` je hodnota, která se při přiřazení a předání **kopíruje**
a žije inline — na stacku nebo uvnitř objektu; `class` je reference na objekt na
haldě; boxing je převod hodnoty na `object` nebo interface, který ji zkopíruje
do nové alokace na haldě."*

- Předává se **vždy hodnotou** — u `class` se kopíruje reference, takže metoda
  objekt změnit může, ale přiřazení do parametru se volajícího nedotkne.
  Skutečné „by reference" je `ref` / `out` / `in`.
- **Boxing** vzniká skrytě: `object o = 42`, struct předaný jako interface,
  staré negenerické kolekce (`ArrayList`), `Enum.HasFlag` ve starých runtime.
  Stojí alokaci a kopii — v horké smyčce měřitelné. Generika (`List<int>`)
  ho odstranila.
- **Pasti structů:** mutace kopie (`list[0].X = 1` nejde přeložit — CS1612,
  property vracející struct vrací kopii — GOTCHAS #2), velký struct = drahé
  kopie. Pravidlo: struct malý (řádově do 16 bajtů) a **immutable**
  (`readonly struct`, `readonly record struct`).
- `string` je referenční typ, ale immutable a `==` porovnává obsah — chová se
  „jako hodnota" (GOTCHAS #6).

**Go most:** *„Struct je Go struct a class je `*T`. Rozdíl: v Go volím hodnotu
nebo pointer při každém použití, v C# jednou při definici typu. A interface
nad structem v Go taky alokuje — to je boxing."*

---

## Q4. `record` vs `class` vs `struct` — jak funguje rovnost?

**Jádro:** *„`class` se porovnává referencí, `record` hodnotou — kompilátor mu
vygeneruje `Equals`, `GetHashCode`, `==`, `ToString` a `with` přes všechny
vlastnosti; rovnost je ale mělká, takže `List` uvnitř recordu se porovná
referencí."*

| | Alokace | `==` default | Mutabilita | Kam |
|---|---|---|---|---|
| `class` | halda | reference | libovolná | služby, entity EF Core |
| `record` (class) | halda | hodnoty vlastností | positional = `init`-only | DTO, příkazy, události |
| `struct` | inline | `==` není (bez přetížení) | pozor na kopie | malé hodnoty (`Money`, souřadnice) |
| `record struct` | inline | hodnoty | `readonly record struct` | malé immutable hodnoty |

- `record Order(int Id, List<string> Tags)` — dvě instance se stejným obsahem
  listu: `==` → `False` (ověřeno). Kolekce v recordu: `IReadOnlyList` a vlastní
  porovnání, nebo s tím počítat.
- Přepisuju-li `Equals`, vždy i `GetHashCode` — jinak se objekt ztratí
  v `Dictionary` a `HashSet`. Klíč slovníku nesmí měnit hash za běhu.
- `with` je **mělká** kopie: `order with { Id = 2 }` sdílí tentýž `Tags` list.
- ⚠️ Entity EF Core jako `record` ne — change tracker stojí na identitě.

**Go most:** *„Go struct se porovná `==` po polích, ale se slicem uvnitř se
nepřeloží vůbec. C# record to přeloží a slice-like pole porovná referencí —
tiše. `with` je kopie structu s přepsaným polem."*

---

## Q5. Co je deferred execution v LINQ?

**Jádro:** *„`Where`, `Select` a spol. nic nespočítají — postaví jen popis
dotazu, který se vykoná až při výčtu (`foreach`, `ToList`, `Count`, `First`),
a to **pokaždé znovu**, takže vidí aktuální data a vedlejší efekty se opakují."*

- Líné: `Where`, `Select`, `SelectMany`, `OrderBy`, `GroupBy`, `Skip`/`Take`.
  Okamžité: `ToList`, `ToArray`, `ToDictionary`, `Count`, `Sum`, `Any`,
  `First`, `Single`.
- Důsledky: dotaz vidí prvky přidané **po** jeho definici (GOTCHAS #3);
  dvojí výčet `IEnumerable` = dvojí práce nebo dvojí SQL dotaz (GOTCHAS #4).
  Analyzér / Rider hlásí „possible multiple enumeration".
- Pravidlo: z metody vracím materializovaný `IReadOnlyList<T>`, líné
  `IEnumerable` jen u streamů a velkých dat.
- `IEnumerable<T>` se vykonává v paměti (delegáty), `IQueryable<T>` je
  **expression tree**, který provider (EF Core) přeloží do SQL — viz Q16.

**Go most:** *„Je to iterátor jako `iter.Seq` v Go 1.23 nebo generátor
v Pythonu — producent počítá, až když konzument táhne. Rozdíl proti Python
generátoru: LINQ dotaz nad listem se dá projít znovu, jen se pokaždé spočítá
od začátku."*

---

## Q6. Co dělá `async`/`await` pod kapotou? ⚠️

**Past:** říct „`async` pustí metodu na jiném vlákně". Nepustí — běží
synchronně až do prvního `await`, který opravdu čeká.

**Jádro:** *„Kompilátor přepíše `async` metodu na stavový automat: běží
synchronně do prvního `await` na nedokončený `Task`, tam si uloží stav,
zaregistruje pokračování a vrátí volajícímu `Task` — vlákno se vrátí do thread
poolu a během čekání na I/O žádné vlákno neblokuje."*

- Po dokončení I/O (epoll / kqueue / IOCP) runtime naplánuje pokračování na
  **thread pool** — může doběhnout na jiném vlákně, než začalo.
- `Task` je **eager**: zavoláním `async` metody práce startuje hned (jako
  Promise v JS, na rozdíl od Python korutiny). `await` jen čeká na výsledek.
- **SynchronizationContext**: UI a klasické ASP.NET vracely pokračování na
  původní vlákno. **ASP.NET Core žádný nemá** → `ConfigureAwait(false)` v kódu
  aplikace nic nemění; v knihovnách se pořád píše.
- Výjimka uvnitř se uloží do `Task` a vyhodí se při `await`. `async void`
  výjimku nemá kam uložit → shodí proces (GOTCHAS #10); jen pro event handlery.
- `Task.Run` = práce na thread poolu — pro CPU práci, ne na „udělání async"
  z blokujícího volání v ASP.NET.

**Go most:** *„Výsledek je jako goroutina blokovaná na I/O — vlákno OS se
neblokuje. Jen Go to dělá v runtime s vlastním stackem goroutiny a nevidím to,
C# to dělá v kompilátoru a v signatuře mám `Task`. Proto se async šíří nahoru
celým call stackem."*

---

## Q7. Proč nepoužívat `.Result` a `.Wait()`? ⚠️

**Jádro:** *„Je to sync-over-async: blokuje vlákno, dokud asynchronní práce
neskončí — s jednovláknovým SynchronizationContextem to je deadlock a v ASP.NET
Core, kde kontext není, to pod zátěží vyhladoví thread pool."*

- **Deadlock** (UI, WinForms, klasické ASP.NET): `.Result` drží jediné vlákno
  kontextu a pokračování po `await` čeká ve frontě na **totéž** vlákno.
  Ukázka s vlastním kontextem a timeoutem: GOTCHAS #14.
- **Thread-pool starvation** (ASP.NET Core): každý request blokuje jedno
  vlákno; pool přidává nová vlákna pomalu (heuristika, ne stovky naráz), takže
  latence skokově roste, i když CPU nic nedělá. Diagnostika: `dotnet-counters`
  — délka fronty thread poolu a počet vláken rostou.
- `.Result` / `.Wait()` balí výjimku do `AggregateException`;
  `GetAwaiter().GetResult()` vyhodí původní — ale blokuje stejně.
- Fix: **async all the way** — `async Task Main`, async controllery i minimal API
  handlery, `await` v testech. Starší kód s `.Result` se opravuje odspodu
  nahoru, ne `Task.Run(...).Result`.

**Go most:** *„V Go je blokování zadarmo — zaparkuje goroutinu a scheduler jede
dál. V .NET blokuju skutečné vlákno OS z omezeného poolu. Je to stejné pravidlo
jako „neblokuj event loop" v Node, jen se to projeví až pod zátěží."*

---

## Q8. `Task` vs `ValueTask` — kdy co?

**Jádro:** *„`Task` je třída, takže každé dokončení stojí alokaci; `ValueTask` je
struct, který výsledek nese přímo, když metoda často skončí synchronně — default
je `Task`, `ValueTask` jen na horké cestě a se třemi omezeními."*

- Typický případ pro `ValueTask`: cache hit (`if (cache.TryGetValue(...)) return value;`),
  bufferované čtení. Runtime ho používá v `IAsyncDisposable.DisposeAsync`,
  `IAsyncEnumerator.MoveNextAsync` nebo `IExceptionHandler.TryHandleAsync`.
- Omezení `ValueTask`: **awaitovat jen jednou**, nečíst `.Result` před
  dokončením, nedávat přímo do `WhenAll` — na to `.AsTask()`.
- `Task` má cache pro hotové hodnoty: `Task.CompletedTask` a async metoda, která
  skončí synchronně s `bool` nebo malým číslem, vrátí sdílený hotový `Task` —
  přínos `ValueTask` bývá menší, než se čeká. Měřit.
- Doplňující otázka „vracet `Task` bez `async`?" — `return _repo.GetAsync(id);`
  ušetří stavový automat, ale ztratí se `using` a `try` kolem (zdroj se
  disposne dřív, výjimka se vyhodí jinde). Výchozí volba: `async` + `await`.

**Go most:** *„Go nic z toho nemá, protože funkce vrací hodnotu a čekání řeší
goroutina. Nejblíž je rozhodnutí, jestli vracet hodnotu nebo pointer kvůli
alokaci — mikrooptimalizace, kterou dělám až podle profileru."*

---

## Q9. Jak funguje `CancellationToken` a timeouty?

**Jádro:** *„Zrušení je kooperativní jako Go `context`: token se předává
explicitně jako poslední parametr až dolů k I/O, metoda ho sama kontroluje
nebo předá dál a zrušení se projeví výjimkou `OperationCanceledException`;
timeout je jen `CancellationTokenSource`, který se zruší sám po čase."*

```csharp
app.MapGet("/report", async (ReportService svc, CancellationToken ct) =>
{
    using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); // klient odešel NEBO…
    cts.CancelAfter(TimeSpan.FromSeconds(2));                            // …vypršel čas
    return TypedResults.Ok(await svc.BuildAsync(cts.Token));
});
```

- V minimal API i controlleru se `CancellationToken` parametr naváže na
  `HttpContext.RequestAborted` — zruší se, když klient zavře spojení.
- `CancellationTokenSource` je `IDisposable` (drží timer) → `using`.
  `CreateLinkedTokenSource` = `context.WithTimeout(parent)`.
- `task.WaitAsync(timeout, ct)` (.NET 6+) jen **přestane čekat** — práce běží
  dál. Skutečně zrušit ji umí jen token předaný dovnitř (rozdíl jako
  `Promise.race` vs `AbortSignal`).
- `HttpClient.Timeout` (default 100 s) se hlásí jako `TaskCanceledException`
  (potomek `OperationCanceledException`). Zrušení **není chyba**: nelogovat
  jako error, neretryovat, nepolykat v `catch (Exception)`.

**Go most:** *„Je to `context.Context` skoro 1:1 — explicitní parametr,
`ctx.Done()` je `ct.IsCancellationRequested` nebo `ThrowIfCancellationRequested()`,
`WithTimeout` je `CancelAfter`, `WithCancel(parent)` je linked source. Rozdíl:
`ctx.Err()` v C# přijde jako výjimka, ne jako návratová hodnota."*

---

## Q10. Jak škáluješ .NET službu? ⚠️

**Past:** okamžitě odpovědět „Kubernetes, víc replik". Interviewer se ptá,
jestli rozumíš **runtime** — začni uvnitř procesu.

**Jádro:** *„Jeden .NET proces využije všechna jádra, takže začnu uvnitř: async
all the way, žádné blokování thread poolu, omezená souběžnost směrem ven
a cache — a protože služba je stateless, škáluju pak horizontálně replikami
za load balancerem s health checky."*

Ve vrstvách:

1. **Neblokovat thread pool** — async I/O všude, žádné `.Result` (Q7), CPU
   náročnou práci mimo request (fronta, `BackgroundService`, `Channel<T>`).
2. **Řízená souběžnost** — `SemaphoreSlim`, `Parallel.ForEachAsync`
   s `MaxDegreeOfParallelism`, bounded `Channel` (backpressure); limit poolu
   spojení do DB; `AddRateLimiter` na vstupu.
3. **Spojení** — `IHttpClientFactory` (pooled handlery, žádné vyčerpání
   socketů), `AddDbContextPool`, timeouty a `CancellationToken` všude.
4. **Cache** — `IMemoryCache` / `HybridCache` v procesu, Redis přes
   `IDistributedCache` mezi replikami, output caching na celé odpovědi.
5. **Stateless + repliky** — session, rate limit ani cache, které musí být
   konzistentní, nežijí v paměti procesu. `AddHealthChecks()` +
   `MapHealthChecks("/healthz")`; liveness ≠ readiness (DB nedostupná →
   nepřijímat provoz, ale nerestartovat).
6. **Měřit** — `dotnet-counters` (thread pool queue, GC, alokace),
   OpenTelemetry metriky a traces.

**Go most:** *„Tady je .NET bližší Go než Python nebo Node — jeden proces na
všechna jádra, thread pool místo GOMAXPROCS. Jen goroutina blokovaná na I/O je
zadarmo, blokované vlákno z poolu ne, proto je async all the way v .NET povinnost."*

---

## Q11. DI lifetimes — singleton, scoped, transient? Co je captive dependency? ⚠️

**Jádro:** *„Singleton je jeden na aplikaci, scoped jeden na request a transient
nový při každém resolve; captive dependency je delší lifetime, který drží
kratší — typicky singleton s `DbContext` — a ten pak sdílí všechny requesty
a vlákna."*

| Lifetime | Instance | Typicky | Pozor |
|---|---|---|---|
| `AddSingleton` | jedna na celou aplikaci | konfigurace, cache, `HttpClient` factory, `TimeProvider` | musí být thread-safe |
| `AddScoped` | jedna na scope = HTTP request | `DbContext`, unit of work, „current user" | nesmí ho držet singleton |
| `AddTransient` | nová při každém resolve | lehké bezstavové služby | `IDisposable` transient z rootu žije do konce aplikace |

- V prostředí **Development** (`ValidateScopes` + `ValidateOnBuild`) captive
  dependency shodí už `builder.Build()` (ověřeno):
  `Cannot consume scoped service 'Db' from singleton 'Cache'.` V Production se
  validace nezapne a singleton si tiše drží jeden `DbContext` navždy.
- Scoped služba ze singletonu nebo z `BackgroundService`:
  `IServiceScopeFactory.CreateScope()` a resolve uvnitř scope.
- Poslední registrace vyhrává; `IEnumerable<IFoo>` dostane všechny (pipeline
  handlerů). Od .NET 8 **keyed services** (`[FromKeyedServices("x")]`).
- Testy vyměňují implementaci registrací navíc (`ConfigureTestServices`).

**Go most:** *„V Go skládám graf ručně v `main()` — v podstatě všechno je
singleton a per-request věci tvořím v handleru. ASP.NET Core má kontejner jako
Nest: singleton = default scope v Nestu, scoped = `Scope.REQUEST`, transient
= `Scope.TRANSIENT`. Captive dependency je v Nestu vyřešená tím, že request
scope probublá nahoru; tady to musím hlídat sám."*

---

## Q12. Popiš cestu requestu v ASP.NET Core. Kde vzniká 400, 401, 403, 404? ⚠️

**Jádro (pořadí zpaměti):**

```
request
  → Kestrel                 (HTTP server v procesu, často za reverse proxy)
  → middleware              (v pořadí app.Use…: exception handler, HTTPS, CORS, …)
  → routing                 (vybere endpoint; žádný → 404, jiná metoda → 405)
  → authentication          (kdo jsi → HttpContext.User)
  → authorization           (smíš? žádná identita → 401, chybí právo → 403)
  → endpoint filtry         (obdoba Nest interceptoru / guardu)
  → binding + validace      (route, query, body; chyba → 400)
  → handler                 (→ service → repository)
  → zpět middlewarem        (logování, výjimka → UseExceptionHandler → 500)
response
```

| Kód | Kde vzniká (ověřeno na .NET 10) |
|---|---|
| **404** | žádná route; i **nesplněné route constraint** — `/items/abc` na `{id:int}` |
| **405** | cesta existuje, metoda ne (`POST` na `MapGet`) |
| **400** | binding: rozbitý JSON nebo chybějící / nečitelný povinný query parametr → **prázdné tělo**; `AddValidation()` (DataAnnotations) → `application/problem+json` s `errors` |
| **401** | `RequireAuthorization()` a request bez identity (challenge) |
| **403** | identita je, ale policy neprojde (forbid) — např. chybí role |
| **500** | neošetřená výjimka; s `AddProblemDetails` + `UseExceptionHandler` jako problem+json bez detailů |

- Pořadí `app.Use…` **je** pořadí pipeline. `WebApplication` přidá routing
  a — pokud jsou zaregistrované služby — authentication i authorization
  middleware sám; ve starém `Startup.cs` se psalo ručně a pořadí se pletlo.
- ⚠️ Authorization běží **před** bindingem: request bez identity **a**
  s rozbitým JSONem dostane 401, ne 400 (ověřeno).
- Auth patří do middleware + policy (`RequireAuthorization("admin")`),
  kontrola vlastnictví zdroje („je to moje objednávka") do handleru nebo
  `IAuthorizationService` — tam vzniká 403 nebo 404.

**Go most:** *„Middleware je `func(next http.Handler) http.Handler` — stejný
řetězec. Co v Go píšu ručně na začátku handleru (decode JSONu, validace, auth),
tady udělá pipeline před handlerem. Proti Nestu: guard = authorization policy,
interceptor = endpoint filtr, exception filter = exception handler."*

---

## Q13. Minimal API vs controllers?

**Jádro:** *„Oboje běží na stejné pipeline, DI a model bindingu — minimal API
mapuje endpoint přímo na lambdu nebo metodu a je kratší a rychlejší, controllery
jsou třídy s atributy a konvencemi, které najdeš ve většině starších kódů; pro
novou malou službu beru minimal API."*

| | Minimal API | Controllers (`[ApiController]`) |
|---|---|---|
| Definice | `app.MapGet("/users/{id}", handler)` | třída `: ControllerBase`, `[HttpGet("{id}")]` |
| Organizace | `MapGroup("/users")` + extension metody | třída na zdroj |
| Validace | od .NET 10 `AddValidation()` | automaticky, 400 ProblemDetails |
| Cross-cutting | endpoint filtry, middleware | action filtry, middleware |
| Výsledky | `TypedResults.Ok(dto)` → typ znám i pro OpenAPI | `ActionResult<T>`, `Ok()` |
| Native AOT | podporované (s source generátory) | ne |

- Minimal API ≠ „všechno v `Program.cs`" — ve větší službě extension metoda
  `MapUserEndpoints(this IEndpointRouteBuilder app)` na feature.
- `TypedResults` místo `Results` — návratový typ `Results<Ok<UserDto>, NotFound>`
  je kontrolovaný kompilátorem a jde do OpenAPI i testů.
- Ve starších firmách čekej controllery a `Startup.cs` — umět číst oboje.

**Go most:** *„Minimal API je `mux.HandleFunc("GET /users/{id}", h)` z Go 1.22
— handler je funkce, závislosti přijdou parametry. Controllery jsou Nest:
třída, dekorátory, konvence. FastAPI je mezi tím."*

---

## Q14. Jaká je tvoje strategie error handlingu?

**Jádro:** *„Očekávané doménové chyby (nenalezeno, konflikt, neplatný stav)
vracím jako výsledek nebo doménovou výjimku, kterou na HTTP status překládá
jedno místo — `IExceptionHandler` s ProblemDetails; neočekávané výjimky nechytám,
skončí jako 500 s logem a bez detailu pro klienta."*

- **Exceptions vs Result:** výjimky nejsou vidět v signatuře a jsou dražší;
  Result typ (`Result<T, Error>` nebo `Results<Ok<T>, NotFound>` v handleru)
  je explicitní jako Go `error`. Rozumný kompromis: Result / `null` pro
  „nenalezeno" ve service, výjimky pro porušené invarianty a infrastrukturu.
- **Centrálně:** `AddProblemDetails()` + `AddExceptionHandler<T>()`
  + `app.UseExceptionHandler()` (.NET 8+). Handler vrátí `true`, když výjimku
  zpracoval, jinak jde další → fallback 500. Formát RFC 9457 (dřív 7807):
  `type`, `title`, `status`, `detail`, `traceId`.
- `throw;` zachová stack, `throw ex;` ho přepíše. Filtr
  `catch (DbUpdateException e) when (IsUniqueViolation(e))` → 409. Obalení
  s kontextem: `throw new OrderFailedException("...", inner)`.
- Nikdy `catch (Exception) { }`; `OperationCanceledException` při zrušení
  klientem není chyba (Q9). Úklid přes `using` / `finally`, ne přes `catch`.

**Go most:** *„V Go je chyba hodnota a vidím ji u každého volání — Result typ
je totéž. `errors.Is` / `errors.As` je `catch (X e) when (...)`, `%w` je
`InnerException`. Exception handler je to jedno místo, kde v Go mapuju
doménové chyby na status v `writeError`."*

---

## Q15. Jak testuješ ASP.NET Core službu?

**Jádro:** *„Ve třech vrstvách: service unit testy v xUnit s fake repozitářem,
HTTP vrstvu přes `WebApplicationFactory` / TestServer — celá pipeline v paměti
se službami vyměněnými v DI — a integrační testy proti skutečné databázi v CI."*

- **xUnit:** `[Fact]`, `[Theory]` + `[InlineData]` = table-driven test. Pro
  každý test **nová instance třídy**: konstruktor = setup, `IDisposable` /
  `IAsyncLifetime` = teardown, drahé věci sdílí `IClassFixture<T>`.
- **Fake místo mocku:** in-memory implementace interface, testuje chování.
  Moq / NSubstitute znám a beru je na hranici (cizí SDK) nebo na ověření „bylo
  zavoláno". Čas přes `TimeProvider` → `FakeTimeProvider`, HTTP ven přes vlastní
  `HttpMessageHandler`.
- **`WebApplicationFactory<Program>`** spustí aplikaci na TestServeru,
  `CreateClient()` dá `HttpClient` bez sítě; `ConfigureTestServices` vymění
  registrace. Testuju status kódy, problem+json a že se vedlejší efekt nestal.
- **DB:** EF `InMemory` provider není relační — nehlídá unique indexy,
  cizí klíče ani transakce a některé dotazy projdou, které v SQL ne → falešně
  zelené testy. Lepší **SQLite in-memory** (s otevřeným spojením po dobu testu),
  nejlépe skutečná DB přes Testcontainers.

**Go most:** *„`[Theory]` je table-driven test, TestServer je `httptest.NewServer`
s celým routerem a fake píšu jako v Go — malá struktura splňující interface.
Proti Nestu: `ConfigureTestServices` je `overrideProvider`."*

---

## Q16. EF Core: tracking, N+1, `IQueryable` vs `IEnumerable`, migrace?

**Jádro:** *„`DbContext` je unit of work se change trackerem — sleduje načtené
entity a `SaveChanges` z nich udělá SQL v transakci, držím jeden na request;
N+1 vzniká, když relace dotahuju po jedné v cyklu, a řeším ho `Include` nebo
projekcí do DTO, a dokud mám `IQueryable`, skládám SQL, `IEnumerable` už filtruje
v paměti."*

- **Tracking:** dotazy entity sledují (snapshot pro detekci změn) — pro čtení
  `AsNoTracking()` nebo rovnou `Select` do DTO (projekce tracking nepotřebuje
  a načte jen sloupce, které chci).
- **N+1:** `foreach (var o in orders) o.Customer.Name` s lazy loadingem (opt-in
  proxies) nebo dotaz v cyklu. Fix: `Include(o => o.Customer)`, projekce,
  u víc kolekcí `AsSplitQuery()` proti kartézské explozi. Hlídám logováním SQL.
- **`IQueryable` vs `IEnumerable`:** `db.Orders.Where(...)` je expression tree
  → SQL `WHERE`. Po `ToList()` / `AsEnumerable()` běží zbytek v paměti — filtr
  za tím stáhne celou tabulku. Nepřeložitelný výraz EF Core (od 3.0) **hodí
  výjimku**, místo aby tiše filtroval v paměti.
- **Souběh:** `DbContext` není thread-safe — dva dotazy přes jeden kontext
  ve `WhenAll` skončí výjimkou. Unikátnost hlídá unique index
  (`DbUpdateException` → 409), souběžné úpravy concurrency token
  (`DbUpdateConcurrencyException`).
- **Migrace:** `dotnet ef migrations add AddOrders`, nasazení přes
  vygenerovaný SQL skript nebo migration bundle, ne `EnsureCreated()` v produkci.

**Go most:** *„V Go s `database/sql` nebo sqlc vidím každý dotaz v kódu
a N+1 je viditelná smyčka. V EF se schová za přístup k vlastnosti. `DbContext`
je `tx` plus mapa načtených objektů — a stejně jako `tx` ho nesdílím mezi
goroutinami."*

---

## Věty na pohovor

Jednovětá shrnutí, která signalizují senioritu. Řekni je **mezi řečí** při
live codingu, ne jako přednášku.

- *„`await` vlákno nedrží — během čekání na I/O se vrátí do thread poolu."*
- *„Async all the way: `.Result` je v UI deadlock a v ASP.NET Core thread-pool starvation."*
- *„`CancellationToken` předávám jako poslední parametr až k I/O — je to Go context."*
- *„`await Task.WhenAll` vyhodí jen jednu výjimku, všechny jsou v `task.Exception.InnerExceptions`."*
- *„`WhenAll` nad deseti tisíci položkami je deset tisíc souběžných volání — chci `SemaphoreSlim` nebo `Parallel.ForEachAsync`."*
- *„Singleton nesmí držet scoped službu — `DbContext` je jeden na request."*
- *„`IDisposable` není o paměti, ale o spojeních a souborech; `using` je `defer`."*
- *„LINQ je líný — dotaz běží při výčtu a při každém výčtu znovu."*
- *„Dokud mám `IQueryable`, skládám SQL; po `ToList` filtruju v paměti."*
- *„Pro čtení `AsNoTracking` nebo projekce do DTO, N+1 řeším `Include` nebo `Select`."*
- *„Doménové chyby překládá na ProblemDetails jeden `IExceptionHandler`, service o HTTP neví."*
- *„`record` porovnává hodnotou, ale mělce — list uvnitř se porovná referencí."*
- *„Integrační testy přes `WebApplicationFactory`, DB ne přes InMemory provider — ten neumí constrainty."*
- *„Unikátnost hlídá unique index, kontrola v kódu je jen hezčí hláška."*

---

## Go zkušenost jako výhoda — jak to prodat

Nemáš za sebou roky C# backendu. **Nezakrývej to — přerámuj to.**
Interviewer hledá člověka, který rozumí backendu; jazyk je nástroj.

**Úvodní věta, když se zeptají na zkušenost s C#:**

> *„Backend dělám hlavně v Go — služby, infrastruktura, concurrency. C# čtu
> a ASP.NET Core mi sedí, protože řeší stejné věci jako Go služba: pipeline
> middleware, DI, `CancellationToken` jako context, thread pool místo scheduleru.
> Async model znám z TypeScriptu a Pythonu, takže mapuju koncepty, které znám,
> na jiný jazyk a jeho idiomy."*

**Kde Go zkušenost reálně pomáhá — a řekni to:**

| Téma | Co říct |
|---|---|
| Concurrency | „Bounded parallelism znám z worker poolů v Go — v C# je to `SemaphoreSlim`, `Parallel.ForEachAsync` nebo `Channel<T>`." |
| Cancellation | „`context.Context` předávám všude; `CancellationToken` je totéž, jen zrušení přijde jako výjimka." |
| Chyby | „Z Go mám návyk každou chybu vědomě řešit — proto Result pro očekávané chyby a jeden exception handler pro zbytek." |
| Rozhraní | „Malé interface definované u konzumenta, ne `IService` pro každou třídu jen kvůli mockům." |
| Výkon | „Vím, co stojí alokace a GC — `struct`, `ArrayPool`, `ValueTask` znám, ale sahám po nich až podle profileru." |
| Testy | „Table-driven testy přenáším do `[Theory]`, fake místo mocku píšu jako v Go, HTTP přes TestServer jako `httptest`." |
| Distribuované systémy | „Retry, idempotence, outbox, timeouty jsou jazykově nezávislé — to jsem stavěl." |

**Co nedělat:**

- ❌ Neomlouvat se („v C# nejsem moc dobrý"). → ✅ „Tohle API si ověřím v dokumentaci — v Go bych to udělal takhle, v ASP.NET Core je ekvivalent…"
- ❌ Nekritizovat C# („v Go by to bylo jednodušší"). → ✅ Srovnávat věcně, s trade-offy.
- ❌ Nepsat Go v C# (`(value, error)` tuply všude, ruční smyčky místo LINQ, žádné `using`). → ✅ Idiomy jazyka: výjimky + handler, LINQ, `record` DTO, DI.
- ❌ Neutíkat k infrastruktuře, když se ptají na runtime (Q10).
- ❌ Neříkat všechno, co víš. → ✅ Jádro jednou větou a zastavit se: „Mám jít do detailu?"

**Když nevíš syntaxi:** řekni nahlas, co chceš udělat, a napiš to nejlíp, jak
umíš. *„Chci tady omezit souběžnost na pět — `SemaphoreSlim` s `WaitAsync`
a `Release` ve `finally`, pokud si dobře pamatuju signaturu."* Interviewera
zajímá, jestli víš **co** a **proč**; syntaxi ti klidně napoví.
