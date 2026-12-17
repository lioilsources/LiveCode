# DRILL 02 — service přes Depends (≈ @Injectable + constructor injection, bez containeru)
#
# Napiš:
#
#   class CounterService                 — soukromé číslo, start 0
#       def get(self) -> int
#       def inc(self) -> int             — zvýší o 1 a vrátí novou hodnotu
#
#   def get_counter(request: Request) -> CounterService
#       — vrátí instanci z `request.app.state.counter`
#
#   def create_app() -> FastAPI
#       — uloží JEDNU CounterService do `app.state.counter` a zapojí routy:
#
#   GET  /counter      → 200 {"value": 0}
#   POST /counter/inc  → 200 {"value": 1}   (default u POST je 200, ne 201 jako v Nestu)
#
# Routy dostanou service parametrem přes `Depends(get_counter)`. Test ji přes
# `app.dependency_overrides[get_counter]` vymění za fake, takže routa nesmí
# sahat na `app.state` ani na globál napřímo.
#
# Sval: `type CounterDep = Annotated[CounterService, Depends(get_counter)]`,
#       `app.state.counter = CounterService()` v továrně,
#       `async def read(counter: CounterDep) -> dict[str, int]`.
#
#   uv run pytest lessons/F4-fastapi-basics/drills/02-service-di
