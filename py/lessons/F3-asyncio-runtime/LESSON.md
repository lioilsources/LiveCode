# F3 — asyncio & runtime

> `asyncio` vypadá jako Promises z Tracku D a láká myslet v goroutinách. Ve čtyřech
> věcech se ale chová **jinak než Go i Node**: zavolání async funkce nic nespustí
> (Promise je eager, korutina líná), timeout práci **opravdu zruší** (`Promise.race`
> ne), `TaskGroup` při chybě **zruší sourozence** (`gather` ani `Promise.all` ne)
> a zrušení nepřijde jako signál ke kontrole, ale jako **výjimka v místě `await`**.
> Na těch čtyřech větách stojí většina otázek na pohovoru.

## 1. Model běhu — GIL a tři způsoby, jak dělat víc věcí naráz

**GIL** (Global Interpreter Lock) je zámek interpretu CPython: Python bytecode
vykonává v jednu chvíli **jen jedno vlákno**. Vlákno GIL pouští, když čeká na I/O
(socket, soubor, `time.sleep`) nebo když běží C kód, který ho sám uvolní
(hashování, komprese, NumPy). Vlákna tedy zrychlí **čekání, ne počítání**.

| | `asyncio` | `threading` | `multiprocessing` |
|---|---|---|---|
| Co to je | 1 vlákno, event loop, tasky | vlákna OS pod jedním GILem | víc procesů, každý svůj interpret i GIL |
| Přepíná se | kooperativně, **jen na `await`** | preemptivně (GIL se předává po ~5 ms) | plánuje OS |
| Běží Python kód paralelně? | ne | ne — paralelní je jen čekání | **ano**, na všech jádrech |
| Hodí se na | hodně I/O (tisíce spojení) | blokující knihovnu bez async API | CPU práci |
| Cena | task = pár kB | vlákno OS; desítky, ne tisíce | start procesu, argumenty se picklují |
| Go obdoba | goroutiny při `GOMAXPROCS=1` bez preempce | goroutiny pod jedním globálním mutexem | víc procesů (v Go nepotřebuješ) |
| Node obdoba | event loop + Promises | thread pool v libuv | `worker_threads` / `cluster` |

Změřeno na Pythonu 3.13, čtyři stejné úlohy:

| | za sebou | 4 vlákna | 4 procesy |
|---|---|---|---|
| CPU: `sum(i * i for i in range(8_000_000))` | 1,3 s | **1,3 s** | 0,5 s |
| čekání: `time.sleep(0.2)` | 0,8 s | **0,2 s** | — |

**Analogie:** asyncio je tentýž **jeden číšník** jako Node: vezme objednávku, předá
ji do kuchyně (I/O) a jde k dalšímu stolu. Vlákna jsou **víc číšníků, ale jediný
bloček na objednávky** (GIL): psát může jen ten, kdo ho drží; kdo čeká na kuchyni,
bloček odloží. Procesy jsou **víc restaurací**, každá s vlastním číšníkem
i bločkem, a vzkazy si posílají kurýrem (pickle). Go je jedna restaurace
s padesáti číšníky, kde má bloček každý.

**Free-threaded build:** od 3.13 existuje experimentální CPython bez GILu
(`python3.13t`, PEP 703) a od 3.14 je oficiálně podporovaný (PEP 779). Pořád je to
ale volitelný build, ne výchozí, a jednovláknový kód v něm běží o něco pomaleji —
počítej s tím, že produkce, do které jdeš, GIL má.

> Věta na pohovor: **„asyncio je jedno vlákno a kooperativní přepínání na await —
> škáluje I/O, ne CPU. Vlákna kvůli GILu zrychlí jen čekání; na CPU práci jsou
> procesy."**

## 2. Korutina vs Task — korutina je LÍNÁ 🧨

```python
async def fetch_user(user_id: int) -> User: ...

coro = fetch_user(1)                        # 🧨 NEBĚŽÍ NIC — máš jen objekt korutiny
user = await fetch_user(1)                  # běží inline v tomhle tasku, čekáš na výsledek
task = asyncio.create_task(fetch_user(1))   # naplánováno: poběží souběžně (≈ go f())
user = await task                           # čekáš na výsledek tasku
asyncio.run(main())                         # vstupní bod, jednou za program: loop + main + úklid
```

