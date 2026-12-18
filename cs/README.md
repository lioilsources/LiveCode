# Track G — C# + async/await + ASP.NET Core (týden před live codingem)

> **Instrukce pro Claude Code:** stejný režim jako Go, TS a Python tracky. Vysvětluj
> česky, kód a identifikátory anglicky. Student je zkušený **Go** vývojář (služby,
> infra), zná **Dart/Flutter** a z Tracků D a F čerstvě **TypeScript + NestJS**
> a **Python + FastAPI**. C# četl, ale backend v něm nepsal. Slabina: **„číst umím,
> limituje mě psaní"** a čas → u každého tématu drilly z prázdné stránky, ne další výklad.

## Proč tenhle track

C# + ASP.NET Core je standard firemních backendů (banky, pojišťovny, e-commerce,
enterprise SaaS). Live coding v něm skoro vždy znamená **minimal API nebo controller
+ DI + xUnit**, k tomu otázky na `async/await`, DI lifetimes a EF Core. Cíl za týden:
napsat z hlavy malou REST službu (endpointy → service → DTO s validací → testy přes
TestServer), souběžné zpracování s limitem a `CancellationToken` a nenechat se
nachytat na „co to vypíše".

## Mapa Go → C# (most, po kterém půjdeš celý týden)

| Go | C# | Pozor na |
|---|---|---|
| statické typy, kompilátor | statické typy, kompilátor | C# má navíc dědičnost a výjimky |
| `struct` = hodnota | `struct` = hodnota, **`class` = reference** | `record` je class, `record struct` hodnota |
| porovnání structů `==` | `class` se porovnává **referencí**, `record` hodnotou | `Equals` + `GetHashCode` vždy spolu |
| `nil` | `null` + **nullable reference types** (`string?`) | NRT jsou jen **varování** kompilátoru, za běhu nic nehlídají |
| implicitní interface | **explicitní** `class X : IFoo` | interface může mít default metody |
| type switch | `switch` expression + pattern matching | |
| `error` jako hodnota | výjimky: `throw` / `try…catch` | `throw;`, ne `throw ex;` (ztratí stack) |
| `fmt.Errorf("%w")`, `errors.As` | `InnerException`, `catch (X e) when (...)` | |
| `defer` | `using` / `try…finally` | `IDisposable`, `IAsyncDisposable` |
| generika `[T any]` | `T` + `where T : ...` | generika jsou za běhu skutečná (reified) |
| slice, mapa | `List<T>`, `Dictionary<K,V>`, `T[]` | indexer na chybějící klíč **hází** |
| `for range` + ruční filtry | **LINQ** (`Where`, `Select`, `GroupBy`) | **deferred execution**: dotaz běží až při výčtu |
| goroutina | `Task` na thread poolu | `Task` startuje **hned** (eager), na rozdíl od Pythonu |
| `go f()` | `Task.Run(f)` / zavolání `async` metody | `async void` jen pro event handlery |
| `errgroup.Wait` | `await Task.WhenAll(...)` | `await` vyhodí **jen první** výjimku |
| `context.Context` | **`CancellationToken`** — předává se explicitně | stejný styl jako Go: parametr všude |
| `context.WithTimeout` | `CancellationTokenSource.CancelAfter`, `WaitAsync` | `OperationCanceledException` |
| `errgroup.SetLimit` | `SemaphoreSlim` / `Parallel.ForEachAsync` | `WhenAll` na 10k položek = 10k naráz |
| channel | `System.Threading.Channels` | bounded channel = backpressure |
| `sync.Mutex` | `lock` / `SemaphoreSlim(1)` | v `lock` nejde `await` |
| `http.Handler` + middleware | middleware + **minimal API** endpoint + filtry | pořadí `app.Use…` = pořadí pipeline |
| ruční DI v `main()` | vestavěný DI kontejner | **lifetimes**: singleton / scoped / transient |
| `encoding/json` + ruční validace | `System.Text.Json` + `AddValidation()` (.NET 10) | camelCase venku, PascalCase uvnitř |
| `go test`, table-driven, `httptest` | **xUnit** `[Theory]`, **TestServer** | `[InlineData]` = tabulka testů |
| `database/sql`, sqlc | **EF Core** (`DbContext`) | tracking, N+1, `AsNoTracking` |

## Plán týdne

Jeden den = jedna lekce ≈ 2–3 h. Každá lekce: `LESSON.md` → `examples/`
(spustitelné) → `drills/` (z prázdné stránky) → `exercise/` (zadání + testy).

