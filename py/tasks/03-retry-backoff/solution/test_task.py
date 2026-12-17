import asyncio
from collections.abc import Callable

import pytest

from task import backoff_delay, retry


def half() -> float:
    """Náhoda napevno: polovina stropu."""
    return 0.5


class FakeSleep:
    """Místo čekání si zapíše, o kolik sekund bylo požádáno.

    `hang_on=k`: k-té volání „usne" a visí, dokud task někdo nezruší.
    """

    def __init__(self, hang_on: int | None = None) -> None:
        self.delays: list[float] = []
        self.hang_on = hang_on

    async def __call__(self, delay: float) -> None:
        self.delays.append(delay)
        if len(self.delays) == self.hang_on:
            await asyncio.Event().wait()


async def until(predicate: Callable[[], bool]) -> None:
    """Pouští event loop, dokud podmínka neplatí. Nespí; po 1 s to vzdá."""
    async with asyncio.timeout(1):
        while not predicate():  # noqa: ASYNC110 - jen předává řízení, nic nečeká
            await asyncio.sleep(0)


class Flaky:
    """`fn`, která spadne na prvních `failures` pokusech a pak vrátí "ok"."""

    def __init__(self, failures: int, error: type[Exception] = ConnectionError) -> None:
        self.failures = failures
        self.error = error
        self.attempts: list[int] = []
        self.raised: list[Exception] = []

    async def __call__(self, attempt: int) -> str:
        self.attempts.append(attempt)
        if len(self.attempts) <= self.failures:
            exc = self.error(f"fail {attempt}")
            self.raised.append(exc)
            raise exc
        return "ok"


# --- backoff_delay --------------------------------------------------------------


def test_backoff_grows_exponentially_and_is_capped() -> None:
    delays = [backoff_delay(n, 0.1, 1.0, half) for n in range(6)]

    assert delays == pytest.approx([0.05, 0.1, 0.2, 0.4, 0.5, 0.5])


def test_backoff_is_full_jitter() -> None:
    # Full jitter násobí CELÝ strop: náhoda 0 → nečeká se vůbec.
    # („base + náhoda" ani „půlka jistá, půlka náhodná" tudy neprojde.)
    assert backoff_delay(3, 0.1, 1.0, lambda: 0.0) == 0.0
    assert backoff_delay(3, 0.1, 1.0, lambda: 0.25) == pytest.approx(0.2)


def test_backoff_survives_a_huge_attempt_number() -> None:
    # Reconnect smyčka běžící týden: `0.1 * 2**5000` → OverflowError.
    assert backoff_delay(5000, 0.1, 30.0, half) == pytest.approx(15.0)


# --- retry: úspěch a vyčerpání ------------------------------------------------------


async def test_returns_the_first_success_without_sleeping() -> None:
    fn, sleep = Flaky(failures=0), FakeSleep()

    assert await retry(fn, retries=3, base_delay=0.1, max_delay=1.0, sleep=sleep) == "ok"
    assert fn.attempts == [1]
    assert sleep.delays == []


async def test_retries_with_backoff_until_it_succeeds() -> None:
    fn, sleep = Flaky(failures=2), FakeSleep()

    out = await retry(fn, retries=5, base_delay=0.1, max_delay=10.0, sleep=sleep, rand=half)

    assert out == "ok"
    assert fn.attempts == [1, 2, 3], "attempt se čísluje od 1"
    assert sleep.delays == pytest.approx([0.05, 0.1]), "první čekání má n = 0"


async def test_delays_are_capped_by_max_delay() -> None:
    fn, sleep = Flaky(failures=5), FakeSleep()

    await retry(fn, retries=5, base_delay=1.0, max_delay=4.0, sleep=sleep, rand=half)

    assert sleep.delays == pytest.approx([0.5, 1.0, 2.0, 2.0, 2.0])


async def test_gives_up_after_retries_plus_one_attempts_with_the_last_error() -> None:
    fn, sleep = Flaky(failures=99), FakeSleep()

    with pytest.raises(ConnectionError) as caught:
        await retry(fn, retries=2, base_delay=0.1, max_delay=1.0, sleep=sleep, rand=half)

    assert fn.attempts == [1, 2, 3]
    assert caught.value is fn.raised[-1], "vyhazuje se POSLEDNÍ chyba, ne první"
    assert len(sleep.delays) == 2, "po posledním pokusu se už nečeká"


async def test_zero_retries_means_exactly_one_attempt() -> None:
    fn, sleep = Flaky(failures=99), FakeSleep()

    with pytest.raises(ConnectionError, match="fail 1"):
        await retry(fn, retries=0, base_delay=0.1, max_delay=1.0, sleep=sleep)

    assert fn.attempts == [1]
    assert sleep.delays == []


