"""Task 02 — map_with_concurrency. Zadání: README.md."""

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
    raise NotImplementedError("TODO")
