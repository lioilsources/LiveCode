# Example 01 — korutina je LÍNÁ: objekt korutiny vs Task, „never awaited", pořadí výpisů
#
#   uv run python lessons/F3-asyncio-runtime/examples/01-coroutine-is-lazy.py
#
# V JS zavolání async funkce práci SPUSTÍ (Promise je eager). V Pythonu zavolání
# `async def` vrátí jen objekt korutiny — neběží nic, dokud ji někdo neawaitne
# nebo z ní neudělá Task.

import asyncio


async def job(name: str) -> str:
    print(f"   {name}: start")
    await asyncio.sleep(0)  # skutečné přerušení: pustí ke slovu ostatní tasky
    print(f"   {name}: konec")
    return name.upper()


async def no_suspend() -> int:
    return 42  # async def, která nikde doopravdy nečeká


async def main() -> None:
    print("== 1) zavolání async funkce nic nespustí")
    coro = job("a")
    print(f"   mám {type(coro).__name__}, ale 'a: start' se ještě nevypsalo")
    result = await coro  # teprve teď tělo běží — inline, v tomhle tasku
    print(f"   výsledek: {result}")

    print("\n== 2) zapomenutý await: žádná výjimka, jen RuntimeWarning (na stderr)")
    # mypy: Value of type "Coroutine[Any, Any, str]" must be used  [unused-coroutine]
    job("lost")  # type: ignore[unused-coroutine]  # 🧨 záměrně bez await
    print("   běžím dál; 'lost: start' se nevypíše nikdy")

    print("\n== 3) create_task jen naplánuje; task poběží, až pustím event loop")
    task = asyncio.create_task(job("b"))
    print(f"   task existuje, done={task.done()}, 'b: start' ještě nebylo")
    answer = await no_suspend()  # await, který nečeká → event loop se ke slovu nedostal
    print(f"   await no_suspend() = {answer}, task b pořád nezačal")
    await asyncio.sleep(0)  # tady poprvé pouštím event loop
    print("   po sleep(0): b doběhlo po svůj první await")
    print(f"   výsledek: {await task}")

    print("\n== 4) co to vypíše? (C je korutina, T je task)")
    print("   1 main")
    c = job("C")  # nic
    t = asyncio.create_task(job("T"))  # naplánováno
    print("   2 po create_task")
    await c  # C běží inline; na jeho sleep(0) dostane slovo T
    print("   3 po await C")
    await t
    print("   4 konec")

    print("\n== 5) dvě korutiny po sobě = SEKVENČNĚ (v JS by dva Promise běžely souběžně)")
    loop = asyncio.get_running_loop()

    async def slow(name: str) -> str:
        await asyncio.sleep(0.05)
        return name

    start = loop.time()
    x, y = slow("x"), slow("y")  # dva objekty, nic neběží
    await x
    await y
    print(f"   korutiny: {(loop.time() - start) * 1000:.0f} ms")

    start = loop.time()
    tx, ty = asyncio.create_task(slow("x")), asyncio.create_task(slow("y"))  # obě běží
    await tx
    await ty
    print(f"   tasky:    {(loop.time() - start) * 1000:.0f} ms")

    print("\n== 6) korutina je na jedno použití, Task jde awaitovat opakovaně")
    try:
        await x
    except RuntimeError as e:
        print(f"   await x podruhé → RuntimeError: {e}")
    print(f"   await tx podruhé → {await tx!r}")


asyncio.run(main())

# Výstup (časy v bodě 5 se liší o pár ms; RuntimeWarning jde na stderr a ukazuje
# plnou cestu k souboru — tady je zkrácená):
#
# == 1) zavolání async funkce nic nespustí
#    mám coroutine, ale 'a: start' se ještě nevypsalo
#    a: start
#    a: konec
#    výsledek: A
#
# == 2) zapomenutý await: žádná výjimka, jen RuntimeWarning (na stderr)
# …/examples/01-coroutine-is-lazy.py:32: RuntimeWarning: coroutine 'job' was never awaited
#   job("lost")  # type: ignore[unused-coroutine]  # 🧨 záměrně bez await
# RuntimeWarning: Enable tracemalloc to get the object allocation traceback
#    běžím dál; 'lost: start' se nevypíše nikdy
#
# == 3) create_task jen naplánuje; task poběží, až pustím event loop
#    task existuje, done=False, 'b: start' ještě nebylo
#    await no_suspend() = 42, task b pořád nezačal
#    b: start
#    po sleep(0): b doběhlo po svůj první await
#    b: konec
#    výsledek: B
#
# == 4) co to vypíše? (C je korutina, T je task)
#    1 main
#    2 po create_task
#    C: start
#    T: start
#    C: konec
#    3 po await C
#    T: konec
#    4 konec
#
# == 5) dvě korutiny po sobě = SEKVENČNĚ (v JS by dva Promise běžely souběžně)
#    korutiny: 104 ms
#    tasky:    55 ms
#
# == 6) korutina je na jedno použití, Task jde awaitovat opakovaně
#    await x podruhé → RuntimeError: cannot reuse already awaited coroutine
#    await tx podruhé → 'x'
