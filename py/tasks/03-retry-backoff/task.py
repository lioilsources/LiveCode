"""Task 03 — retry s exponential backoff, full jitter a zrušením. Zadání: README.md."""

import asyncio
import random
from collections.abc import Awaitable, Callable


def backoff_delay(n: int, base: float, cap: float, rand: Callable[[], float]) -> float:
    """Full jitter: rand() * min(cap, base * 2**n). `n` = 0 pro první čekání, sekundy."""
    raise NotImplementedError("TODO")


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
    raise NotImplementedError("TODO")
