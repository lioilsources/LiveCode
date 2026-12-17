# DRILL 05 — worker pool nad asyncio.Queue s čistým ukončením (≈ N goroutin nad jobs channelem)
#
# Napiš:
#
#   async def run_workers[T](
#       queue: asyncio.Queue[T],
#       n: int,
#       handler: Callable[[T], Awaitable[None]],
#   ) -> list[Exception]
#
#  - spusť `n` workerů; každý ve smyčce: `await queue.get()` → `await handler(item)` → `queue.task_done()`
#  - chyba handleru workera NEZABIJE: zapiš ji do seznamu a pokračuj další položkou
#  - skonči, až je zpracované všechno, co ve frontě kdy bylo — i to, co přidal handler za běhu
#  - čisté ukončení: workery zruš A POČKEJ na ně — i když někdo zruší tebe (try/finally);
#    po návratu nesmí zůstat viset žádný task
#  - vrať chyby handleru (pořadí, v jakém nastaly)
#
# Sval: `while True:` + `try/except Exception/finally: queue.task_done()`,
#       `workers = [asyncio.create_task(worker()) for _ in range(n)]`,
#       `await queue.join()`, `w.cancel()`, `await asyncio.gather(*workers, return_exceptions=True)`.
# Pozor: `except Exception`, ne holé `except:` — to by spolklo i CancelledError a worker by nešel zrušit.
#
#   uv run pytest lessons/F3-asyncio-runtime/drills/05-worker-pool-queue
