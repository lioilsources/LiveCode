# DRILL 04 — map_with_concurrency: worker pool v asyncio (≈ errgroup.SetLimit)
#
# Napiš:
#
#   async def map_with_concurrency[T, R](
#       items: Sequence[T],
#       limit: int,
#       fn: Callable[[T], Awaitable[R]],
#   ) -> list[R]
#
#  - nikdy víc než `limit` souběžně běžících fn
#  - limit VYUŽIJ (ne dávky po `limit` — jakmile jedna doběhne, startuje další)
#  - výsledky v pořadí vstupu
#  - chyba ve fn → vyletí ven
#
# Sval: `sem = asyncio.Semaphore(limit)`, vnitřní `async def one(item)` s `async with sem:`,
#       `await asyncio.gather(*(one(item) for item in items))`.
#
#   uv run pytest lessons/F3-asyncio-runtime/drills/04-map-concurrency
