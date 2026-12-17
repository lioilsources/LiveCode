import asyncio

import pytest

from batch import BatchResult, process_batch, retry

GUARD = 1.0  # s — špatné řešení se typicky zasekne; ať test spadne, ne visí


class FakeSleep:
    """Injektovaný sleep: zapíše si, na jak dlouho měl spát, a nespí."""

    def __init__(self) -> None:
        self.delays: list[float] = []

    async def __call__(self, delay: float) -> None:
        self.delays.append(delay)
        await asyncio.sleep(0)  # pořád skutečný bod přepnutí (a zrušení), jen bez čekání


async def always_fails(attempt: int) -> str:
    raise ConnectionError(f"fail {attempt}")


# ---------------------------------------------------------------- retry


async def test_retry_returns_first_success_and_passes_attempt_number() -> None:
    attempts: list[int] = []

    async def fn(attempt: int) -> str:
        attempts.append(attempt)
        if attempt < 2:
            raise ConnectionError(f"fail {attempt}")
        return "ok"

    assert await retry(fn, retries=3, sleep=FakeSleep()) == "ok"
    assert attempts == [0, 1, 2]


async def test_retry_raises_the_last_error_after_one_plus_retries_attempts() -> None:
    attempts: list[int] = []

    async def fn(attempt: int) -> str:
        attempts.append(attempt)
        raise ConnectionError(f"fail {attempt}")

    with pytest.raises(ConnectionError, match="fail 2"):
        await retry(fn, retries=2, sleep=FakeSleep())
    assert attempts == [0, 1, 2]


async def test_retry_default_is_three_retries() -> None:
    sleep = FakeSleep()
    with pytest.raises(ConnectionError, match="fail 3"):
        await retry(always_fails, sleep=sleep)
    assert len(sleep.delays) == 3  # 4 pokusy, mezi nimi 3 čekání — po posledním se už nespí


async def test_retry_should_retry_false_raises_immediately_without_sleeping() -> None:
    calls = 0

    async def fn(attempt: int) -> str:
        nonlocal calls
        calls += 1
        raise ValueError("400 bad request")

    sleep = FakeSleep()
    with pytest.raises(ValueError, match="400"):
        await retry(fn, retries=5, should_retry=lambda e: False, sleep=sleep)
    assert calls == 1
    assert sleep.delays == []


async def test_retry_should_retry_decides_per_error() -> None:
    attempts: list[int] = []

    async def fn(attempt: int) -> str:
        attempts.append(attempt)
        if attempt == 0:
            raise ConnectionError("connection reset")  # retryable
        raise ValueError("404 not found")  # tohle opakovat nemá smysl

    with pytest.raises(ValueError, match="404"):
        await retry(fn, retries=5, should_retry=lambda e: isinstance(e, ConnectionError), sleep=FakeSleep())
    assert attempts == [0, 1]


async def test_retry_exponential_backoff_with_full_jitter_capped_by_max_delay() -> None:
    sleep = FakeSleep()
    with pytest.raises(ConnectionError):
        await retry(always_fails, retries=4, base=0.1, max_delay=0.3, sleep=sleep, rand=lambda: 1.0)
    # jitter na maximu → čekání 0.1, 0.2, pak dvakrát strop 0.3
    assert sleep.delays == pytest.approx([0.1, 0.2, 0.3, 0.3])


async def test_retry_jitter_scales_the_delay() -> None:
    half = FakeSleep()
    with pytest.raises(ConnectionError):
        await retry(always_fails, retries=3, base=0.1, sleep=half, rand=lambda: 0.5)
    assert half.delays == pytest.approx([0.05, 0.1, 0.2])

    zero = FakeSleep()
    with pytest.raises(ConnectionError):
        await retry(always_fails, retries=3, base=0.1, sleep=zero, rand=lambda: 0.0)
    assert zero.delays == [0.0, 0.0, 0.0]


