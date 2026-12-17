# Example 03 — concurrency limit: gather bez limitu vs Semaphore vs Queue + workeři
#              (≈ errgroup.SetLimit); race „check-then-act" přes await a singleflight
#
#   uv run python lessons/F3-asyncio-runtime/examples/03-concurrency-limit.py

import asyncio
import time
from collections.abc import Awaitable, Callable, Sequence

in_flight = 0
max_in_flight = 0


async def call_api(user_id: int) -> str:
    global in_flight, max_in_flight
    in_flight += 1  # žádný zámek: mezi čtením a zápisem není await
    max_in_flight = max(max_in_flight, in_flight)
    await asyncio.sleep(0.01 + (user_id % 3) * 0.01)  # různě dlouhé requesty
    in_flight -= 1
    return f"user-{user_id}"


# Tvar A: semafor kolem volání + gather (pořadí drží gather)
async def map_with_semaphore[T, R](
    items: Sequence[T], limit: int, fn: Callable[[T], Awaitable[R]]
) -> list[R]:
    sem = asyncio.Semaphore(limit)

    async def one(item: T) -> R:
        async with sem:  # dovnitř se vejde nejvýš `limit` tasků
            return await fn(item)

    return await asyncio.gather(*(one(item) for item in items))


# Tvar B: N workerů nad frontou (pořadí drží zápis přes index)
async def map_with_queue[T, R](items: Sequence[T], limit: int, fn: Callable[[T], Awaitable[R]]) -> list[R]:
    queue: asyncio.Queue[tuple[int, T]] = asyncio.Queue()
    for pair in enumerate(items):
        queue.put_nowait(pair)
    results: dict[int, R] = {}

    async def worker() -> None:
        while True:
            i, item = await queue.get()  # ≈ for job := range jobs
            try:
                results[i] = await fn(item)
            finally:
                queue.task_done()  # ≈ wg.Done()

    workers = [asyncio.create_task(worker()) for _ in range(limit)]
    try:
        await queue.join()  # ≈ wg.Wait()
    finally:
        for w in workers:
            w.cancel()  # workeři visí na queue.get() — bez cancel by tam viseli navždy
        await asyncio.gather(*workers, return_exceptions=True)
    return [results[i] for i in range(len(items))]


async def measure[R](label: str, run: Callable[[], Awaitable[list[R]]]) -> list[R]:
    global max_in_flight
    max_in_flight = 0
    start = time.perf_counter()
    res = await run()
    ms = (time.perf_counter() - start) * 1000
    print(f"{label:<28} max souběžně = {max_in_flight:>2}, {ms:.0f} ms")
    return res


async def main() -> None:
    ids = list(range(50))

    await measure("gather(*map):", lambda: asyncio.gather(*(call_api(i) for i in ids)))
    res = await measure("Semaphore(5) + gather:", lambda: map_with_semaphore(ids, 5, call_api))
    print(f"pořadí zachováno: {res[:4]} …")
    res = await measure("Queue + 5 workerů:", lambda: map_with_queue(ids, 5, call_api))
    print(f"pořadí zachováno: {res[:4]} …")

    # Logický race mezi awaity: check-then-act není atomický
    cache: dict[str, str] = {}
    loads = 0

    async def load(key: str) -> str:
        nonlocal loads
        loads += 1
        await asyncio.sleep(0.01)
        return f"v-{key}"

    async def get_naive(key: str) -> str:
        if key not in cache:  # check
            cache[key] = await load(key)  # 🧨 await mezi check a act
        return cache[key]

    await asyncio.gather(get_naive("x"), get_naive("x"), get_naive("x"))
    print(f"\nnaivní cache:    load zavolán {loads}× (race na hranici await)")

    # Fix 1: zámek — správně, ale drží se přes celé načítání (i pro jiné klíče)
    cache.clear()
    loads = 0
    lock = asyncio.Lock()

    async def get_locked(key: str) -> str:
        async with lock:
            if key not in cache:
                cache[key] = await load(key)
            return cache[key]

    await asyncio.gather(get_locked("x"), get_locked("x"), get_locked("x"))
    print(f"asyncio.Lock:    load zavolán {loads}×")

    # Fix 2: ukládej Task, ne hodnotu (≈ singleflight; v TS se ukládá Promise)
    task_cache: dict[str, asyncio.Task[str]] = {}
    loads = 0

    async def get_singleflight(key: str) -> str:
        task = task_cache.get(key)
        if task is None:  # mezi get a zápisem není await → atomické
            task = asyncio.create_task(load(key))
            task_cache[key] = task
        return await task  # Task jde awaitovat opakovaně (korutina ne)

    await asyncio.gather(get_singleflight("x"), get_singleflight("x"), get_singleflight("x"))
    print(f"cache s Taskem:  load zavolán {loads}×")


asyncio.run(main())

# Výstup (časy se mohou lišit o pár ms):
#
# gather(*map):                max souběžně = 50, 32 ms
# Semaphore(5) + gather:       max souběžně =  5, 224 ms
# pořadí zachováno: ['user-0', 'user-1', 'user-2', 'user-3'] …
# Queue + 5 workerů:           max souběžně =  5, 223 ms
# pořadí zachováno: ['user-0', 'user-1', 'user-2', 'user-3'] …
#
# naivní cache:    load zavolán 3× (race na hranici await)
# asyncio.Lock:    load zavolán 1×
# cache s Taskem:  load zavolán 1×
