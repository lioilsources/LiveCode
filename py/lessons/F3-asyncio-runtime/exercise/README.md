# Exercise F3 — retry + batch processor s limitem a zrušením

**Časový limit: 30 minut** (realistická live-coding úloha: „zpracuj 10 000 položek
proti křehkému API, max 5 souběžně, s retry a zrušitelně").

Implementuj v `batch.py` dvě funkce. Kostra se naimportuje a hází
`NotImplementedError("TODO")`; typy (`Sleep`, `Rand`, `BatchResult`) jsou hotové.

## 1) `retry(fn, …)`

```python
async def retry[T](
    fn: Callable[[int], Awaitable[T]],
    *,
    retries: int = 3, base: float = 0.1, max_delay: float = 5.0,
    should_retry: Callable[[Exception], bool] = always_retry,
    sleep: Sleep = asyncio.sleep, rand: Rand = random.random,
) -> T
```

- Zavolej `fn(0)`; při chybě počkej a zkus `fn(1)`, … — celkem nejvýš `1 + retries` pokusů.
- Čekání před pokusem `n + 1`: **full jitter** — `rand() * min(max_delay, base * 2**n)`
  **sekund**, přes injektovaný `sleep`. Po posledním pokusu už se nečeká.
- `should_retry(error)` vrátí `False` → chybu hned vyhoď, bez čekání.
- Po vyčerpání pokusů vyhoď **poslední** chybu.
- **Zrušení se neretryuje.** `CancelledError` proletí ven, ať přijde během `fn`,
  nebo během čekání mezi pokusy.

## 2) `process_batch(items, worker, …)`

```python
async def process_batch[T, R](
    items: Sequence[T],
    worker: Callable[[T], Awaitable[R]],
    *,
    concurrency: int, retries: int = 0, base: float = 0.1,
    sleep: Sleep = asyncio.sleep, rand: Rand = random.random,
) -> BatchResult[T, R]
```

- Nejvýš `concurrency` souběžně běžících `worker` volání — pool, ne dávky.
- Každá položka jde přes `retry` (`retries`, `base`, `sleep` a `rand` předej dál).
- **Selhání jedné položky nezastaví ostatní** — sesbírej je:
  `BatchResult(ok=[(item, value)], failed=[(item, error)])`, obojí **v pořadí vstupu**.
- **Zrušení celé dávky není selhání položky.** Když volající zruší task
  (`task.cancel()`) nebo dávku obalí `asyncio.timeout()`: rozběhnuté workery
  dostanou `CancelledError`, žádná další položka se nespustí a z `process_batch`
  vyletí `CancelledError` (resp. z `timeout` bloku `TimeoutError`).
- `items` neměň; `None` i `0` jsou platný výsledek workera.

### Kde je `signal`?

V TS verzi (D3) bral `worker` `AbortSignal` a `retry` měl `signal` v options.
Tady žádný takový parametr není: zrušení je v asyncio vlastnost **tasku**, ne
argument. Volající zruší task a výjimka přiletí na tvůj `await` sama. Tvoje
práce není zrušení implementovat, ale **nerozbít ho** — což je přesně to, co
testy hlídají.

## Co interviewer sleduje

- Respektuješ limit souběžnosti — ne `asyncio.gather` přes všechny položky.
- `except Exception`, ne holé `except:` ani `except BaseException` — a umíš říct proč.
- Rozlišíš „položka selhala" (sesbírat) vs. „celé zrušeno" (propustit ven).
- `fn` je funkce, ne korutina: korutinu jde awaitnout jen jednou, každý pokus
  potřebuje novou.
- Čas a náhoda jsou injektované — test backoffu nečeká ani milisekundu.
- Umíš říct, proč retry patří jen na idempotentní operace.

```bash
uv run pytest lessons/F3-asyncio-runtime/exercise             # tvoje řešení
uv run pytest lessons/F3-asyncio-runtime/exercise/solution    # vzorové (až po pokusu)
```
