import asyncio

import pytest

from drill import map_with_concurrency


class Tracker:
    """Počítá souběžně běžící volání fn — čas neměříme, počítáme."""

    def __init__(self) -> None:
        self.in_flight = 0
        self.max_in_flight = 0
        self.started: list[int] = []

    async def fn(self, x: int) -> int:
        self.started.append(x)
        self.in_flight += 1
        self.max_in_flight = max(self.max_in_flight, self.in_flight)
        try:
            await asyncio.sleep(0.002 + (x * 7 % 4) * 0.002)  # různě dlouhé úlohy
            return x * 10
        finally:
            self.in_flight -= 1


async def test_never_exceeds_limit_and_really_uses_it() -> None:
    t = Tracker()
    await map_with_concurrency(list(range(20)), 3, t.fn)
    assert t.max_in_flight == 3, "víc = chybí limit (holý gather); míň = běží to sekvenčně"


async def test_keeps_input_order() -> None:
    t = Tracker()
    items = list(range(12))
    assert await map_with_concurrency(items, 4, t.fn) == [x * 10 for x in items]


async def test_processes_every_item_exactly_once() -> None:
    t = Tracker()
    await map_with_concurrency([5, 6, 7, 8, 9], 2, t.fn)
    assert sorted(t.started) == [5, 6, 7, 8, 9]


async def test_limit_larger_than_number_of_items() -> None:
    t = Tracker()
    assert await map_with_concurrency([1, 2], 10, t.fn) == [10, 20]
    assert t.max_in_flight == 2


async def test_empty_input() -> None:
    t = Tracker()
    assert await map_with_concurrency([], 3, t.fn) == []


async def test_not_batching_free_slot_is_refilled_immediately() -> None:
    # Položka 0 drží jeden slot, dokud ji neuvolní POSLEDNÍ položka.
    #   pool:   ostatní protečou druhým slotem, poslední uvolní nultou → hotovo
    #   dávky:  [0, 1] musí doběhnout, než začne [2, 3] → nultou nikdo neuvolní
    release = asyncio.Event()

    async def fn(x: int) -> int:
        if x == 0:
            await release.wait()
        elif x == 5:
            release.set()
        else:
            await asyncio.sleep(0.001)
        return x

    try:
        async with asyncio.timeout(1):
            result = await map_with_concurrency(list(range(6)), 2, fn)
    except TimeoutError:
        pytest.fail("zaseklo se to: zpracováváš po dávkách, ne poolem")
    assert result == [0, 1, 2, 3, 4, 5]


async def test_does_not_mutate_input_and_accepts_tuple() -> None:
    t = Tracker()
    items = [3, 1, 2]
    await map_with_concurrency(items, 2, t.fn)
    assert items == [3, 1, 2]
    assert await map_with_concurrency((1, 2, 3), 2, t.fn) == [10, 20, 30]


async def test_error_in_fn_propagates() -> None:
    async def fn(x: int) -> int:
        await asyncio.sleep(0.001)
        if x == 3:
            raise ValueError("bad 3")
        return x

    with pytest.raises(ValueError, match="bad 3"):
        await map_with_concurrency([1, 2, 3, 4], 2, fn)
