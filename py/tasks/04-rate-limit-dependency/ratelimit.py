"""Token bucket jako FastAPI dependency. Zadání: README.md."""

from dataclasses import dataclass


@dataclass(frozen=True)
class RateLimitOptions:
    capacity: int  # max tokenů v kbelíku = povolený burst
    refill_per_sec: float  # kolik tokenů přibude za sekundu


class RateLimiter:
    """Token bucket per X-API-Key.

    Instance je dependency: `Depends(RateLimiter(options))`. FastAPI při každém
    requestu zavolá `__call__` a jeho parametry vyřeší stejně jako u path operation.
    """

    def __init__(self, options: RateLimitOptions) -> None:
        self.options = options

    async def __call__(self) -> None:
        # TODO: token bucket per X-API-Key
        #  - parametry téhle metody = závislosti: hlavička X-API-Key a Clock z clock.get_clock
        #  - chybí klíč → 401
        #  - token je → spotřebuj
        #  - není → 429 + hlavička Retry-After (celé sekundy, nahoru)
        raise NotImplementedError("TODO")
