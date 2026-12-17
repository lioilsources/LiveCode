# Example 04 — zrušení přiletí jako výjimka na await; timeout práci OPRAVDU zruší;
#              spolknutý CancelledError; time.sleep zmrazí event loop vs to_thread
#
#   uv run python lessons/F3-asyncio-runtime/examples/04-cancel-timeout-blocking.py

import asyncio
import itertools
import time

t0 = time.perf_counter()


def log(msg: str) -> None:
    print(f"{(time.perf_counter() - t0) * 1000:4.0f} ms  {msg}")


# „Služba", která po sobě uklízí — finally je tvůj defer
async def download(name: str) -> str:
    log(f"{name}: otevírám spojení")
    try:
        await asyncio.sleep(1)  # ← tady vyletí CancelledError
        return f"data {name}"
    except asyncio.CancelledError:
        log(f"{name}: CancelledError v místě await")
        raise  # po úklidu VŽDY pošli dál
    finally:
        log(f"{name}: finally — zavírám spojení")


# 🧨 holé except spolkne i CancelledError (je to BaseException) a task běží dál
async def stubborn() -> str:
    try:
        await asyncio.sleep(1)
    except:  # noqa: E722 — záměrně špatně: tohle je ta past
        log("stubborn: spolkl jsem CancelledError")
    await asyncio.sleep(0.05)
    log("stubborn: doběhl jsem, jako by se nic nestalo")
    return "zombie"


async def ticker() -> None:
    for n in itertools.count(1):
        await asyncio.sleep(0.05)
        log(f"tick {n}")


async def main() -> None:
    print("== 1) task.cancel(): jen požádá; výjimka přiletí na await uvnitř tasku")
    task = asyncio.create_task(download("d1"))
    await asyncio.sleep(0.02)
    task.cancel()
    log(f"hned po cancel(): done={task.done()}")  # ještě ne — task musí dostat slovo
    try:
        await task
    except asyncio.CancelledError:
        log(f"await task → CancelledError, cancelled={task.cancelled()}")

    print("\n== 2) asyncio.timeout ≈ context.WithTimeout: práce je zrušená, ne jen opuštěná")
    try:
        async with asyncio.timeout(0.03):
            await download("d2")
    except TimeoutError:
        log("TimeoutError — a d2 už uklidilo (porovnej s Promise.race, kde by běželo dál)")

    print("\n== 3) spolknutý CancelledError: cancel() nezabral…")
    task = asyncio.create_task(stubborn())
    await asyncio.sleep(0.02)
    task.cancel()
    log(f"await task → {await task!r}, cancelled={task.cancelled()}")

    print("\n== 4) …a timeout taky ne: blok doběhl celý a TimeoutError nepřišel")
    try:
        async with asyncio.timeout(0.02):
            result = await stubborn()
        log(f"žádný TimeoutError, mám {result!r}")
    except TimeoutError:
        log("TimeoutError")

    print("\n== 5) time.sleep v korutině zmrazí celý event loop; to_thread ne")
    tick = asyncio.create_task(ticker())
    await asyncio.sleep(0.12)
    log("time.sleep(0.3) přímo v korutině…")
    time.sleep(0.3)  # noqa: ASYNC251 — záměrně: blokující volání v async def
    log("…konec; během něj žádný tick")
    await asyncio.sleep(0.12)
    log("await asyncio.to_thread(time.sleep, 0.3)…")
    await asyncio.to_thread(time.sleep, 0.3)  # blokuje vlákno z poolu, ne event loop
    log("…konec; ticky běžely dál")
    tick.cancel()


asyncio.run(main())

# Výstup (časy se mohou lišit o pár ms):
#
# == 1) task.cancel(): jen požádá; výjimka přiletí na await uvnitř tasku
#    0 ms  d1: otevírám spojení
#   22 ms  hned po cancel(): done=False
#   22 ms  d1: CancelledError v místě await
#   22 ms  d1: finally — zavírám spojení
#   22 ms  await task → CancelledError, cancelled=True
#
# == 2) asyncio.timeout ≈ context.WithTimeout: práce je zrušená, ne jen opuštěná
#   23 ms  d2: otevírám spojení
#   53 ms  d2: CancelledError v místě await
#   53 ms  d2: finally — zavírám spojení
#   53 ms  TimeoutError — a d2 už uklidilo (porovnej s Promise.race, kde by běželo dál)
#
# == 3) spolknutý CancelledError: cancel() nezabral…
#   76 ms  stubborn: spolkl jsem CancelledError
#  128 ms  stubborn: doběhl jsem, jako by se nic nestalo
#  129 ms  await task → 'zombie', cancelled=False
#
# == 4) …a timeout taky ne: blok doběhl celý a TimeoutError nepřišel
#  151 ms  stubborn: spolkl jsem CancelledError
#  201 ms  stubborn: doběhl jsem, jako by se nic nestalo
#  201 ms  žádný TimeoutError, mám 'zombie'
#
# == 5) time.sleep v korutině zmrazí celý event loop; to_thread ne
#  252 ms  tick 1
#  303 ms  tick 2
#  324 ms  time.sleep(0.3) přímo v korutině…
#  628 ms  …konec; během něj žádný tick
#  629 ms  tick 3
#  680 ms  tick 4
#  733 ms  tick 5
#  751 ms  await asyncio.to_thread(time.sleep, 0.3)…
#  785 ms  tick 6
#  835 ms  tick 7
#  887 ms  tick 8
#  939 ms  tick 9
#  992 ms  tick 10
# 1043 ms  tick 11
# 1062 ms  …konec; ticky běžely dál