| | Go | JS / TS (i Dart) | Python |
|---|---|---|---|
| zavolání `f()` | proběhne celá | **běží hned** (synchronně až po první `await`), vrací Promise | vrátí **korutinu**, neběží nic |
| start na pozadí | `go f()` | samotné `f()` | `asyncio.create_task(f())` |
| čekání na výsledek | channel / `wg.Wait()` | `await p` | `await task` |

- **Zapomenutý `await` není chyba, jen varování.** `save(order)` bez `await` neudělá
  nic; až korutinu uklidí GC, vypíše se
  `RuntimeWarning: coroutine 'save' was never awaited`. mypy to chytí
  (`[unused-coroutine]`). Horší je `if is_admin(user):` — objekt korutiny je pravdivý,
  podmínka platí **vždy** a strict mypy mlčí (chce `enable_error_code = truthy-bool`).
- **Práce se předává jako korutina, ne jako funkce.** V TS musel pool brát
  `() => Promise`, jinak by vše běželo hned. Tady je `fetch_user(1)` sama odložená
  práce — proto `gather(fetch_user(1), fetch_user(2))`.
- **Korutina je na jedno použití:** druhý `await` na tutéž korutinu =
  `RuntimeError: cannot reuse already awaited coroutine`. Task (jako Promise) jde
  awaitovat opakovaně. Proto retry bere funkci, která korutinu vyrobí znovu.
- **`await` není automaticky bod přepnutí.** Async funkce běží synchronně až do
  prvního *skutečného* čekání (I/O, `sleep`, nehotový task). `await` na korutinu,
  která nikde nečeká, event loop ke slovu nepustí.
- **`create_task` nespustí task hned** — jen ho zařadí. Rozběhne se, až tvůj kód
  narazí na skutečné čekání. (V JS se tělo rozběhne už při zavolání.)

### „Co to vypíše?"

```python
async def child(name: str) -> None:
    print(f"{name}1")
    await asyncio.sleep(0)                  # skutečné přerušení: pusť ostatní
    print(f"{name}2")

async def main() -> None:
    c = child("A")                          # korutina: nic
    t = asyncio.create_task(child("B"))     # task: zařazen, neběží
    print("M1")
    await c                                 # A běží inline v main
    print("M2")
    await t
    print("M3")
```

Výstup: `M1 A1 B1 A2 M2 B2 M3`. `M1` je první, protože se ještě nerozběhlo nic
(v JS by `A1 B1` byly před ním). `await c` pustí A; na jeho `sleep(0)` dostane
slovo B (`B1`), pak se vrátí A (`A2`, `M2`). `await t` počká na zbytek B.

### Drž si referenci na task 🧨

Event loop drží na tasky jen **slabé reference**. Task, který nikam neuložíš,
může GC uklidit uprostřed práce (`Task was destroyed but it is pending!`):

```python
background: set[asyncio.Task[None]] = set()
task = asyncio.create_task(send_email(user))    # fire-and-forget
background.add(task)
task.add_done_callback(background.discard)
```

A výjimka v tasku, na který nikdo nečeká, proces **neshodí** (v Node unhandled
rejection, v Go panic): jen se zaloguje `Task exception was never retrieved`.
Tiché selhání — další důvod pro `TaskGroup`.

> Věta na pohovor: **„Zavolání async def nic nespustí, vrátí korutinu. Běh začne
> až await (inline) nebo create_task (souběžně) — proto se v Pythonu práce předává
> jako korutina, kdežto v JS musím předat funkci."**

## 3. Sekvenčně vs souběžně

```python
# 🐢 sekvenčně — 3 × 100 ms
users = [await get_user(i) for i in ids]

# 🚀 souběžně — ~100 ms, výsledky v pořadí vstupu
users = await asyncio.gather(*(get_user(i) for i in ids))

# 🚀 souběžně a strukturovaně (3.11+) — chyba zruší ostatní, viz sekce 4
async with asyncio.TaskGroup() as tg:
    tasks = [tg.create_task(get_user(i)) for i in ids]
users = [t.result() for t in tasks]             # po bloku jsou všechny hotové
```

