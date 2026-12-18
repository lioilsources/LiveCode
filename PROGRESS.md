# PROGRESS.md

> Aktualizuje Claude Code po každé lekci. Na začátku session odsud navázat.

## Stav lekcí

| # | Lekce | Stav |
|---|-------|------|
| 1 | Goroutines & channels | 🟡 recap + examples hotové, **čeká: odpověď na kontrolní otázku + exercise** |
| 2 | WaitGroup & context | 🟡 výklad proběhl v chatu, chybí LESSON.md + exercise |
| 3 | Goroutine leaks | ⬜ |
| 4 | Worker pool & bounded parallelism | ⬜ |
| 5 | Pipelines, fan-in/fan-out | ⬜ |
| 6 | Sync primitiva | ⬜ |
| 7 | Timeouts, retry, rate limiting | ⬜ |
| 8 | HTTP služba prakticky | ⬜ |
| 9 | Distribuovaná spolehlivost | ⬜ |
| 10 | Mock interview | ⬜ |

### Track B — typový systém

| # | Lekce | Stav |
|---|-------|------|
| 11 | Interfaces & polymorfismus | 🟡 materiály hotové, **čeká: exercise** |
| 12 | Type assertion & type switch | 🟡 materiály hotové, **čeká: exercise** |
| 13 | Generika | 🟡 materiály hotové, **čeká: exercise** |

### Track C — HackerRank

| # | Část | Stav |
|---|------|------|
| C0 | `hackerrank/README.md` — formát testu, strategie, Go pasti | ✅ |
| C1 | `cheatsheet/ALGO_CHEATSHEET.md` — vzory naslepo | ✅ |
| C2 | `hackerrank/drills/` — 8 drillů (I/O, mapa, two pointers, window, prefix, sort, stack, BFS) | 🟡 materiály hotové, **čeká: projet 3×** |
| C3 | `hackerrank/tasks/` — 8 úloh na čas + `solution/` | 🟡 materiály hotové, **čeká: řešit se stopkami** |

### Track D — TypeScript + NestJS (`ts/`, týden před live codingem)

| Den | Lekce | Stav |
|---|---|---|
| D1 | TS pro Go vývojáře | 🟡 materiály hotové, **čeká: drilly + exercise** |
| D2 | Generika, utility types, chyby | 🟡 materiály hotové, **čeká: drilly + exercise** |
| D3 | Async & Node runtime | 🟡 materiály hotové, **čeká: drilly + exercise** |
| D4 | NestJS základy | 🟡 materiály hotové, **čeká: drilly + exercise** |
| D5 | Nest request pipeline | 🟡 materiály hotové, **čeká: drilly + exercise** |
| D6 | Testování & data | 🟡 materiály hotové, **čeká: drilly + exercise** |
| D7 | Mock interview (`ts/tasks/` 8 úloh, `ts/interview/`) | 🟡 materiály hotové, **čeká: řešit se stopkami** |

### Track F — Python + asyncio + FastAPI (`py/`, týden před live codingem)

| Den | Lekce | Stav |
|---|---|---|
| F1 | Python pro Go vývojáře | 🟡 materiály hotové, **čeká: drilly + exercise** |
| F2 | Typy, dataclasses, chyby, kolekce | 🟡 materiály hotové, **čeká: drilly + exercise** |
| F3 | asyncio & runtime | 🟡 materiály hotové, **čeká: drilly + exercise** |
| F4 | FastAPI základy | 🟡 materiály hotové, **čeká: drilly + exercise** |
| F5 | FastAPI request pipeline | 🟡 materiály hotové, **čeká: drilly + exercise** |
| F6 | Testování & data | 🟡 materiály hotové, **čeká: drilly + exercise** |
| F7 | Mock interview (`py/tasks/` 8 úloh, `py/interview/`) | 🟡 materiály hotové, **čeká: řešit se stopkami** |
| FH | HackerRank v Pythonu (`py/hackerrank/`: 8 drillů, 8 úloh) | 🟡 materiály hotové, **čeká: projet 3×** |

### Track G — C# + async/await + ASP.NET Core (`cs/`, týden před live codingem)

