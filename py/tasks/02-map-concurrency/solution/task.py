"""Task 02 — map_with_concurrency. Vzorové řešení."""

import asyncio
from collections.abc import Awaitable, Callable, Sequence


async def map_with_concurrency[T, R](
    items: Sequence[T],
    limit: int,
    fn: Callable[[T], Awaitable[R]],
) -> list[R]:
    """Zavolá `fn` pro každou položku, nejvýš `limit` volání běží souběžně.

    Výsledky ve stejném pořadí jako `items`. První chyba se vrátí volajícímu
    tak, jak je, rozběhnutá volání se zruší a nic dalšího už nedoběhne.
    """
    if limit < 1:
        raise ValueError(f"limit must be >= 1, got {limit}")

    sem = asyncio.Semaphore(limit)  # ≈ errgroup.SetLimit(limit)

    async def run(item: T) -> R:
        # Tasky vzniknou všechny hned, ale ČEKAJÍ tady. Limit hlídá, kdy se zavolá fn.
        async with sem:
            return await fn(item)

    try:
        # TaskGroup ≈ errgroup.WithContext: první chyba zruší sourozence
        # a `async with` skončí, až všichni doběhnou. Na pozadí nezůstane nic.
        async with asyncio.TaskGroup() as tg:
            tasks = [tg.create_task(run(item)) for item in items]
    except ExceptionGroup as group:
        # TaskGroup chyby vždycky balí do ExceptionGroup. Volající chce tu původní.
        raise group.exceptions[0] from None

    # Pořadí drží seznam tasků, ne pořadí dokončení.
    return [task.result() for task in tasks]


# Varianta B — worker pool jako v Go: `limit` workerů tahá ze sdílené „fronty".
#
# Rozdíl proti semaforu: tasků je O(limit), ne O(n) (milion položek = milion tasků
# čekajících na semafor). A worker si bere další položku, až když jeho vlastní `fn`
# doběhne. Semafor při chybě ještě stihne probudit jedno čekající volání:
# `release()` naplánuje jeho probuzení dřív, než TaskGroup zruší ostatní. To volání
# pak dostane CancelledError na prvním `await`. (V Go podobně: `g.Go` čekající
# na místo v errgroup.SetLimit se po chybě spustí taky a `ctx` si kontroluje samo.)
async def map_with_concurrency_workers[T, R](
    items: Sequence[T],
    limit: int,
    fn: Callable[[T], Awaitable[R]],
) -> list[R]:
    if limit < 1:
        raise ValueError(f"limit must be >= 1, got {limit}")

    results: dict[int, R] = {}
    # Sdílený iterátor místo channelu. `next()` neobsahuje `await`, takže si dva
    # workeři nikdy nevezmou stejnou položku. Jedno vlákno, žádný mutex.
    todo = iter(enumerate(items))

    async def worker() -> None:
        for index, item in todo:
            results[index] = await fn(item)

    try:
        async with asyncio.TaskGroup() as tg:
            for _ in range(min(limit, len(items))):
                tg.create_task(worker())
    except ExceptionGroup as group:
        raise group.exceptions[0] from None

    return [results[index] for index in range(len(items))]
