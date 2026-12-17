# DRILL 03 — with_timeout: asyncio.timeout + vlastní chyba (≈ context.WithTimeout)
#
# Napiš:
#
#   class OperationTimeout(Exception)
#     — __init__(self, seconds: float); zpráva "timeout after <seconds>s"; atribut .seconds
#
#   async def with_timeout[T](op: Awaitable[T], seconds: float) -> T
#     — vrátí hodnotu / propustí chybu `op`, když doběhne do `seconds`
#     — jinak vyhodí OperationTimeout s původním TimeoutError jako `__cause__`
#     — `op` se při timeoutu OPRAVDU zruší (test sleduje CancelledError uvnitř `op`)
#     — zrušení zvenku (task.cancel()) zůstane CancelledError, není to timeout
#
# Sval: `try:` / `async with asyncio.timeout(seconds):` / `return await op`
#       `except TimeoutError as e: raise OperationTimeout(seconds) from e`.
# Ve starším kódu totéž dělá `await asyncio.wait_for(op, seconds)`.
#
#   uv run pytest lessons/F3-asyncio-runtime/drills/03-with-timeout
