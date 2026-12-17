# DRILL 02 — gather(return_exceptions=True): sesbírej úspěchy i chyby (≈ WaitGroup + slice chyb)
#
# Napiš:
#
#   async def gather_settled[T](aws: Iterable[Awaitable[T]]) -> tuple[list[T], list[str]]
#
#  - všechny awaitables běží SOUČASNĚ
#  - první složka = hodnoty úspěšných v pořadí vstupu
#  - druhá složka = chyby neúspěšných v pořadí vstupu, formát f"{type(e).__name__}: {e}"
#  - nikdy nevyhodí: chyba jedné položky není chyba celku
#
# Sval: `await asyncio.gather(*aws, return_exceptions=True)` + `isinstance(r, BaseException)`.
# (Výsledek je `list[T | BaseException]` — s `isinstance(r, Exception)` ti mypy typ nezúží.)
# Všimni si: sem jdou rovnou korutiny, ne funkce jako `() => Promise` v TS —
# korutina je líná, rozběhne ji až gather.
#
#   uv run pytest lessons/F3-asyncio-runtime/drills/02-gather-settled