`await` ve smyčce není chyba sám o sobě — je správně, když na sobě kroky závisejí.
Dvě pasti, které z JS neznáš:

- `a = get_user(1); b = get_user(2); await a; await b` je v Pythonu **sekvenční**
  (~100 ms místo ~50 ms, `examples/01`, bod 5). V JS by oba Promise už běžely; tady
  neběží nic, dokud korutinu neawaitneš. Souběžné to je až s `create_task` nebo `gather`.
- `[get_user(i) for i in ids]` bez `await` je list korutin. Nic se nestáhlo.

## 4. Kombinátory — tabulka, kterou chceš umět naslepo

| | Čeká na | Výsledek | Při chybě | Go | TS |
|---|---|---|---|---|---|
| `gather(*aws)` | všechny, nebo první chybu | `list` hodnot ve **stejném pořadí** | vyhodí první chybu; ostatní **běží dál** | `WaitGroup` + první chyba | `Promise.all` |
| `gather(*aws, return_exceptions=True)` | všechny | `list` hodnot **i výjimek** v pořadí | nevyhodí; výjimka je položka listu | `WaitGroup` + slice chyb | `Promise.allSettled` |
| `async with TaskGroup() as tg` | všechny, nebo první chybu | `task.result()` po bloku | **zruší sourozence**, počká na ně, vyhodí `ExceptionGroup` | `errgroup.WithContext` | nemá (ručně `AbortController`) |
| `wait(tasks, return_when=FIRST_COMPLETED)` | první hotový (i chybou) | `(done, pending)` — množiny tasků | nevyhodí; `pending` běží dál, zruš si je sám | `select` přes víc channelů | `Promise.race` |
| `as_completed(aws)` | postupně, jak dobíhají | iterátor; `await` položky dá výsledek | vyletí na tom `await`; ostatní běží dál | `for r := range results` | nemá |

- `gather` a `as_completed` si z korutin udělají tasky samy; `wait` chce hotové
  tasky (korutinu odmítne s `TypeError`).
- mypy typuje `gather(a, b)` jako `tuple[A, B]` a `gather(*xs)` jako `list[X]`;
  za běhu je to vždy `list`.
- Zrušíš-li task, který v `gather` čeká, zruší `gather` i své děti (`examples/02`,
  bod 6). Při **chybě** jednoho z nich ne — o tom je zbytek sekce.

### Kritická nuance: `gather` NIC NERUŠÍ, `TaskGroup` ano ⚠️

`gather` při první chybě jen **přestane čekat** — ostatní tasky běží dál (requesty
letí, zápisy se dějí) a jejich výsledky se zahodí. Přesně jako `Promise.all`.
`TaskGroup` je `errgroup.WithContext`: první chyba zruší sourozence, počká, až po
sobě uklidí, a teprve pak vyhodí `ExceptionGroup` se všemi chybami.

```python
try:
    async with asyncio.TaskGroup() as tg:
        tg.create_task(charge(order))
        tg.create_task(reserve_stock(order))
except* PaymentError as eg:         # except* vybere z grupy výjimky daného typu
    log(eg.exceptions)              # tuple skutečných výjimek
except* TimeoutError:
    ...
```

`except*` nejde kombinovat s `except` v jednom `try`. Bez něj chytíš
`except ExceptionGroup as eg` a sáhneš do `eg.exceptions`.

> Věta na pohovor: **„gather je fail-fast, ale ne cancel-fast, stejně jako
> Promise.all. TaskGroup je errgroup: první chyba zruší sourozence, počká na ně
> a vyhodí ExceptionGroup."**

## 5. Zrušení — `CancelledError` přiletí v místě `await`

`task.cancel()` jen **požádá**. V tasku pak na nejbližším `await` (obvykle na
tom, kde zrovna visí) vyletí `asyncio.CancelledError` a šíří se nahoru jako každá
jiná výjimka. Když doletí až ven, je task `cancelled()`.

```python
async def download(url: str) -> bytes:
    conn = await connect(url)
    try:
        return await conn.read()        # ← tady vyletí CancelledError
    finally:
        await conn.close()              # úklid proběhne i při zrušení (≈ defer)
```

