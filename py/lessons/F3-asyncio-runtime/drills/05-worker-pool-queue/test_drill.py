import asyncio

import pytest

from drill import run_workers

GUARD = 1.0  # s — špatné řešení se typicky zasekne; ať test spadne, ne visí


def filled(*items: int) -> asyncio.Queue[int]:
    queue: asyncio.Queue[int] = asyncio.Queue()
    for item in items:
        queue.put_nowait(item)
    return queue


def unfinished_tasks(before: set[asyncio.Task[object]]) -> list[asyncio.Task[object]]:
    return [t for t in asyncio.all_tasks() - before if not t.done()]


async def test_processes_everything_in_the_queue() -> None:
    queue = filled(*range(10))
    seen: list[int] = []

    async def handler(x: int) -> None:
        await asyncio.sleep(0.001)
        seen.append(x)

    async with asyncio.timeout(GUARD):
        errors = await run_workers(queue, 3, handler)
    assert sorted(seen) == list(range(10))
    assert errors == []
    assert queue.empty()


async def test_runs_exactly_n_workers_at_once() -> None:
    queue = filled(*range(12))
    in_flight = 0
    max_in_flight = 0

    async def handler(x: int) -> None:
        nonlocal in_flight, max_in_flight
        in_flight += 1
        max_in_flight = max(max_in_flight, in_flight)
        await asyncio.sleep(0.002)
        in_flight -= 1

    async with asyncio.timeout(GUARD):
        await run_workers(queue, 4, handler)
    assert max_in_flight == 4


async def test_work_added_by_the_handler_is_processed_too() -> None:
    # crawler: stránka hloubky d přidá dvě stránky hloubky d-1 → 1 + 2 + 4 + 8 = 15 položek
    queue = filled(3)
    seen: list[int] = []
    in_flight = 0
    max_in_flight = 0

    async def handler(depth: int) -> None:
        nonlocal in_flight, max_in_flight
        in_flight += 1
        max_in_flight = max(max_in_flight, in_flight)
        await asyncio.sleep(0.001)
        seen.append(depth)
        if depth > 0:
            queue.put_nowait(depth - 1)
            queue.put_nowait(depth - 1)
        in_flight -= 1

    async with asyncio.timeout(GUARD):
        await run_workers(queue, 3, handler)
    assert sorted(seen) == [0] * 8 + [1] * 4 + [2] * 2 + [3]
    # worker, který skončí, jakmile je fronta chvíli prázdná (`while not queue.empty()`),
    # se k později přidané práci nevrátí — proto `await queue.get()` + `queue.join()`
    assert max_in_flight == 3


async def test_handler_error_is_collected_and_worker_keeps_going() -> None:
    queue = filled(*range(6))
    handled: list[int] = []

    async def handler(x: int) -> None:
        await asyncio.sleep(0.001)
        handled.append(x)
        if x % 2:
            raise ValueError(f"bad {x}")

    # 3 chyby, jen 2 workeři: kdyby chyba workera zabila, join() by nikdy neskončil
    async with asyncio.timeout(GUARD):
        errors = await run_workers(queue, 2, handler)
    assert sorted(handled) == [0, 1, 2, 3, 4, 5]
    assert sorted(str(e) for e in errors) == ["bad 1", "bad 3", "bad 5"]
    assert all(isinstance(e, ValueError) for e in errors)


async def test_clean_shutdown_leaves_no_task_behind() -> None:
    before = asyncio.all_tasks()
    queue = filled(*range(5))

    async def handler(x: int) -> None:
        await asyncio.sleep(0.001)

    async with asyncio.timeout(GUARD):
        await run_workers(queue, 4, handler)
    # workeři visí na queue.get(): nestačí je zrušit, musíš na ně i počkat
    assert unfinished_tasks(before) == []


async def test_cancelling_run_workers_cancels_the_workers() -> None:
    before = asyncio.all_tasks()
    queue = filled(1, 2)
    gate = asyncio.Event()  # nikdy se neotevře: handler visí, dokud ho někdo nezruší
    started: list[int] = []
    cancelled: list[int] = []

    async def handler(x: int) -> None:
        started.append(x)
        try:
            await gate.wait()
        except asyncio.CancelledError:
            cancelled.append(x)
            raise

    task = asyncio.create_task(run_workers(queue, 2, handler))
    await asyncio.sleep(0.01)
    assert sorted(started) == [1, 2]

    task.cancel()
    # holé `except:` ve workerovi by CancelledError spolklo → worker jede dál a tohle se zasekne
    with pytest.raises(asyncio.CancelledError):
        async with asyncio.timeout(GUARD):
            await task
    assert sorted(cancelled) == [1, 2]
    assert unfinished_tasks(before) == []
