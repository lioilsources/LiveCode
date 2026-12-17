import asyncio
from collections.abc import Callable, Iterator
from contextlib import contextmanager
from typing import Self

import pytest

from task import map_with_concurrency


class Tracker:
    """Sleduje, kolik volání běží zároveň a jak které skončilo."""

    def __init__(self) -> None:
        self.active = 0
        self.max_active = 0
        self.started: list[int] = []
        self.finished: list[int] = []
        self.cancelled: list[int] = []

    @contextmanager
    def track(self, index: int) -> Iterator[None]:
        self.started.append(index)
        self.active += 1
        self.max_active = max(self.max_active, self.active)
        try:
            yield
            self.finished.append(index)
        except asyncio.CancelledError:
            self.cancelled.append(index)
            raise
        finally:
            self.active -= 1


async def until(predicate: Callable[[], bool]) -> None:
    """Pouští event loop, dokud podmínka neplatí. Nespí; po 1 s to vzdá."""
    async with asyncio.timeout(1):
        while not predicate():  # noqa: ASYNC110 - jen předává řízení, nic nečeká
            await asyncio.sleep(0)


async def hang() -> None:
    """Visí, dokud task někdo nezruší."""
    await asyncio.Event().wait()


# --- pořadí a limit -----------------------------------------------------------


async def test_results_follow_input_order_not_completion_order() -> None:
    finished: list[int] = []
    delays_ms = [30, 5, 20, 1, 10]

    async def fn(ms: int) -> str:
        await asyncio.sleep(ms / 1000)
        finished.append(ms)
        return f"{ms} ms"

    out = await map_with_concurrency(delays_ms, 2, fn)

    assert out == ["30 ms", "5 ms", "20 ms", "1 ms", "10 ms"]
    assert finished[0] == 5, "test sám: volání mají dobíhat v jiném pořadí, než přišla"


async def test_never_exceeds_the_limit_but_actually_uses_it() -> None:
    t = Tracker()
    items = list(range(12))

    async def fn(i: int) -> int:
        with t.track(i):
            await asyncio.sleep(0.005 + (i % 3) * 0.005)  # různě dlouhé úlohy
            return i * 2

    out = await map_with_concurrency(items, 3, fn)

    assert out == [i * 2 for i in items]
    assert t.max_active == 3
    assert sorted(t.started) == items, "každá položka právě jednou"


async def test_limit_above_input_size_runs_everything_at_once() -> None:
    t = Tracker()

    async def fn(i: int) -> int:
        with t.track(i):
            await asyncio.sleep(0.005)
            return i

    assert await map_with_concurrency([0, 1, 2], 10, fn) == [0, 1, 2]
    assert t.max_active == 3


async def test_limit_one_is_strictly_sequential() -> None:
    t = Tracker()

    async def fn(i: int) -> int:
        with t.track(i):
            await asyncio.sleep(0.002)
            return i

    await map_with_concurrency([0, 1, 2, 3], 1, fn)

    assert t.max_active == 1
    assert t.started == [0, 1, 2, 3]


async def test_is_a_pool_not_batches_of_limit() -> None:
    # Položka 0 visí, dokud se nerozběhne POSLEDNÍ položka.
    # Pool: druhé místo mezitím odbaví 1..5, poslední uvolní nultou → hotovo.
    # Dávky po dvou: dávka [0, 1] čeká na nultou, na poslední nikdy nedojde → deadlock.
    last = 5
    release = asyncio.Event()

    async def fn(i: int) -> int:
        if i == 0:
            await release.wait()
        elif i == last:
            release.set()
        else:
            await asyncio.sleep(0)
        return i * 10

    try:
        async with asyncio.timeout(1):
            out = await map_with_concurrency(list(range(last + 1)), 2, fn)
    except TimeoutError:
        pytest.fail("dávkování: po doběhnutí jednoho volání má hned startovat další, ne až celá dávka")

    assert out == [0, 10, 20, 30, 40, 50]


