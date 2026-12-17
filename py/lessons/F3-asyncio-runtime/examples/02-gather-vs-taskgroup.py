# Example 02 — sekvenčně vs souběžně; co udělají sourozenci, když jeden task selže:
#              gather (běží dál) vs gather(return_exceptions=True) vs TaskGroup (zruší je)
#
#   uv run python lessons/F3-asyncio-runtime/examples/02-gather-vs-taskgroup.py

import asyncio
import time

t0 = time.perf_counter()


def log(msg: str) -> None:
    print(f"{(time.perf_counter() - t0) * 1000:4.0f} ms  {msg}")


async def job(name: str, seconds: float, fail: bool = False) -> str:
    log(f"start {name}")
    try:
        await asyncio.sleep(seconds)
    except asyncio.CancelledError:
        log(f"CANCELLED {name}")  # zrušení přiletí jako výjimka v místě await
        raise  # vždy pošli dál
    if fail:
        log(f"FAIL  {name}")
        raise ValueError(f"{name} failed")
    log(f"done  {name}")
    return name


async def main() -> None:
    print("== 1) sekvenčně (await ve smyčce) — ~3 × 50 ms")
    start = time.perf_counter()
    for n in ["a", "b", "c"]:
        await job(n, 0.05)
    log(f"sekvenčně trvalo {(time.perf_counter() - start) * 1000:.0f} ms")

    print("\n== 2) souběžně (gather) — ~50 ms, výsledky v pořadí vstupu")
    start = time.perf_counter()
    res = await asyncio.gather(job("a", 0.05), job("b", 0.03), job("c", 0.01))
    log(f"souběžně trvalo {(time.perf_counter() - start) * 1000:.0f} ms, výsledky: {res}")

    print("\n== 3) gather je fail-fast, ale sourozence NEZRUŠÍ")
    try:
        await asyncio.gather(job("fast-fail", 0.02, fail=True), job("slow", 0.08))
    except ValueError as e:
        log(f"gather vyhodil {e!r} — ale 'slow' pořád běží…")
    await asyncio.sleep(0.1)  # počkej, uvidíš "done slow" až po výjimce

    print("\n== 4) gather(return_exceptions=True) — počká na vše, výjimka je hodnota v listu")
    settled = await asyncio.gather(job("ok", 0.01), job("bad", 0.01, fail=True), return_exceptions=True)
    for r in settled:
        log(f"chyba: {r!r}" if isinstance(r, BaseException) else f"hodnota: {r!r}")

    print("\n== 5) TaskGroup: první chyba ZRUŠÍ sourozence, počká na ně a vyhodí ExceptionGroup")
    try:
        async with asyncio.TaskGroup() as tg:
            tg.create_task(job("fast-fail", 0.02, fail=True))
            slow = tg.create_task(job("slow", 0.08))
    except* ValueError as eg:  # except* vybere z grupy výjimky daného typu
        log(f"except* ValueError: {eg!r}")
        log(f"uvnitř: {eg.exceptions!r}")
    log(f"slow.cancelled() = {slow.cancelled()}")

    print("\n== 6) zrušení zvenku: tady už sourozence ruší i gather")

    async def both() -> None:
        await asyncio.gather(job("g1", 1), job("g2", 1))

    outer = asyncio.create_task(both())
    await asyncio.sleep(0.01)
    outer.cancel()
    try:
        await outer
    except asyncio.CancelledError:
        log("gather zrušen → zrušil i g1 a g2")


asyncio.run(main())

# Výstup (časy se mohou lišit o pár ms):
#
# == 1) sekvenčně (await ve smyčce) — ~3 × 50 ms
#    0 ms  start a
#   52 ms  done  a
#   52 ms  start b
#  104 ms  done  b
#  104 ms  start c
#  155 ms  done  c
#  155 ms  sekvenčně trvalo 155 ms
#
# == 2) souběžně (gather) — ~50 ms, výsledky v pořadí vstupu
#  156 ms  start a
#  156 ms  start b
#  156 ms  start c
#  168 ms  done  c
#  188 ms  done  b
#  208 ms  done  a
#  208 ms  souběžně trvalo 52 ms, výsledky: ['a', 'b', 'c']
#
# == 3) gather je fail-fast, ale sourozence NEZRUŠÍ
#  208 ms  start fast-fail
#  208 ms  start slow
#  228 ms  FAIL  fast-fail
#  228 ms  gather vyhodil ValueError('fast-fail failed') — ale 'slow' pořád běží…
#  290 ms  done  slow
#
# == 4) gather(return_exceptions=True) — počká na vše, výjimka je hodnota v listu
#  330 ms  start ok
#  330 ms  start bad
#  342 ms  done  ok
#  342 ms  FAIL  bad
#  342 ms  hodnota: 'ok'
#  342 ms  chyba: ValueError('bad failed')
#
# == 5) TaskGroup: první chyba ZRUŠÍ sourozence, počká na ně a vyhodí ExceptionGroup
#  342 ms  start fast-fail
#  342 ms  start slow
#  364 ms  FAIL  fast-fail
#  364 ms  CANCELLED slow
#  365 ms  except* ValueError: ExceptionGroup('unhandled errors in a TaskGroup', [ValueError('fast-fail failed')])
#  365 ms  uvnitř: (ValueError('fast-fail failed'),)
#  365 ms  slow.cancelled() = True
#
# == 6) zrušení zvenku: tady už sourozence ruší i gather
#  365 ms  start g1
#  365 ms  start g2
#  375 ms  CANCELLED g1
#  375 ms  CANCELLED g2
#  375 ms  gather zrušen → zrušil i g1 a g2
