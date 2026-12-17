"""Task 03 — retry s exponential backoff, full jitter a zrušením. Vzorové řešení."""

import asyncio
import random
from collections.abc import Awaitable, Callable


def backoff_delay(n: int, base: float, cap: float, rand: Callable[[], float]) -> float:
    """Full jitter: rand() * min(cap, base * 2**n). `n` = 0 pro první čekání, sekundy."""
    try:
        ceiling = min(cap, base * 2**n)
    except OverflowError:
        # `2**n` je int libovolné velikosti, ale `float * 2**1024` už do floatu nejde.
        # (V Go `base << n` přeteče potichu na záporné číslo nebo nulu a smyčka se
        # roztočí bez čekání.)
        ceiling = cap
    return rand() * ceiling


async def retry[T](
    fn: Callable[[int], Awaitable[T]],
    *,
    retries: int,
    base_delay: float,
    max_delay: float,
    should_retry: Callable[[Exception, int], bool] | None = None,
    sleep: Callable[[float], Awaitable[None]] = asyncio.sleep,
    rand: Callable[[], float] = random.random,
) -> T:
    """Volá `fn(attempt)` (attempt od 1), dokud neuspěje; nejvýš `retries + 1` pokusů.

    `retries` je počet opakování PO prvním pokusu. `should_retry(exc, attempt)`
    rozhoduje, jestli se po téhle chybě opakuje (default: vždy). `sleep` a `rand`
    jsou injektované kvůli testům: `rand` vrací [0, 1), `sleep` bere sekundy.
    """
    attempt = 1
    while True:
        try:
            return await fn(attempt)
        except Exception as exc:
            # `except Exception` je celé řešení zrušení: CancelledError dědí
            # z BaseException, takže tudy projde bez povšimnutí a task skončí hned.
            if attempt > retries:
                raise  # poslední chyba, tak jak přišla
            if should_retry is not None and not should_retry(exc, attempt):
                raise
        # Čekání je mimo `except`: zrušení během něj vyletí rovnou ven
        # (≈ select { case <-time.After(d): case <-ctx.Done(): }, jen zadarmo).
        await sleep(backoff_delay(attempt - 1, base_delay, max_delay, rand))
        attempt += 1