- `CancelledError` dědí z **`BaseException`**, ne z `Exception`. Proto
  `except Exception` zrušení **propustí** ✅ a holé `except:` nebo
  `except BaseException` ho **spolkne** 🧨 — task běží dál, `cancel()` nezabral
  a `asyncio.timeout` nevyhodí nic (`examples/04`, body 3 a 4).
- Chytáš-li ho kvůli úklidu nebo logu, **vždy `raise`**. Úklid patří do `finally`
  nebo `async with`.
- Kód bez `await` zrušit nejde (CPU smyčka, blokující volání) — stejně jako
  goroutina, která se na `ctx` nedívá.
- `asyncio.shield(aw)` ochrání vnitřní práci před zrušením zvenku; čekající
  `await` přesto dostane `CancelledError`, práce doběhne na pozadí.

| Go | asyncio |
|---|---|
| `ctx, cancel := context.WithCancel(parent)` | `task = asyncio.create_task(work())` — držadlem je task |
| `cancel()` | `task.cancel()` |
| `case <-ctx.Done():` / `ctx.Err()` | nic nekontroluješ: `CancelledError` vyletí na `await` |
| `errors.Is(err, context.Canceled)` | `except asyncio.CancelledError: …; raise` |
| `context.WithTimeout(ctx, d)` | `async with asyncio.timeout(d):` |
| `errors.Is(err, context.DeadlineExceeded)` | `except TimeoutError` |
| `ctx` jako první parametr všude | žádný parametr — zrušení patří tasku |
| strom contextů (rodič zruší děti) | `TaskGroup`; `await f()` inline je tentýž task |
| `context.WithoutCancel(ctx)` | `asyncio.shield(aw)` |
| `ctx.Value(key)` | `contextvars.ContextVar` (sekce 11) |
| `defer cleanup()` | `try/finally`, `async with` |

Rozdíl, který musíš říct: v Go i Node je zrušení **notifikace**, kterou kód musí
sám číst a předávat dolů; co signal nepřijme, zrušit nejde. V asyncio je zrušení
**výjimka doručená runtimem** — projde každou funkcí, která awaituje, bez jediného
parametru. Nemůžeš ho zapomenout předat. Můžeš ho jen spolknout.

> Věta na pohovor: **„V Go zrušení čtu z ctx.Done(), v asyncio mi přiletí jako
> CancelledError na await. Je to BaseException, takže except Exception ho pustí —
> a proto nikdy holé except a po úklidu vždy raise."**

## 6. Timeout — práce se OPRAVDU zruší

```python
try:
    async with asyncio.timeout(2):          # 3.11+; SEKUNDY, ne milisekundy ⚠️
        user = await fetch_user(1)
        orders = await fetch_orders(user)   # limit platí pro celý blok dohromady
except TimeoutError:
    ...
```

Po 2 s `timeout` **zruší aktuální task**: uvnitř bloku vyletí na `await`
`CancelledError`, proběhnou `finally` a na výstupu z bloku se změní na
`TimeoutError`. Request je tedy opravdu ukončený a spojení zavřené. To je
`context.WithTimeout`, ne `Promise.race` — ten jen přestal čekat a práce běžela dál.

- Starší kód: `await asyncio.wait_for(fetch_user(1), timeout=2)` — totéž pro jeden
  awaitable. `asyncio.TimeoutError` je od 3.11 alias vestavěného `TimeoutError`.
- Funkce si nebere `timeout=` parametr (ruff `ASYNC109`) — **volající** ji obalí.
  Obdoba toho, že v Go deadline nese `ctx`, ne argument navíc.
- Absolutní deadline: `asyncio.timeout_at(loop.time() + 2)`.

## 7. Concurrency limit — worker pool v asyncio

`gather(*(fetch(i) for i in ids))` na 10 000 ID = **10 000 requestů naráz**.
„API snese 5 souběžně" je nejčastější async live-coding úloha; Python verze
`errgroup.SetLimit(5)` má dva tvary.

**Tvar A — semafor + `gather`** (umět naslepo; drill 04):

