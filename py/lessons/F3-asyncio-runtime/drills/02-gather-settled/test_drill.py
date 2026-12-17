import asyncio

from drill import gather_settled


async def ok(value: int, delay: float = 0.005) -> int:
    await asyncio.sleep(delay)
    return value


async def fail(msg: str, delay: float = 0.005) -> int:
    await asyncio.sleep(delay)
    raise ValueError(msg)


async def test_splits_values_and_errors_keeping_input_order() -> None:
    values, errors = await gather_settled([ok(1, 0.02), fail("a"), ok(2), fail("b", 0.015), ok(3, 0.001)])
    assert values == [1, 2, 3]
    assert errors == ["ValueError: a", "ValueError: b"]


async def test_does_not_fail_fast() -> None:
    # rychlá chyba nesmí zahodit pomalý úspěch (holý gather by tady vyhodil ValueError)
    values, errors = await gather_settled([fail("fast", 0.001), ok(7, 0.02)])
    assert values == [7]
    assert errors == ["ValueError: fast"]


async def test_never_raises_even_when_everything_fails() -> None:
    assert await gather_settled([fail("x"), fail("y")]) == ([], ["ValueError: x", "ValueError: y"])


async def test_error_message_carries_exception_type() -> None:
    async def not_found() -> int:
        raise LookupError("no such user")

    async def crash() -> int:
        raise ZeroDivisionError("division by zero")

    _, errors = await gather_settled([not_found(), crash()])
    assert errors == ["LookupError: no such user", "ZeroDivisionError: division by zero"]


async def test_runs_everything_concurrently() -> None:
    in_flight = 0
    max_in_flight = 0

    async def tracked(value: int) -> int:
        nonlocal in_flight, max_in_flight
        in_flight += 1
        max_in_flight = max(max_in_flight, in_flight)
        await asyncio.sleep(0.005)
        in_flight -= 1
        if value == 2:
            raise ValueError("two")
        return value

    assert await gather_settled([tracked(1), tracked(2), tracked(3)]) == ([1, 3], ["ValueError: two"])
    assert max_in_flight == 3, "try/except kolem await ve smyčce je sekvenční"


async def test_falsy_values_are_still_values() -> None:
    values, errors = await gather_settled([ok(0), ok(1)])
    assert values == [0, 1]
    assert errors == []


async def test_accepts_any_iterable() -> None:
    assert await gather_settled(ok(i) for i in range(3)) == ([0, 1, 2], [])


async def test_empty_input() -> None:
    assert await gather_settled([]) == ([], [])
