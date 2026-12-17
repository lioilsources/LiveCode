# Drills — asyncio do prstů

> Nejsou na pochopení, ale na **psaní**. Každý `drill.py` je prázdný (jen zadání
> v komentáři), píše se z prázdné stránky a má test. Cíl: napsat `gather`,
> `TaskGroup`, semafor a frontu s workery **bez přemýšlení nad syntaxí**.

## Jak drilovat

1. Otevři `drill.py` — je prázdný. Napiš řešení **bez koukání** do LESSON.md.
2. `uv run pytest lessons/F3-asyncio-runtime/drills/0N-…` — dokud tam funkce není,
   hlásí pytest `ImportError: cannot import name …`. To je záměr.
3. Zelená → další drill.
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 3–5 minut, třetí kolo naslepo.

```bash
uv run pytest lessons/F3-asyncio-runtime/drills/04-map-concurrency   # jeden
uv run pytest lessons/F3-asyncio-runtime/drills                      # všechny
```

Testy skoro neměří čas — **počítají, kolik volání běží zároveň**, a sledují, jestli
zrušená práce opravdu dostala `CancelledError`. Tak poznají dávky od poolu
a spolknuté zrušení od propuštěného.

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | `fetch_sequential` / `fetch_parallel` | `[await f(i) for i in ids]` vs `await asyncio.gather(*(f(i) for i in ids))` | smyčka vs goroutiny + `WaitGroup` |
| 02 | `gather_settled` | `gather(*aws, return_exceptions=True)` + `isinstance(r, BaseException)` | `WaitGroup` + slice chyb |
| 03 | `with_timeout` + `OperationTimeout` | `async with asyncio.timeout(s):`, `except TimeoutError as e: raise … from e` | `context.WithTimeout` |
| 04 | `map_with_concurrency` | `Semaphore(limit)`, `async with sem:` uvnitř tasku, `gather` | `errgroup.SetLimit` |
| 05 | `run_workers` nad `asyncio.Queue` | `get` → `try/except Exception/finally: task_done()`, `join()`, `cancel()` + `gather` | N goroutin nad `jobs` channelem + `wg.Wait()` + `close(jobs)` |
| 06 | `run_all` (první chyba ruší ostatní) | `async with asyncio.TaskGroup() as tg:`, `except ExceptionGroup as eg` | `errgroup.WithContext` |

## 6 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```python
# 1) sekvenčně vs souběžně
out = [await get(i) for i in ids]
out = await asyncio.gather(*(get(i) for i in ids))

# 2) sesbírej úspěchy i chyby
for r in await asyncio.gather(*aws, return_exceptions=True):
    if isinstance(r, BaseException): errors.append(f"{type(r).__name__}: {r}")
    else: values.append(r)

# 3) timeout, který práci opravdu zruší
try:
    async with asyncio.timeout(seconds):
        return await op
except TimeoutError as e:
    raise OperationTimeout(seconds) from e

# 4) limit souběžnosti
sem = asyncio.Semaphore(limit)
async def one(item: T) -> R:
    async with sem:
        return await fn(item)
return await asyncio.gather(*(one(item) for item in items))

# 5) workeři nad frontou + čisté ukončení
async def worker() -> None:
    while True:
        item = await queue.get()
        try: await handler(item)
        except Exception as e: errors.append(e)      # ne holé except: CancelledError musí projít
        finally: queue.task_done()
workers = [asyncio.create_task(worker()) for _ in range(n)]
try:
    await queue.join()
finally:
    for w in workers: w.cancel()
    await asyncio.gather(*workers, return_exceptions=True)

# 6) první chyba zruší sourozence
try:
    async with asyncio.TaskGroup() as tg:
        tasks = [tg.create_task(fn()) for fn in fns]
except ExceptionGroup as eg:
    raise eg.exceptions[0] from None
return [t.result() for t in tasks]
```
