import asyncio

import pytest

from drill import fetch_parallel, fetch_sequential


class FakeApi:
    """Injektovaný fetch. Počítá, kolik volání běží zároveň — čas neměříme."""

    def __init__(self, fail_on: int | None = None) -> None:
        self.fail_on = fail_on
        self.called: list[int] = []
        self.in_flight = 0
        self.max_in_flight = 0

    async def fetch(self, user_id: int) -> str:
        self.called.append(user_id)
        self.in_flight += 1
        self.max_in_flight = max(self.max_in_flight, self.in_flight)
        try:
            await asyncio.sleep(0.005 * (4 - user_id))  # id 3 doběhne první, id 1 poslední
            if user_id == self.fail_on:
                raise ValueError(f"boom {user_id}")
            return f"user-{user_id}"
        finally:
            self.in_flight -= 1


async def test_sequential_keeps_order_and_runs_one_at_a_time() -> None:
    api = FakeApi()
    assert await fetch_sequential([1, 2, 3], api.fetch) == ["user-1", "user-2", "user-3"]
    assert api.max_in_flight == 1, "sekvenčně = další fetch startuje až po doběhnutí předchozího"


async def test_parallel_keeps_input_order_even_when_last_finishes_first() -> None:
    api = FakeApi()
    assert await fetch_parallel([1, 2, 3], api.fetch) == ["user-1", "user-2", "user-3"]


async def test_parallel_runs_everything_at_once() -> None:
    api = FakeApi()
    await fetch_parallel([1, 2, 3], api.fetch)
    assert api.max_in_flight == 3, "await ve smyčce / v list comprehension je pořád sekvenční"


async def test_parallel_first_error_raises() -> None:
    api = FakeApi(fail_on=2)
    with pytest.raises(ValueError, match="boom 2"):
        await fetch_parallel([1, 2, 3], api.fetch)
    assert api.called == [1, 2, 3]  # všechny už byly rozběhnuté


async def test_sequential_stops_calling_after_error() -> None:
    api = FakeApi(fail_on=2)
    with pytest.raises(ValueError, match="boom 2"):
        await fetch_sequential([1, 2, 3], api.fetch)
    assert api.called == [1, 2]


async def test_empty_input() -> None:
    api = FakeApi()
    assert await fetch_sequential([], api.fetch) == []
    assert await fetch_parallel([], api.fetch) == []
    assert api.called == []


async def test_accepts_any_sequence_not_just_list() -> None:
    api = FakeApi()
    assert await fetch_parallel((3, 1), api.fetch) == ["user-3", "user-1"]
    assert await fetch_sequential(range(1, 3), api.fetch) == ["user-1", "user-2"]