```python
async def map_with_concurrency[T, R](
    items: Sequence[T], limit: int, fn: Callable[[T], Awaitable[R]]
) -> list[R]:
    sem = asyncio.Semaphore(limit)

    async def one(item: T) -> R:
        async with sem:                     # dovnitř se vejde nejvýš `limit` tasků
            return await fn(item)

    return await asyncio.gather(*(one(item) for item in items))    # pořadí drží gather
```

Tasků vznikne 10 000 (levné, čekají na semaforu), ale uvnitř `fn` jich je nejvýš
`limit`. Semafor musí být **uvnitř** tasku kolem volání. Dávky po `limit`
(`gather` na pět, pak na dalších pět) nejsou pool: jedna pomalá položka zdrží
celou dávku.

**Tvar B — N workerů nad `asyncio.Queue`** (≈ goroutiny nad `jobs` channelem; drill 05):

```python
async def worker() -> None:
    while True:
        item = await queue.get()            # ≈ for item := range jobs
        try:
            await handle(item)
        except Exception as e:              # ne holé except: CancelledError musí projít
            errors.append(e)
        finally:
            queue.task_done()               # ≈ wg.Done()

workers = [asyncio.create_task(worker()) for _ in range(n)]
try:
    await queue.join()                      # ≈ wg.Wait()
finally:
    for w in workers:
        w.cancel()                          # visí na get() — bez toho by viseli navždy
    await asyncio.gather(*workers, return_exceptions=True)
```

Kdy který: A, když znáš všechny položky předem; B, když práce přitéká nebo ji
workeři sami přidávají (crawler) a chceš backpressure — `Queue(maxsize=100)` je
buffered channel, `await queue.put()` blokuje producenta. Od 3.13 umí fronta
`queue.shutdown()` (≈ `close(ch)`): `get()` pak vyhodí `QueueShutDown`.

- **Pořadí výsledků:** v A ho drží `gather`, v B zapisuj přes index, ne `append`.
- **Chyba:** `gather` ostatní neruší (sekce 4). Semafor + `TaskGroup` =
  `errgroup.WithContext` + `SetLimit`.
- ⚠️ Výjimka ve workerovi bez `except` ho tiše zabije; když umřou všichni,
  `queue.join()` už nikdy neskončí.

> Věta na pohovor: **„gather přes všechno je neomezená souběžnost. Limit je semafor
> kolem volání uvnitř každého tasku, nebo N workerů nad frontou."**

## 8. Races v jednom vlákně

Přepnout se dá **jen na `await`, který opravdu čeká**. Kód mezi dvěma awaity je
atomický: `counter += 1` ani `i = next_index; next_index += 1` zámek nepotřebují
(v Go by to byl data race). Race vznikne, když mezi *check* a *act* stojí `await`:

```python
async def get_user(user_id: int) -> User:
    if user_id not in cache:                    # check
        cache[user_id] = await load(user_id)    # 🧨 await mezi check a act
    return cache[user_id]
```

Tři souběžná volání → tři `load` (`examples/03`). Dvě opravy:

```python
async with lock:                                # 1) asyncio.Lock — drží se i přes await
    if user_id not in cache:
        cache[user_id] = await load(user_id)

task = tasks.get(user_id)                       # 2) singleflight: ukládej Task, ne hodnotu
if task is None:                                #    mezi get a zápisem není await → atomické
    task = tasks[user_id] = asyncio.create_task(load(user_id))
return await task                               #    Task jde awaitovat opakovaně
```

`asyncio.Lock` není reentrantní (druhý `async with lock` v témže tasku = deadlock)
a serializuje i jiné klíče. U singleflightu vyhoď z cache task, který selhal.

> Věta na pohovor: **„V asyncio nemám data races na úrovni instrukcí, ale mám
> logické race conditions mezi awaity — check-then-act přes await není atomický."**

## 9. Blokování event loopu 🧨

```python
async def report() -> Report:
    time.sleep(1)                       # 🧨 stojí VŠECHNY requesty, ne jen tenhle
    data = requests.get(url)            # 🧨 synchronní HTTP klient
    stats = crunch(data.json())         # 🧨 CPU práce v čistém Pythonu
```