| Den | Lekce | Stav |
|---|---|---|
| G1 | C# pro Go vývojáře | 🟡 materiály hotové, **čeká: drilly + exercise** |
| G2 | Typy, generika, chyby, LINQ | 🟡 materiály hotové, **čeká: drilly + exercise** |
| G3 | async/await & runtime | 🟡 materiály hotové, **čeká: drilly + exercise** |
| G4 | ASP.NET Core základy | 🟡 materiály hotové, **čeká: drilly + exercise** |
| G5 | ASP.NET Core request pipeline | 🟡 materiály hotové, **čeká: drilly + exercise** |
| G6 | Testování & data | 🟡 materiály hotové, **čeká: drilly + exercise** |
| G7 | Mock interview (`cs/tasks/` 8 úloh, `cs/interview/`) | 🟡 materiály hotové, **čeká: řešit se stopkami** |
| GH | HackerRank v C# (`cs/hackerrank/`: 8 drillů, 8 úloh) | 🟡 materiály hotové, **čeká: projet 3×** |

## Session log

### 2026-08-01 — Setup + Lekce 1 zahájena

- Vytvořen repozitář (struktura dle plánu, go.mod, go 1.26).
- Lekce 1: `LESSON.md` (recap), 3 examples (handoff, close+range, range-vs-select
  s důkazem leaku přes `runtime.NumGoroutine`), exercise `Producer` + `Sum` s testy.
- Deps (goleak, errgroup, rate) záměrně zatím nepřidány — přidají se v lekcích 3/4/7,
  až budou poprvé potřeba.

### 2026-08-02 — Kontrolní otázka ověřena

- ✅ Mechanismus pochopen: range visí bez close, select má cestu ven přes ctx; fix s `ok` řekl sám.
- ⚠️ **Drhne (zopakovat příště):**
  1. Terminologie **leak vs. deadlock** — visící goroutina ≠ deadlock; deadlock = spí všechny → fatal error.
  2. Mylně: „čtení ze zavřeného channelu spadne" — NE: vrací nulu + ok=false okamžitě
     (worker se roztočí naprázdno). **Panic je až SEND do zavřeného channelu.**
- Example 03 spuštěn jako důkaz (NumGoroutine 3 → 2, rangeWorker leaknutý).
- **Otevřeno: exercise** (`go test -race ./lessons/01-goroutines-channels/exercise/`).

### 2026-08-04 — Track B založen (lekce 11–13)

- Podnět: live coding drhnul na polymorfismu, type assertion, pattern matchingu a generikách.
- Vytvořeno: 3 lekce (LESSON.md + 9 examples + 3 exercises s testy) + `cheatsheet/TYPES_CHEATSHEET.md`.
- Všech 9 examples spuštěno a ověřeno; **cvičení ověřena referenčním řešením** (testy zelené),
  aby zadání nebylo neřešitelné.
- Záměrně: testy lekcí 11 a 13 se **nezkompilují**, dokud se kostra nedoplní —
  hláška kompilátoru (`does not implement`, `possibly missing ~`) je součást výuky.
- **Otevřeno: 3 exercises Tracku B + pořád exercise lekce 1.**

### 2026-08-04 (2) — Drilly na psaní (lekce 11)

- Zpětná vazba: **„číst umím, limituje mě psaní"** → přidán `lessons/11-…/drills/`:
  6 mikro-cvičení z prázdné stránky (interface, polymorfní fn, pointer receiver,
  typed nil, embedding, func adapter). Ověřeno referenčním řešením — 6× ok.
- **Metodika pro další lekce: u psacích slabin nedávat víc výkladu, ale drilly**
  (malé zadání + test, opakovat 2–3× po smazání).
- Otevřeno: projet drilly 01–06, pak teprve exercise lekce 11.

### 2026-09-30 — Track C založen (HackerRank screening pro EverPure)

- Podnět: první kolo u EverPure je HackerRank — jiná disciplína než live coding
  (sám, na čas, skryté testy, stdin/stdout, `int32` stuby).
