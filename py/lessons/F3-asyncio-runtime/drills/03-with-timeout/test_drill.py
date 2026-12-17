import asyncio

import pytest

from drill import OperationTimeout, with_timeout


async def value_after(delay: float, value: int) -> int:
    await asyncio.sleep(delay)
    return value


async def fail_after(delay: float, msg: str) -> int:
    await asyncio.sleep(delay)
    raise ValueError(msg)


def test_operation_timeout_is_an_exception_with_message_and_seconds() -> None:
    e = OperationTimeout(0.5)
    assert isinstance(e, Exception)
    assert str(e) == "timeout after 0.5s"
    assert e.seconds == 0.5


async def test_returns_value_when_op_is_fast_enough() -> None:
    assert await with_timeout(value_after(0.001, 42), 1) == 42


async def test_passes_through_the_original_error() -> None:
    # `except Exception: raise OperationTimeout` by z každé chyby udělalo timeout
    with pytest.raises(ValueError, match="orig"):
        await with_timeout(fail_after(0.001, "orig"), 1)


async def test_raises_operation_timeout_chained_from_timeout_error() -> None:
    with pytest.raises(OperationTimeout) as excinfo:
        await with_timeout(value_after(1, 0), 0.01)
    assert excinfo.value.seconds == 0.01
    assert isinstance(excinfo.value.__cause__, TimeoutError), "raise OperationTimeout(...) from e"


async def test_inner_work_is_really_cancelled() -> None:
    events: list[str] = []

    async def op() -> str:
        events.append("start")
        try:
            await asyncio.sleep(1)
            events.append("finished")
            return "late"
        except asyncio.CancelledError:
            events.append("cancelled")  # zrušení přiletí jako výjimka v místě await
            raise
        finally:
            events.append("cleanup")

    loop = asyncio.get_running_loop()
    start = loop.time()
    with pytest.raises(OperationTimeout):
        await with_timeout(op(), 0.01)
    # už ve chvíli, kdy OperationTimeout vyletí, musí být `op` zrušená a uklizená
    # (asyncio.wait(..., timeout=) nebo shield by ji nechaly běžet dál)
    assert events == ["start", "cancelled", "cleanup"]
    assert loop.time() - start < 0.5, "na timeout se nečeká do konce operace"


async def test_cancel_from_outside_is_not_a_timeout() -> None:
    task = asyncio.create_task(with_timeout(value_after(1, 0), 5))
    await asyncio.sleep(0.01)
    task.cancel()
    # `except BaseException` / holé `except:` by zrušení přebarvilo na OperationTimeout
    with pytest.raises(asyncio.CancelledError):
        await task