| Den | Lekce | Obsah | Stav |
|---|---|---|---|
| G1 | [C# pro Go vývojáře](lessons/G1-cs-basics/LESSON.md) | value vs reference typy, `class`/`struct`/`record`, properties, **nullable reference types**, stringy, kolekce, `switch` a patterny, primary constructors, interface + DI | 🟡 |
| G2 | [Typy, generika, chyby, LINQ](lessons/G2-types-generics-errors/LESSON.md) | interface vs abstract class, generika a `where`, enumy, rovnost, výjimky a `when`, `using`, **LINQ a deferred execution**, `GroupBy`/`ToDictionary`/řazení | 🟡 |
| G3 | [async/await & runtime](lessons/G3-async-runtime/LESSON.md) | thread pool, `Task` je eager, `WhenAll`/`WhenAny`, **`CancellationToken`**, timeout, **concurrency limit**, `Channel<T>`, `.Result` a deadlock, `lock` vs `SemaphoreSlim`, retry | 🟡 |
| G4 | [ASP.NET Core základy](lessons/G4-aspnet-basics/LESSON.md) | minimal API, routing a binding, `TypedResults`, validace a ProblemDetails, **DI lifetimes**, route groups, CRUD | 🟡 |
| G5 | [ASP.NET Core request pipeline](lessons/G5-aspnet-pipeline/LESSON.md) | middleware → routing → auth → endpoint filtry → handler; exception handling, autentizace a autorizace (401 vs 403), options, `BackgroundService` | 🟡 |
| G6 | [Testování & data](lessons/G6-testing-data/LESSON.md) | xUnit `[Fact]`/`[Theory]`, fixtures, fakes vs mocky, TestServer a `WebApplicationFactory`, **EF Core** (tracking, N+1), stránkování | 🟡 |
| G7 | Mock interview | 2 úlohy z [`tasks/`](tasks/README.md) na čas + [`interview/THEORY_QA.md`](interview/THEORY_QA.md) + [`interview/GOTCHAS.md`](interview/GOTCHAS.md) | 🟡 |

Rychlé opáčko kdykoli: [`cheatsheet/CS_ASPNET_CHEATSHEET.md`](cheatsheet/CS_ASPNET_CHEATSHEET.md).
Online screening v C#: [`hackerrank/`](hackerrank/README.md) +
[`cheatsheet/CS_ALGO_CHEATSHEET.md`](cheatsheet/CS_ALGO_CHEATSHEET.md) (C# verze Tracku C).

## Spouštění

```bash
cd cs
dotnet --version                                                    # potřebuješ .NET 10 SDK

dotnet run lessons/G1-cs-basics/examples/01-values-and-references.cs    # ukázka (jeden soubor)
dotnet test lessons/G1-cs-basics/drills/01-record-vs-class          # jeden drill
bin/test lessons/G1-cs-basics/drills                                # všechny drilly lekce najednou
dotnet test lessons/G1-cs-basics/exercise                           # exercise (tvoje řešení)
dotnet test tasks/02-map-concurrency                                # úloha (tvoje řešení)
dotnet test tasks/02-map-concurrency/solution                       # vzorové řešení
bin/test --solutions                                                # všechna vzorová řešení
bin/run-examples                                                    # všechny ukázky
dotnet test tasks/01-todo-crud --filter "FullyQualifiedName~Create"      # jen část testů
```

Každý adresář s testem je **samostatný malý projekt** (`Drill.csproj`, `Exercise.csproj`…):
kód a testy leží vedle sebe jako v Go balíčku. Společné nastavení (net10.0, nullable,
xUnit, TestServer) je v `Directory.Build.props`, verze balíčků v `Directory.Packages.props`.
`solution/` je vlastní projekt a nadřazený ho nekompiluje. `bin/test` spustí víc
projektů jedním `dotnet test`; neřešený drill se ohlásí chybou kompilace a ostatní
běží dál.

Verze: .NET 10 (LTS), C# 14, ASP.NET Core 10, xUnit 2.9, EF Core 10 se SQLite.
Validace minimal API je od .NET 10 vestavěná (`builder.Services.AddValidation()`).

## Konvence (pro generování dalšího obsahu)

- **Drill** = `drills/NN-name/Drill.cs` je **prázdný** (jen zadání v komentáři)
  + `Drill.csproj` + `DrillTests.cs`. Dokud není řešení, kompilace hlásí
  `CS0103: The name '…' does not exist` — to je záměr, stejně jako v Go drillech.
- **Exercise** = `exercise/README.md` + kostra, která se **zkompiluje** a hází
  `throw new NotImplementedException("TODO")` + testy + `solution/`.
- **Task** (live coding na čas) = `tasks/NN-name/README.md` (zadání, časový
  limit, co interviewer sleduje) + kostra + testy + `solution/` (řešení a kopie
  testů, zelené). Na `solution/` se dívej až po pokusu.
- Kód mini-projektů je v globálním namespace, testy se jmenují `*Tests.cs`.
  Webové mini-projekty mají statickou továrnu `App.Build(...)`, kterou test
  spustí na **TestServeru** (obdoba `httptest` v Go).
- Čas, náhoda a čekání se do kódu **injektují** (`TimeProvider`, parametr, služba),
  ať testy nečekají a jsou deterministické. V testech `FakeTimeProvider`.
- Každý drill je ověřen referenčním řešením, které v repu není: leží
  v gitignorovaném `run/ref/<stejná cesta>/Drill.cs` a `bin/verify-drills` ho na
  dobu testu podloží místo prázdného souboru.
- Každá lekce končí 3 kontrolními otázkami → `PROGRESS.md` (v kořeni repa).