- Vytvořeno: `hackerrank/README.md` (jak test vypadá, strategie na 90 min,
  tabulka Go pastí, checklist), `cheatsheet/ALGO_CHEATSHEET.md`,
  8 drillů (styl lekce 11: prázdný soubor + test, testy hlídají i složitost
  přes 10^6 vstup), 8 úloh ve formátu HackerRanku (zadání EN, constraints,
  sample I/O, kostra, testy jako skryté testy, `solution/` s kopií testů).
- Ověřeno: drilly 8/8 zelené s referenčním řešením (soubory vráceny do prázdna),
  úlohy 8/8 zelené v `solution/`; kostry se kompilují a padají (na rozdíl od
  drillů — zadání úloh má být čitelné bez hlášek kompilátoru).
- Úloha 07 (REST API se stránkováním) a 08 (prázdný `main`, bufferovaný výstup)
  cílí na backendový HackerRank, ne na algoritmy — tam se ztrácí body zbytečně.
- **Doporučený plán do testu:** den 1 cheatsheet + drilly 1×; den 2 drilly 2×
  + úlohy 01–04 se stopkami; den 3 úlohy 05–08; den před testem drilly naslepo,
  nic nového.
- **Otevřeno: drilly C2 (3 kola), úlohy C3.** Track A/B exercises pořád otevřené.

### 2026-10-17 — Track D založen (TypeScript + NestJS)

- Podnět: další live coding u firmy s TS/Node.js jako hlavním backendem; v live
  codingu nejspíš TS + NestJS. Plán: týden, 1 lekce denně (`ts/README.md`).
- Setup `ts/`: Node 22, TypeScript 6, **NestJS 11** (Nest 12 je ESM-only — firmy
  jedou na 10/11), Jest 30 + ts-jest, supertest, class-validator.
