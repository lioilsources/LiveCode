import asyncio

import pytest

from drill import run_all


class Recorder:
    def __init__(self) -> None:
        self.events: list[str] = []
        self.in_flight = 0
        self.max_in_flight = 0

    async def work(self, name: str, seconds: float) -> str:
        self.events.append(f"start {name}")
        self.in_flight += 1
        self.max_in_flight = max(self.max_in_flight, self.in_flight)
        try:
            await asyncio.sleep(seconds)
            self.events.append(f"done {name}")
            return name
        except asyncio.CancelledError:
            await asyncio.sleep(0.005)  # úklid, který sám chvíli trvá (zavření spojení…)
            self.events.append(f"cancelled {name}")
            raise
        finally:
            self.in_flight -= 1


async def test_returns_results_in_input_order() -> None:
    r = Recorder()
    result = await run_all(
        [lambda: r.work("a", 0.015), lambda: r.work("b", 0.005), lambda: r.work("c", 0.01)]
    )
    assert result == ["a", "b", "c"]
    assert r.events[3:] == ["done b", "done c", "done a"]  # doběhly v jiném pořadí, než jsou ve výsledku


async def test_runs_everything_concurrently() -> None:
    r = Recorder()
    await run_all([lambda: r.work("a", 0.005), lambda: r.work("b", 0.005), lambda: r.work("c", 0.005)])
    assert r.max_in_flight == 3


async def test_original_exception_comes_out_not_an_exception_group() -> None:
    boom = ValueError("boom")

    async def failing() -> str:
        await asyncio.sleep(0.005)
        raise boom

    r = Recorder()
    with pytest.raises(ValueError) as excinfo:  # ExceptionGroup tudy neprojde
        await run_all([lambda: r.work("a", 1), failing])
    assert excinfo.value is boom


async def test_first_error_cancels_siblings_and_waits_for_their_cleanup() -> None:
    async def failing() -> str:
        await asyncio.sleep(0.005)
        raise ValueError("boom")

    r = Recorder()
    with pytest.raises(ValueError, match="boom"):
        await run_all([lambda: r.work("a", 1), failing, lambda: r.work("b", 1)])
    # Už teď, bez dalšího čekání:
    #   holý gather        → sourozenci běží dál, žádné "cancelled"
    #   cancel() bez await → úklid ještě nedoběhl, žádné "cancelled"
    assert r.events[:2] == ["start a", "start b"]
    assert sorted(r.events[2:]) == ["cancelled a", "cancelled b"]  # pořadí rušení TaskGroup nezaručuje


async def test_siblings_do_not_keep_running_after_the_error() -> None:
    async def failing() -> str:
        await asyncio.sleep(0.005)
        raise ValueError("boom")

    r = Recorder()
    with pytest.raises(ValueError):
        await run_all([lambda: r.work("a", 0.03), failing])
    await asyncio.sleep(0.06)
    assert "done a" not in r.events


async def test_empty_input() -> None:
    assert await run_all([]) == []