async def test_retry_does_not_retry_cancellation() -> None:
    # CancelledError je BaseException: `except Exception` ho pustí ven,
    # holé `except:` by zrušený pokus klidně zopakovalo.
    calls = 0

    async def fn(attempt: int) -> str:
        nonlocal calls
        calls += 1
        raise asyncio.CancelledError

    sleep = FakeSleep()
    with pytest.raises(asyncio.CancelledError):
        await retry(fn, retries=3, sleep=sleep)
    assert calls == 1
    assert sleep.delays == []


async def test_retry_cancel_during_backoff_stops_immediately() -> None:
    gate = asyncio.Event()  # nikdy se neotevře: backoff „trvá věčně"
    calls = 0

    async def fn(attempt: int) -> str:
        nonlocal calls
        calls += 1
        raise ConnectionError("flaky")

    async def endless_sleep(delay: float) -> None:
        await gate.wait()

    task = asyncio.create_task(retry(fn, retries=5, sleep=endless_sleep))
    await asyncio.sleep(0.01)
    task.cancel()
    with pytest.raises(asyncio.CancelledError):
        async with asyncio.timeout(GUARD):
            await task
    assert calls == 1  # po zrušení žádný další pokus


async def test_retry_works_with_the_real_sleep_and_random() -> None:
    async def fn(attempt: int) -> int:
        if attempt == 0:
            raise ConnectionError("once")
        return attempt

    assert await retry(fn, base=0.001) == 1


# ---------------------------------------------------------------- process_batch


async def test_batch_processes_everything_in_input_order() -> None:
    items = [3, 1, 2]

    async def worker(x: int) -> int:
        await asyncio.sleep(x * 0.005)  # 3 doběhne poslední, ve výsledku je první
        return x * 100

    result = await process_batch(items, worker, concurrency=3)
    assert result == BatchResult(ok=[(3, 300), (1, 100), (2, 200)], failed=[])
    assert items == [3, 1, 2], "vstup se nemění"


async def test_batch_respects_the_concurrency_limit_and_uses_it() -> None:
    in_flight = 0
    max_in_flight = 0

    async def worker(x: int) -> int:
        nonlocal in_flight, max_in_flight
        in_flight += 1
        max_in_flight = max(max_in_flight, in_flight)
        await asyncio.sleep(0.002 + (x % 3) * 0.002)
        in_flight -= 1
        return x

    await process_batch(list(range(15)), worker, concurrency=4)
    assert max_in_flight == 4, "víc = gather přes všechno; míň = sekvenčně"


async def test_batch_is_a_pool_not_batches() -> None:
    # Položka 0 drží jeden slot, dokud ji neuvolní POSLEDNÍ položka.
    # Pool to zvládne (zbytek proteče druhým slotem), dávky po dvou se zaseknou.
    release = asyncio.Event()

    async def worker(x: int) -> int:
        if x == 0:
            await release.wait()
        elif x == 5:
            release.set()
        else:
            await asyncio.sleep(0.001)
        return x

    try:
        async with asyncio.timeout(GUARD):
            result = await process_batch(list(range(6)), worker, concurrency=2)
    except TimeoutError:
        pytest.fail("zaseklo se to: zpracováváš po dávkách, ne poolem")
    assert [item for item, _ in result.ok] == [0, 1, 2, 3, 4, 5]


async def test_batch_item_failure_does_not_stop_the_others() -> None:
    async def worker(s: str) -> str:
        await asyncio.sleep(0.02 if s == "bad1" else 0.001)  # bad1 selže až PO bad2
        if s.startswith("bad"):
            raise ValueError(f"cannot {s}")
        return s.upper()

    result = await process_batch(("a", "bad1", "b", "bad2", "c"), worker, concurrency=2)
    assert result.ok == [("a", "A"), ("b", "B"), ("c", "C")]
    # v pořadí vstupu, ne v pořadí, v jakém chyby nastaly
    assert [item for item, _ in result.failed] == ["bad1", "bad2"]
    assert [str(error) for _, error in result.failed] == ["cannot bad1", "cannot bad2"]
    assert all(isinstance(error, ValueError) for _, error in result.failed)