V `async def` musí být každé čekání `await`. Jedno blokující volání = číšník loupe
brambory a restaurace stojí (`examples/04`, bod 5: během `time.sleep(0.3)` ani tick).

| Co blokuje | Náhrada |
|---|---|
| `time.sleep(s)` | `await asyncio.sleep(s)` |
| sync klient / driver | async verze (`httpx2.AsyncClient`, async DB driver) |
| knihovna bez async API | `await asyncio.to_thread(fn, *args)` — vlákno z poolu, loop běží dál |
| CPU práce | `await loop.run_in_executor(process_pool, fn, arg)` nebo jiná služba |

- `to_thread` CPU práci nezrychlí (GIL), jen uvolní event loop. Na CPU patří
  `ProcessPoolExecutor`; funkce i argumenty se picklují.
- Zrušení funkci ve vlákně nezastaví — zruší se jen čekání na ni, vlákno doběhne.
- **Jak si toho všimneš:** debug mode (`asyncio.run(main(), debug=True)` nebo
  `PYTHONASYNCIODEBUG=1`) zaloguje vše, co drželo loop přes 100 ms:
  `Executing <Task … coro=<report() …>> took 0.310 seconds`. V produkci: latence
  **všech** endpointů roste naráz.

> Věta na pohovor: **„V async def nesmí být nic blokujícího. Blokující knihovnu
> pošlu do vlákna přes to_thread, CPU práci do process poolu; event loop je jen na
> orchestraci I/O."**

## 10. Retry s exponential backoff + jitter

