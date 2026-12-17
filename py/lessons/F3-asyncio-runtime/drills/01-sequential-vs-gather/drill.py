# DRILL 01 — sekvenčně vs. souběžně: await ve smyčce vs asyncio.gather
#
# Napiš (z prázdné stránky, bez koukání jinam):
#
#   async def fetch_sequential(
#       ids: Sequence[int],
#       fetch: Callable[[int], Awaitable[str]],
#   ) -> list[str]
#     — jeden po druhém (await ve smyčce), po chybě už další id nevolá
#
#   async def fetch_parallel(
#       ids: Sequence[int],
#       fetch: Callable[[int], Awaitable[str]],
#   ) -> list[str]
#     — všechny naráz (asyncio.gather), výsledky v pořadí vstupu
#
# Sval: `[await fetch(i) for i in ids]` vs `await asyncio.gather(*(fetch(i) for i in ids))`.
# Pozor: `[fetch(i) for i in ids]` bez await je jen list korutin — neběží nic.
# Importy: `import asyncio`, `from collections.abc import Awaitable, Callable, Sequence`.
#
#   uv run pytest lessons/F3-asyncio-runtime/drills/01-sequential-vs-gather
