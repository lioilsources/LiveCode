"""Exercise F3 — viz README.md v tomto adresáři."""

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
    raise NotImplementedError("TODO")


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
    raise NotImplementedError("TODO")