Stejné jako v Go a TS: `delay = base * 2**attempt`, strop, náhodný jitter (ať se
klienti nesynchronizují — „thundering herd").

```python
async def retry[T](
    fn: Callable[[], Awaitable[T]],             # funkce, ne korutina — každý pokus novou
    *,
    retries: int = 3,
    base: float = 0.1,
    max_delay: float = 5.0,
    should_retry: Callable[[Exception], bool] = lambda e: True,
    sleep: Callable[[float], Awaitable[None]] = asyncio.sleep,   # injektováno kvůli testům
    rand: Callable[[], float] = random.random,
) -> T:
    attempt = 0
    while True:
        try:
            return await fn()
        except Exception as e:                  # ⚠️ ne BaseException: zrušení se neretryuje
            if attempt >= retries or not should_retry(e):
                raise
        await sleep(rand() * min(max_delay, base * 2**attempt))    # „full jitter"
        attempt += 1
```

Na co se ptají:

- **Zrušení.** V TS jsi protahoval `signal` do `fn` i do `sleep`. Tady nula řádků:
  `CancelledError` vyletí z `await fn()` i z `await sleep(…)` a `except Exception`
  ho pustí. Holé `except:` by zrušený pokus klidně zopakovalo 🧨.
- **Injektovaný `sleep` a `rand`:** test dá `rand=lambda: 1.0` a falešný `sleep`,
  který si zpoždění jen zapíše. Backoff ověříš bez čekání.
- Retryuj jen **retryable** chyby (síť, 5xx, 429), ne 400/404 → `should_retry`.
- Retry **neidempotentní** operace (POST platby) bez idempotency key = dvojí platba.
- V produkci knihovna `tenacity`; na pohovoru napiš ručně.

## 11. `async with`, `async for`, async generátory, `contextvars`

- **`async with x:`** — context manager, jehož vstup a výstup se awaitují
  (`__aenter__` / `__aexit__`): spojení, zámky, `timeout`, `TaskGroup`. Vlastní
  nejsnáz přes `@contextlib.asynccontextmanager` + `try: yield … finally:`.
- **`async for item in source:`** — iterace, kde se čeká na každý prvek
  (≈ `for v := range ch`). Zdroj nejčastěji napíšeš jako **async generátor**:

```python
async def paginate(fetch_page: Callable[[int], Awaitable[Page]]) -> AsyncIterator[Item]:
    page = 1
    while True:
        result = await fetch_page(page)
        for item in result.items:
            yield item                      # async def + yield = async generátor
        if page >= result.total_pages:
            return
        page += 1

async for item in paginate(fetch_page): ...
items = [item async for item in paginate(fetch_page)]
```

- **`contextvars`** — data vázaná na request bez předávání parametrem; nejbližší
  obdoba `ctx.Value(key)` (v Node `AsyncLocalStorage`). Každý task dostane při
  vzniku **kopii** kontextu: souběžné requesty se nepletou, tasky z nich vytvořené
  (i `to_thread`) hodnotu zdědí, změna v dítěti se k rodiči nevrátí. Použiješ v F5.

```python
request_id: ContextVar[str] = ContextVar("request_id", default="-")
request_id.set("req-42")        # v middleware
request_id.get()                # kdekoli hlouběji — třeba v log formatteru
```

## 12. Vlákna — do hovoru

- `threading.Lock` (`with lock:`) ≈ `sync.Mutex`; `queue.Queue` ≈ channel mezi vlákny.
- `ThreadPoolExecutor(max_workers=8)`: `pool.map(fn, items)` nebo
  `pool.submit(fn, x)` → `Future`. Z asyncio se na něj chodí přes `to_thread`.
- **`x += 1` není atomické ani s GILem** — je to načti, přičti, ulož, a GIL se může
  předat uprostřed. Změřeno: 8 vláken × 200 000 × `counter += step()` dalo v jednom
  běhu 1 407 523 místo 1 600 000; s `with lock:` přesně. (Holé `counter += 1` na
  CPythonu 3.13 většinou projde — detail implementace, ne záruka.)
- **FastAPI (F4):** endpoint `async def` běží přímo na event loopu, takže
  blokující volání v něm zastaví všechny requesty. Endpoint `def` pustí FastAPI
  ve **thread poolu** (výchozí limit 40 vláken) — blokující kód tam nevadí.
  Pravidlo: `async def` jen tehdy, když je všechno uvnitř `await`; jinak `def`.

## 13. Shrnutí — pravidla do kapsy

1. asyncio = 1 vlákno, přepíná se jen na `await`. GIL: vlákna zrychlí čekání, CPU jen procesy.
2. Zavolání `async def` nic nespustí. Běh = `await` (inline) nebo `create_task` (souběžně).
3. Zapomenutý `await` = jen `RuntimeWarning`; korutina je pravdivá; jde awaitnout jednou.
4. `create_task` → drž referenci; na výjimku v zapomenutém tasku nikdo nepřijde.
5. `gather` = fail-fast, **ne cancel**. `return_exceptions=True` = sesbírej vše. `TaskGroup` = errgroup + `ExceptionGroup`.
6. Zrušení = `CancelledError` v místě `await`. Je to `BaseException`: nikdy holé `except:`, po úklidu `raise`.
7. `asyncio.timeout()` práci opravdu zruší a hodí `TimeoutError`. Časy jsou v sekundách.
8. `gather` přes všechno = neomezená souběžnost. Limit = `Semaphore` uvnitř tasku, nebo `Queue` + workeři.
9. Race conditions jen přes `await`: check-then-act → `Lock`, nebo cache Tasků.
10. V `async def` nic blokujícího: `to_thread` na blokující knihovnu, process pool na CPU.
11. Retry: funkce (ne korutina), `except Exception`, jitter, injektovaný `sleep` a `rand`.

## Kontrolní otázky

1. Napíšeš `results = await asyncio.gather(*(fetch(u) for u in urls))` a třetí
   `fetch` selže. Co se stane s ostatními requesty, čím to přepíšeš, aby se to
   chovalo jako `errgroup.WithContext`, a jaká výjimka z toho pak vyletí?
2. Co vypíše tenhle kód a proč? Čím by se lišil ekvivalent v JavaScriptu?
   `async def f(): print("f")` a v `main`: `f(); print("a");
   t = asyncio.create_task(f()); print("b"); await asyncio.sleep(0); print("c")`.
   (Odpověď: `a b f c` a na začátku `RuntimeWarning: coroutine 'f' was never awaited`.)
3. Worker má ve smyčce `try: await process(job)` a pod tím holé `except:` s logem.
   Služba se při deployi neukončí a `asyncio.timeout()` kolem workera nikdy
   nevyhodí `TimeoutError`. Proč — a jak má `except` vypadat správně?