- Vytvořeno: 6 lekcí (LESSON.md + examples + 6 drillů + exercise), 8 úloh na čas
  se `solution/`, `ts/interview/THEORY_QA.md` (16 otázek), `GOTCHAS.md` (15 „co to
  vypíše"), `ts/cheatsheet/TS_NEST_CHEATSHEET.md`.
- Ověřeno: drilly a exercises referenčním řešením (pak vráceny do prázdna/kostry),
  všechna `solution/` 150/150 zelená, 16 examples spuštěno, `tsc` čisté mimo
  prázdné drilly.
- Zjištění: Nest examples nejdou přes `tsx` (esbuild neemituje decorator metadata
  → DI injektuje `undefined`) → `npm run ex:nest` (ts-node).
- **Doporučený plán:** D1–D6 po dni (výklad 30 min, drilly 2 kola, exercise);
  D7 úlohy 01 + 02 se stopkami, pak THEORY_QA nahlas. Den před pohovorem:
  cheatsheet sekce 6–9 naslepo, úloha 01 ještě jednou, nic nového.

### 2026-12-17 — Track F založen (Python + asyncio + FastAPI)

- Podnět: mít pro Python totéž, co už je pro Go a TS. Plán: týden, 1 lekce denně
  (`py/README.md`).
- Setup `py/`: Python 3.13 přes `uv`, **FastAPI 0.168** (Starlette 1.x), Pydantic 2,
  pytest 9 + pytest-asyncio, mypy 2 (strict), ruff. HTTP klient je `httpx2`
  (pokračování `httpx` se stejným API; `TestClient` ho vyžaduje).
- Vytvořeno: 6 lekcí (LESSON.md + 20 spustitelných examples + 36 drillů +
  6 exercises se `solution/`), 8 úloh na čas se `solution/`,
  `py/interview/THEORY_QA.md` (16 otázek), `GOTCHAS.md` (15 „co to vypíše"),
  `py/cheatsheet/PY_FASTAPI_CHEATSHEET.md`. K tomu Python verze Tracku C:
  `py/hackerrank/` (stejných 8 drillů a 8 úloh) a `py/cheatsheet/PY_ALGO_CHEATSHEET.md`.
- Ověřeno: všechna `solution/` 433/433 zelená (`uv run pytest --solutions`),
  44 drillů proti referenčním řešením 396/396 (`uv run bin/verify-drills`, pak
  vráceny do prázdna), ukázkové testy F6 55/55, pět kol pod zátěží CPU bez
  vratkého testu, 20 examples spuštěno, mypy strict i ruff čisté, výstupy
  v GOTCHAS porovnány se skutečným během.
- Zjištění: desítky adresářů mají modul jménem `drill` nebo `main`, takže
  `py/conftest.py` adresáře při testech izoluje a `solution/` přeskakuje, dokud se
  na něj neukáže. Na FastAPI 0.168 platí: chybějící token dává 401 (ne 403),
  úklid `yield` dependency běží až po odeslání odpovědi a po background tascích,
  rozbitý JSON dá 422 ještě před dependencies, nevalidní pole až po nich.
- Referenční řešení drillů nejsou v repu (gitignorované `py/run/ref/`).
- **Doporučený plán:** F1–F6 po dni (výklad 30 min, drilly 2 kola, exercise);
  F7 úlohy 01 + 02 se stopkami, pak THEORY_QA nahlas. Den před pohovorem:
  cheatsheet sekce 5–8 naslepo, úloha 01 ještě jednou, nic nového.

### 2026-12-18 — Track G založen (C# + async/await + ASP.NET Core)

- Podnět: mít i pro C# totéž co pro Go, TS a Python. Plán: týden, 1 lekce denně
  (`cs/README.md`).
- Setup `cs/`: .NET 10 SDK, C# 14, ASP.NET Core 10, xUnit 2.9, TestServer,
  EF Core 10 se SQLite, `FakeTimeProvider`. Každý drill, exercise a úloha je
  malý samostatný projekt (kód + testy vedle sebe), společné nastavení
  v `Directory.Build.props`, verze v `Directory.Packages.props`. Ukázky jsou
  jednosouborové programy (`dotnet run soubor.cs`).
- Vytvořeno: 6 lekcí (LESSON.md + 21 spustitelných ukázek + 4 testové ukázky
  v G6 + 36 drillů + 6 exercises se `solution/`), 8 úloh na čas se `solution/`,
  `cs/interview/THEORY_QA.md` (16 otázek), `GOTCHAS.md` (15 „co to vypíše"),
  `cs/cheatsheet/CS_ASPNET_CHEATSHEET.md`, C# verze Tracku C
  (`cs/hackerrank/`, 8 drillů a 8 úloh) a `cs/cheatsheet/CS_ALGO_CHEATSHEET.md`.
- Ověřeno: všechna `solution/` 498/498 zelená (`bin/test --solutions`),
  44 drillů proti referenčním řešením 407/407 (`bin/verify-drills`, pak vráceny
  do prázdna), testové ukázky G6 52/52, 21 ukázek doběhlo, čistý rebuild všech
  projektů s varováními jako chybami bez jediného varování, kostry se kompilují
  a padají až v testech, výstupy v GOTCHAS porovnány se skutečným během.
- Zjištění na .NET 10: `AddValidation()` tiše přeskočí neveřejné typy (DTO musí
  být `public`); rozbitý JSON i neparsovatelný query parametr dají 400 bez těla,
  nesplněné omezení routy (`{id:int}`) 404; autorizace běží před bindingem
  (nepřihlášený s rozbitým tělem dostane 401); vestavěný rate limiter vrací
  bez nastavení 503; po `await sem.WaitAsync(ct)` je potřeba ještě
  `ct.ThrowIfCancellationRequested()`, jinak uvolněný slot předběhne zrušení.
- Referenční řešení drillů nejsou v repu (gitignorované `cs/run/ref/`).
- **Doporučený plán:** G1–G6 po dni (výklad 30 min, drilly 2 kola, exercise);
  G7 úlohy 01 + 02 se stopkami, pak THEORY_QA nahlas. Den před pohovorem:
  cheatsheet sekce 5–8 naslepo, úloha 01 ještě jednou, nic nového.

## Otázky k zopakování (spaced repetition)

### Track A
1. Visící goroutina na čtení z nikdy nezavřeného channelu — je to deadlock, nebo leak? Proč?
2. Vyplň tabulku naslepo: receive/send/close × otevřený/zavřený/nil channel. Co panikaří, co blokuje navždy, co vrací hned?
3. Proč channel zavírá producent, a ne consumer?

### Track B
4. Proč `Cat{}` nesplní interface, když má `Speak()` pointer receiver — a co by se pokazilo, kdyby to Go dovolilo?
5. Funkce vrací `error`, uvnitř `var e *MyErr; return e`. Volající testuje `err != nil`. Co se stane a proč?
6. Rozdíl `errors.Is` vs. `errors.As`? Proč nestačí `==` a type assertion?
7. Co dělá `~` v `interface{ ~int | ~float64 }`? Co se pokazí bez ní?
8. Kdy generika a kdy interface? Dej příklad na obojí.

### Track C
9. Constraints říkají `n ≤ 10^5`. Jakou složitost cílíš a proč je `O(n²)` mimo?
10. `arr []int32`, hodnoty až `2^31-1`, počítáš `arr[i] + k`. Co se stane a jak to napíšeš správně?
11. Proč `for k := range m` nemůže rovnou tisknout výstup? Co uděláš místo toho?
12. Napiš zpaměti I/O kostru: čtení `n` čísel ze stdin + bufferovaný výstup. Co se stane bez `Flush()`?
13. Stránkované API vrací `total_pages: 0`. Co udělá tvůj cyklus?

### Track D
14. Proč projde `const u: UserId = new OrderId('x')` a jak tomu zabráníš (branded type)?
15. Proč se DTO v Nestu píše jako `class`, ne `interface`? Co se stane, když klient pošle `{ "age": "abc" }`?
16. `[10, 1, 5, 100].sort()` — co vrátí a co udělá s polem? Napiš řazení podle `score` desc, pak `name` asc, bez mutace.
17. `await Promise.all(urls.map(u => fetch(u)))`, třetí fetch selže. Co je s ostatními a jak docílit `errgroup.WithContext`?
18. Proč `next++` v `mapWithConcurrency` nepotřebuje mutex? Kde v Node race condition vzniknout může?
19. Co vypíše `setTimeout(A,0); Promise.resolve().then(B); (async()=>{C; await null; D})(); E`?
20. Proč DI nefunguje s parametrem typu `interface`? Co místo toho (abstract class / Symbol + `@Inject`)?
21. `@Param('id') id: number` a `map.get(id)` vrací vždy `undefined`. Proč? Dvě opravy.
22. Nakresli M → G → I → P → H → I → F. Kde vzniká 401 a kde 403? Proč je `APP_GUARD` lepší než `useGlobalGuards(new X())`?
23. E2E test pustí nevalidní email jako 201, produkce vrací 400. Příčina a trvalá oprava?

### Track F
27. `def add(item, bucket=[])` — co vypíše `add(1), add(2), add(3, [])` a proč? Jak funkci opravíš?
28. Handler začíná `limit = limit or 20`. Jaký vstup ten bug odhalí? Proč `is None`, ale nikdy `is` na čísla a stringy?
29. `Protocol` vs `ABC`: kdo a kdy ti řekne, že chybí metoda? Proč má `HasId` deklarovat `id` jako `@property`?
30. Python obdoba `fmt.Errorf("…: %w", err)` a `errors.As`? Co `except Exception` nechytí?
31. `xs = xs.sort(); print(xs)` a `g = (n * n for n in range(3)); print(sum(g), sum(g))` — co vypíšou?
32. `await asyncio.gather(*(fetch(u) for u in urls))`, třetí selže. Co je s ostatními, čím docílíš `errgroup.WithContext` a jaká výjimka pak vyletí?
33. `f(); print("a"); t = asyncio.create_task(f()); print("b"); await asyncio.sleep(0); print("c")` — co vypíše a čím se liší JavaScript?
34. Worker má holé `except:`. Proč se služba při deployi neukončí a `asyncio.timeout()` nevyhodí `TimeoutError`?
35. `GET /items/abc` na routu s `item_id: int`: jaký status a tělo, kdo to zařídil? Čím se to liší od `@Param('id') id: number` v Nestu?
36. `Depends(BooksService)` a `GET /books` je prázdný i po úspěšném `POST`. Proč? Dvě opravy.
37. Synchronní DB driver v `async def` handleru, 10 souběžných requestů po 200 ms. Co se stane a jaké máš tři opravy?
38. Nakresli cestu `POST /orders`. Kde vznikne 401, 404, 422 a 500? Kdy proběhne background task a úklid `yield` dependency?
39. Proč je auth dependency, a ne middleware? Co se stane po `raise HTTPException(401)` v middleware?
40. Test zavolá `monkeypatch.setattr(rates, "fetch_rate", fake)`, ale `checkout.py` volá dál skutečné API. Proč? Oprava v testu a návrhem kódu?
41. Dva testy sdílejí modulové `app` a jeden nastaví `dependency_overrides`. Co uvidí druhý test a jak to opravíš natrvalo?

### Track G
42. `class Point { public int X { get; set; } }`, `var b = a; b.X = 2;` a `HashSet` se dvěma `new() { X = 1 }`. Co vypíše `a.X`, `a == new Point { X = 2 }` a `set.Count`, a co se změní pro `struct` a pro `record`?
43. „Díky nullable reference types tu nikdy nebude null." Kudy se null za běhu dostane do `string Name` a co s tím uděláš na hranici HTTP?
44. Proč `stock["paper"]` hodí výjimku, když Go mapa vrátí nulu? Čtení s defaultem a počítadlo slov bez ohledu na velikost písmen.
45. Interface vs abstract class. Proč jde `List<Dog>` předat jako `IEnumerable<Animal>`, ale ne jako `List<Animal>`?
46. C# obdoba `fmt.Errorf("…: %w", err)` a `errors.As`. `throw ex;` vs `throw;`, a kdy proběhne filtr `when` vůči `finally`?
47. `var q = list.Where(x => { n++; return x > 1; }); q.Count(); q.Count();` pro `[1, 2, 3]` — kolik je `n`? Kdy hodí `First`, `Single`, `SingleOrDefault`?
48. `await Task.WhenAll(ids.Select(id => FetchAsync(id, ct)))`, třetí selže po 5 ms, ostatní trvají sekundu. Kdy jsi v `catch`, co chytíš, kde jsou ostatní chyby a jak z toho uděláš `errgroup.WithContext`?
49. `var t = F(); Console.WriteLine("a"); await t; Console.WriteLine("b");`, kde `F` vypíše `f`, počká a vypíše `g`. Co se vypíše a čím se liší Python?
50. `GetAsync(url).WaitAsync(TimeSpan.FromSeconds(2))` a worker s `catch (Exception e) { log(e); }`. Proč se worker při deployi neukončí a requesty dál běží? Oprav oba řádky.
51. `GET /books/abc` na `{id:int}` vs `GET /raw/abc` na `{id}` s `int id`. Jaké statusy a těla a proč se liší?
52. `BooksService` přes `AddScoped` a `GET /books` je prázdný i po `POST`. Proč, oprava, a co pak musíš v service ohlídat navíc oproti FastAPI?
53. Singleton `ReportCache` dostane v konstruktoru scoped `AppDbContext`. Co se stane v Production, co v Development a jak to chytíš v testu?
54. Nakresli cestu `POST /orders`: exception handler, routing, autentizace, autorizace, binding, validace, filtry, handler. Kde vznikne 400/401/403/404/405/500 a co dostane nepřihlášený s rozbitým tělem?
55. Autentizace vs autorizace: proč nepřihlášený na admin routě dostane 401 a přihlášený bez role 403? Co je špatně na `TypedResults.Forbid()` v handleru?
56. Service hodí `NotFoundException` a jindy `InvalidOperationException`. Co uvidí klient s `IExceptionHandler` + `AddProblemDetails` a co bez nich? Proč request-id nastavuješ v `OnStarting`?
57. Test v `configure` registruje fake repozitář, ale endpoint vrací data z in-memory implementace, a „prázdný title → 400" dává 201. Jaké dvě chyby jsou v `App.Build` a v DTO?
58. Zákazníci s počtem objednávek: bez `Include` všude 0, s opravou ve smyčce stránka trvá sekundy. Kolik SQL dotazů pošle která varianta a jak to napíšeš správně?
59. `GET /users?page=3&size=500&sort=passwordHash` — co se má stát a kde? Proč by test nad EF InMemory providerem prošel, i když produkce selže?
