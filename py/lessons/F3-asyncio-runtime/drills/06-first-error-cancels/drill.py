# DRILL 06 — první chyba zruší sourozence: TaskGroup (≈ errgroup.WithContext)
#
# Napiš:
#
#   async def run_all[T](fns: Sequence[Callable[[], Coroutine[Any, Any, T]]]) -> list[T]
#
#  - spusť všechny `fns` souběžně, vrať výsledky v pořadí vstupu
#  - první chyba ZRUŠÍ ostatní (dostanou CancelledError) a POČKÁ, až po sobě uklidí
#  - ven vyletí ta původní výjimka — ne ExceptionGroup
#
# Sval: `async with asyncio.TaskGroup() as tg:` + `tasks = [tg.create_task(fn()) for fn in fns]`,
#       `except ExceptionGroup as eg: raise eg.exceptions[0] from None`,
#       `return [t.result() for t in tasks]`.
# Proč funkce a ne korutiny: `create_task` chce korutinu (`Coroutine`, ne jen `Awaitable`)
# a je to tvar `g.Go(func() error { … })`.
# Importy: `from collections.abc import Callable, Coroutine, Sequence`, `from typing import Any`.
#
#   uv run pytest lessons/F3-asyncio-runtime/drills/06-first-error-cancels
