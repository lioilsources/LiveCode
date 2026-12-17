# Task 03 — Retry s exponential backoff + jitter + zrušení

**Časový limit: 15 minut** · čistý Python / asyncio · vzor: Go `Retry(ctx, attempts, fn)` přeložené do asyncia

Totéž jako Go úloha 8 a TS task 03, jen tu není žádný `ctx` ani `AbortSignal`.
Zrušení přijde jako `asyncio.CancelledError` v místě `await`, a
`select { case <-time.After(d): case <-ctx.Done(): }` je tady obyčejné
`await sleep(d)`. Zrušitelné čekání nestavíš, jen ho nesmíš rozbít.

## Zadání

```python
def backoff_delay(n: int, base: float, cap: float, rand: Callable[[], float]) -> float

async def retry[T](
    fn: Callable[[int], Awaitable[T]],
    *,
    retries: int,
    base_delay: float,
    max_delay: float,
    should_retry: Callable[[Exception, int], bool] | None = None,
    sleep: Callable[[float], Awaitable[None]] = asyncio.sleep,
    rand: Callable[[], float] = random.random,
) -> T
```

- `backoff_delay`: **full jitter** — `rand() * min(cap, base * 2**n)`, sekundy
  jako `float`. Nesmí spadnout ani pro obří `n`.
- `retry`: zavolá `fn(attempt)` (attempt od 1). Při chybě počká
  `backoff_delay(attempt - 1, base_delay, max_delay, rand)` přes **injektovaný**
  `sleep` a zkusí znovu, celkem nejvýš `retries + 1` pokusů.
- Po vyčerpání pokusů vyhodí **poslední** chybu; po posledním pokusu už nečeká.
- `should_retry(exc, attempt)` vrátí `False` → hned vyhodí tu chybu, bez čekání.
- **`asyncio.CancelledError` se nikdy neopakuje ani nepolyká.** Zrušení tasku
  během `fn` i během čekání ho ukončí hned a `should_retry` se na ni neptá.

```bash
uv run pytest tasks/03-retry-backoff            # tvoje řešení
uv run pytest tasks/03-retry-backoff/solution   # referenční
```

## Co interviewer sleduje

- Proč jitter (thundering herd — všichni klienti se vrátí ve stejnou ms).
- Ne všechno se má opakovat: 4xx / validační chyby ne, 5xx / timeout / `ConnectionError` ano;
  a opakovat jde bezpečně jen **idempotentní** operace (most k idempotency keys, úloha 05).
- `except Exception`, nikdy holé `except:` ani `except BaseException`. `CancelledError`
  dědí z `BaseException` právě proto, aby ji `except Exception` nechytil.
- Deadline na celek dává volající: `async with asyncio.timeout(5): await retry(...)`
  (≈ `context.WithTimeout`). Funguje jen proto, že `retry` zrušení propustí.
- Čas a náhoda jsou parametry → test nečeká a ví přesně, o kolik sekund se žádalo
  (v TS `jest.useFakeTimers()`, v Go `clock` interface).
- Bonus: `Retry-After` od serveru má přednost před vlastním backoffem; v produkci
  knihovna `tenacity`.

<details>
<summary>Hint 1 — smyčka</summary>

```python
attempt = 1
while True:
    try:
        return await fn(attempt)
    except Exception as exc:
        if attempt > retries or ...:
            raise
    await sleep(backoff_delay(attempt - 1, ...))
    attempt += 1
```

`return await` uvnitř `try`: bez `await` bys vrátil nerozběhnutou korutinu a
`except` by nikdy nic nechytil. Holé `raise` vyhodí tu samou výjimku i s tracebackem.
</details>

<details>
<summary>Hint 2 — zrušení</summary>

Nepíšeš pro něj žádný kód. `task.cancel()` vhodí `CancelledError` do místa, kde
task zrovna čeká — do `await fn(...)`, nebo do `await sleep(...)`. `except Exception`
ji nechytí, tak vyletí ven. Rozbiješ to jen holým `except:` nebo `except BaseException`.
</details>

<details>
<summary>Hint 3 — obří n</summary>

🧨 `2**5000` je v Pythonu v pořádku (int nemá strop), ale `0.1 * 2**5000` hodí
`OverflowError: int too large to convert to float`. Chyť ji a vrať strop
(`cap`), nebo exponent omez předem. V Go je stejná past tichá: `base << n` přeteče.
</details>