async def test_accepts_any_sequence_and_handles_10k_items() -> None:
    async def inc(x: int) -> int:
        return x + 1

    out = await map_with_concurrency(range(10_000), 16, inc)

    assert len(out) == 10_000
    assert out[0] == 1 and out[-1] == 10_000


# --- hraniční vstupy ------------------------------------------------------------


async def test_empty_input_returns_empty_list_and_never_calls_fn() -> None:
    calls: list[int] = []

    async def fn(x: int) -> int:
        calls.append(x)
        return x

    assert await map_with_concurrency([], 4, fn) == []
    assert calls == []


@pytest.mark.parametrize("limit", [0, -1])
async def test_limit_below_one_raises_value_error(limit: int) -> None:
    calls: list[int] = []

    async def fn(x: int) -> int:
        calls.append(x)
        return x

    with pytest.raises(ValueError):
        await map_with_concurrency([1, 2, 3], limit, fn)
    assert calls == [], "limit se kontroluje dřív, než se cokoli spustí"


# --- chyba ----------------------------------------------------------------------


class FailingRun:
    """Limit 2, osm položek: nultá visí, první po jednom `await` spadne."""

    def __init__(self) -> None:
        self.tracker = Tracker()
        self.boom = RuntimeError("boom at 1")
        self.raised: BaseException | None = None

    async def fn(self, i: int) -> int:
        with self.tracker.track(i):
            if i == 0:
                await hang()
            await asyncio.sleep(0)
            if i == 1:
                raise self.boom
            return i

    async def run(self) -> Self:
        try:
            async with asyncio.timeout(1):  # řešení, které čeká na visící nultou, by se nevrátilo
                await map_with_concurrency(list(range(8)), 2, self.fn)
        except BaseException as exc:  # test chce vidět, CO přesně vyletělo
            self.raised = exc
        return self


async def test_first_error_reaches_the_caller_as_itself() -> None:
    run = await FailingRun().run()

    # TaskGroup balí chyby do ExceptionGroup. Volající má dostat tu původní.
    assert run.raised is run.boom, f"čekal jsem původní výjimku, přišlo {run.raised!r}"


async def test_first_error_cancels_calls_in_flight_and_waits_for_them() -> None:
    run = await FailingRun().run()

    # Nultá položka by sama nikdy nedoběhla. Kdo ji nezruší, nechá ji viset na pozadí
    # (gather) nebo se nikdy nevrátí.
    assert run.tracker.active == 0, "po návratu z map_with_concurrency nesmí běžet žádné fn"
    assert 0 in run.tracker.cancelled, "rozběhnuté volání má dostat CancelledError"


async def test_after_the_first_error_no_other_item_completes() -> None:
    run = await FailingRun().run()
    assert 1 in run.tracker.started, "položka 1 se má rozběhnout a spadnout"
    assert run.tracker.finished == []

    await asyncio.sleep(0.02)  # dej šanci tomu, co případně zůstalo běžet na pozadí

    assert run.tracker.finished == [], "položky z fronty se po chybě už nemají zpracovat"
    assert run.tracker.active == 0


async def test_fn_that_raises_before_its_first_await() -> None:
    async def fn(x: int) -> int:
        raise TypeError(f"bad item {x}")

    with pytest.raises(TypeError, match="bad item"):
        await map_with_concurrency([1, 2], 2, fn)


# --- zrušení zvenku ---------------------------------------------------------------


async def test_cancelling_the_caller_cancels_calls_in_flight() -> None:
    t = Tracker()

    async def fn(i: int) -> int:
        with t.track(i):
            await hang()
            return i

    task = asyncio.create_task(map_with_concurrency(list(range(10)), 3, fn))
    await until(lambda: t.active == 3 or task.done())

    task.cancel()
    done, _pending = await asyncio.wait({task}, timeout=1)

    assert done, "zrušený task má skončit hned; CancelledError se nepolyká"
    assert task.cancelled()
    assert t.active == 0
    assert {0, 1, 2} <= set(t.cancelled)
    assert t.finished == []