async def test_defaults_work_without_injected_sleep_and_rand() -> None:
    fn = Flaky(failures=1)

    assert await retry(fn, retries=1, base_delay=0.001, max_delay=0.001) == "ok"
    assert fn.attempts == [1, 2]


# --- retry: should_retry --------------------------------------------------------------


async def test_should_retry_false_stops_immediately() -> None:
    fn, sleep = Flaky(failures=99, error=ValueError), FakeSleep()
    asked: list[tuple[Exception, int]] = []

    def should_retry(exc: Exception, attempt: int) -> bool:
        asked.append((exc, attempt))
        return not isinstance(exc, ValueError)

    with pytest.raises(ValueError, match="fail 1"):
        await retry(fn, retries=5, base_delay=0.1, max_delay=1.0, should_retry=should_retry, sleep=sleep)

    assert fn.attempts == [1]
    assert asked == [(fn.raised[0], 1)]
    assert sleep.delays == []


async def test_should_retry_is_asked_after_every_failure() -> None:
    sleep = FakeSleep()
    attempts: list[int] = []
    asked: list[int] = []

    async def fn(attempt: int) -> str:
        attempts.append(attempt)
        if attempt < 3:
            raise ConnectionError("transient")
        raise PermissionError("403")

    def should_retry(exc: Exception, attempt: int) -> bool:
        asked.append(attempt)
        return isinstance(exc, ConnectionError)

    with pytest.raises(PermissionError):
        await retry(fn, retries=9, base_delay=0.1, max_delay=1.0, should_retry=should_retry, sleep=sleep)

    assert attempts == [1, 2, 3]
    assert asked == [1, 2, 3]
    assert len(sleep.delays) == 2


# --- retry: zrušení ---------------------------------------------------------------------


async def test_cancelled_error_is_never_retried() -> None:
    sleep = FakeSleep()
    attempts: list[int] = []
    asked: list[int] = []

    async def fn(attempt: int) -> str:
        attempts.append(attempt)
        raise asyncio.CancelledError

    def should_retry(exc: Exception, attempt: int) -> bool:
        asked.append(attempt)
        return True

    with pytest.raises(asyncio.CancelledError):
        await retry(fn, retries=5, base_delay=0.1, max_delay=1.0, should_retry=should_retry, sleep=sleep)

    # `except BaseException` nebo holé `except:` by tady napočítalo šest pokusů.
    assert attempts == [1]
    assert asked == [], "na CancelledError se should_retry neptá"
    assert sleep.delays == []


async def test_cancel_while_fn_runs_ends_the_task_promptly() -> None:
    sleep = FakeSleep()
    attempts: list[int] = []

    async def fn(attempt: int) -> str:
        attempts.append(attempt)
        if attempt == 1:
            await asyncio.Event().wait()  # visí, dokud task někdo nezruší
        return "second attempt"  # sem se správné řešení nedostane

    task = asyncio.create_task(retry(fn, retries=3, base_delay=0.1, max_delay=1.0, sleep=sleep))
    await until(lambda: attempts == [1] or task.done())

    task.cancel()
    done, _pending = await asyncio.wait({task}, timeout=1)

    assert done
    assert task.cancelled(), "zrušení se nesmí změnit v další pokus ani v jinou chybu"
    assert attempts == [1]
    assert sleep.delays == []


async def test_cancel_during_the_backoff_sleep_ends_the_task_promptly() -> None:
    fn, sleep = Flaky(failures=99), FakeSleep(hang_on=1)

    task = asyncio.create_task(
        retry(fn, retries=3, base_delay=10.0, max_delay=60.0, sleep=sleep, rand=half)
    )
    await until(lambda: len(sleep.delays) == 1 or task.done())  # jsme uprostřed prvního čekání

    task.cancel()
    done, _pending = await asyncio.wait({task}, timeout=1)

    assert done, "zrušený task má skončit hned, ne dojet zbylé pokusy"
    assert task.cancelled()
    assert fn.attempts == [1]
    assert sleep.delays == pytest.approx([5.0])


async def test_deadline_around_retry_works_like_context_with_timeout() -> None:
    fn, sleep = Flaky(failures=99), FakeSleep(hang_on=1)

    # asyncio.timeout() task po 20 ms zruší a CancelledError přeloží na TimeoutError.
    # Funguje jen tehdy, když retry zrušení nepolkne.
    with pytest.raises(TimeoutError):
        async with asyncio.timeout(0.02):
            await retry(fn, retries=3, base_delay=10.0, max_delay=60.0, sleep=sleep, rand=half)

    assert fn.attempts == [1]
