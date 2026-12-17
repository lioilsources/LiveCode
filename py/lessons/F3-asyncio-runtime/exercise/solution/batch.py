"""Exercise F3 — vzorové řešení. Zadání je v ../README.md."""

import asyncio
import random
from collections.abc import Awaitable, Callable, Sequence
from dataclasses import dataclass, field

# Injektovatelné závislosti: v testech se nečeká a jitter je deterministický.
type Sleep = Callable[[float], Awaitable[None]]  # jako asyncio.sleep — SEKUNDY, ne ms
type Rand = Callable[[], float]  # jako random.random — číslo z [0, 1)


def always_retry(error: Exception) -> bool:
    return True


async def retry[T](
    fn: Callable[[int], Awaitable[T]],  # dostane číslo pokusu: 0, 1, 2, …
    *,
    retries: int = 3,  # počet opakování NAVÍC k prvnímu pokusu
    base: float = 0.1,
    max_delay: float = 5.0,
    should_retry: Callable[[Exception], bool] = always_retry,
    sleep: Sleep = asyncio.sleep,
    rand: Rand = random.random,
) -> T:
    attempt = 0
    while True:
        try:
            return await fn(attempt)
        except Exception as e:
            # `except Exception` nechytí CancelledError (je to BaseException):
            # zrušení se neretryuje, letí rovnou ven.
            if attempt >= retries or not should_retry(e):
                raise
        # Čekání je mimo try a je to obyčejný await → zrušení ho přeruší samo.
        await sleep(rand() * min(max_delay, base * 2**attempt))  # full jitter
        attempt += 1


@dataclass
class BatchResult[T, R]:
    ok: list[tuple[T, R]] = field(default_factory=list)  # (item, value) v pořadí vstupu
    failed: list[tuple[T, Exception]] = field(default_factory=list)  # (item, error) v pořadí vstupu


async def process_batch[T, R](
    items: Sequence[T],
    worker: Callable[[T], Awaitable[R]],
    *,
    concurrency: int,
    retries: int = 0,
    base: float = 0.1,
    sleep: Sleep = asyncio.sleep,
    rand: Rand = random.random,
) -> BatchResult[T, R]:
    sem = asyncio.Semaphore(concurrency)
    # Zápis přes index: pořadí vstupu se zachová, ať položky doběhnou jakkoli.
    # (Dict místo `[None] * n`, protože None může být platný výsledek workera.)
    values: dict[int, R] = {}
    errors: dict[int, Exception] = {}

    async def one(i: int, item: T) -> None:
        async with sem:  # nejvýš `concurrency` tasků uvnitř
            try:
                values[i] = await retry(
                    lambda _attempt: worker(item),
                    retries=retries,
                    base=base,
                    sleep=sleep,
                    rand=rand,
                )
            except Exception as e:  # položka selhala → sesbírat; CancelledError letí dál
                errors[i] = e

    # TaskGroup: když někdo zruší nás, zruší všechny rozběhnuté položky a počká na ně.
    # (`one` nikdy nevyhodí Exception, takže ExceptionGroup tady nevznikne.)
    async with asyncio.TaskGroup() as tg:
        for i, item in enumerate(items):
            tg.create_task(one(i, item))

    return BatchResult(
        ok=[(items[i], values[i]) for i in sorted(values)],
        failed=[(items[i], errors[i]) for i in sorted(errors)],
    )
