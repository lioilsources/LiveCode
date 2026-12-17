"""Token bucket jako FastAPI dependency. Vzorové řešení."""

import math
from dataclasses import dataclass
from typing import Annotated

from fastapi import Depends, Header, HTTPException, Response, status

from clock import Clock, get_clock


@dataclass(frozen=True)
class RateLimitOptions:
    capacity: int  # max tokenů v kbelíku = povolený burst
    refill_per_sec: float  # kolik tokenů přibude za sekundu


@dataclass
class Bucket:
    tokens: float
    updated_at: float  # sekundy podle Clock


class RateLimiter:
    """Token bucket per X-API-Key.

    Instance je dependency: `Depends(RateLimiter(options))`. FastAPI při každém
    requestu zavolá `__call__` a jeho parametry vyřeší stejně jako u path operation.
    """

    def __init__(self, options: RateLimitOptions) -> None:
        self.options = options
        # Stav žije v instanci → každá aplikace z create_app() má vlastní kbelíky.
        # Produkce: Redis (sdílené mezi procesy a instancemi) + TTL na neaktivní klíče.
        self._buckets: dict[str, Bucket] = {}

    # `async def` schválně: běží na event loopu a mezi čtením a zápisem kbelíku není
    # žádný `await`, takže je to atomické. Obyčejné `def` by FastAPI pouštělo
    # v threadpoolu a dva requesty by si kbelík přepsaly → threading.Lock.
    async def __call__(
        self,
        response: Response,
        clock: Annotated[Clock, Depends(get_clock)],
        x_api_key: Annotated[str | None, Header()] = None,  # x_api_key → hlavička X-API-Key
    ) -> None:
        if not x_api_key:
            raise HTTPException(status.HTTP_401_UNAUTHORIZED, "Missing X-API-Key header")

        now = clock.now()
        bucket = self._buckets.get(x_api_key)
        if bucket is None:  # nový klíč začíná s plným kbelíkem
            bucket = self._buckets[x_api_key] = Bucket(tokens=self.options.capacity, updated_at=now)

        # Líné doplnění: žádný timer na klíč, jen dopočet, kolik přiteklo od minula.
        refilled = bucket.tokens + (now - bucket.updated_at) * self.options.refill_per_sec
        bucket.tokens = min(self.options.capacity, refilled)
        bucket.updated_at = now

        if bucket.tokens < 1:
            retry_after = math.ceil((1 - bucket.tokens) / self.options.refill_per_sec)
            raise HTTPException(
                status.HTTP_429_TOO_MANY_REQUESTS,
                "Too Many Requests",
                headers={"Retry-After": str(retry_after)},
            )

        bucket.tokens -= 1
        # Hlavičku na úspěšnou odpověď přidáš přes parametr `response`.
        response.headers["X-RateLimit-Remaining"] = str(math.floor(bucket.tokens))