async def test_batch_retries_each_item_through_the_injected_sleep() -> None:
    calls: dict[int, int] = {}
    sleep = FakeSleep()

    async def worker(x: int) -> int:
        calls[x] = calls.get(x, 0) + 1
        if x == 2 and calls[x] < 3:
            raise ConnectionError("flaky")
        return x

    result = await process_batch(
        [1, 2, 3], worker, concurrency=2, retries=2, base=0.05, sleep=sleep, rand=lambda: 1.0
    )
    assert result == BatchResult(ok=[(1, 1), (2, 2), (3, 3)], failed=[])
    assert calls == {1: 1, 2: 3, 3: 1}
    assert sleep.delays == pytest.approx([0.05, 0.1]), "sleep, rand a base musí dojít až do retry"


async def test_batch_does_not_retry_by_default() -> None:
    calls = 0

    async def worker(x: int) -> int:
        nonlocal calls
        calls += 1
        raise ConnectionError("down")

    result = await process_batch([1], worker, concurrency=1)
    assert calls == 1
    assert result.ok == []
    assert [item for item, _ in result.failed] == [1]


async def test_batch_falsy_results_are_still_results() -> None:
    async def worker(x: int) -> int | None:
        return None if x == 2 else 0

    result = await process_batch([1, 2], worker, concurrency=2)
    assert result.ok == [(1, 0), (2, None)]
    assert result.failed == []


async def test_batch_cancellation_propagates_and_nothing_starts_afterwards() -> None:
    started: list[int] = []
    finished: list[int] = []
    cancelled: list[int] = []
    batch: asyncio.Task[BatchResult[int, int]]

    async def worker(x: int) -> int:
        started.append(x)
        if x == 4:
            batch.cancel()  # „Ctrl-C" přesně ve chvíli, kdy startuje položka 4
        try:
            await asyncio.sleep(0.005)
        except asyncio.CancelledError:
            cancelled.append(x)  # zrušení přiletí jako výjimka v místě await
            raise
        finished.append(x)
        return x

    batch = asyncio.create_task(
        process_batch(list(range(20)), worker, concurrency=2, retries=2, sleep=FakeSleep())
    )
    # zrušení celé dávky není „položka selhala": nesbírá se, letí ven
    with pytest.raises(asyncio.CancelledError):
        async with asyncio.timeout(GUARD):
            await batch

    assert 4 in cancelled
    # každý rozběhnutý worker buď doběhl, nebo dostal CancelledError — a právě jednou
    # (retry, které chytá i CancelledError, by zrušenou položku pustilo znovu)
    assert sorted(cancelled) == sorted(set(started) - set(finished))
    assert len(started) <= 6, "po zrušení se nespouští další položky"
    snapshot = list(started)
    await asyncio.sleep(0.03)
    assert started == snapshot, "po zrušení už nic nestartuje"


async def test_batch_under_asyncio_timeout_cancels_running_workers() -> None:
    started: list[int] = []
    cancelled: list[int] = []

    async def worker(x: int) -> int:
        started.append(x)
        try:
            await asyncio.sleep(0.3)
        except asyncio.CancelledError:
            cancelled.append(x)
            raise
        return x

    # volající dá dávce deadline zvenku — process_batch k tomu nepotřebuje žádný parametr
    with pytest.raises(TimeoutError):
        async with asyncio.timeout(0.02):
            await process_batch(list(range(10)), worker, concurrency=2)
    assert started == [0, 1]
    assert sorted(cancelled) == [0, 1]


async def test_batch_empty_input() -> None:
    async def worker(x: int) -> int:
        return x

    assert await process_batch([], worker, concurrency=3) == BatchResult(ok=[], failed=[])
