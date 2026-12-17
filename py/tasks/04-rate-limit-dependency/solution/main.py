"""Task 04 — rate limit dependency. Tenhle soubor je hotový, doplňuješ ratelimit.py.

Ručně: uv run uvicorn --app-dir tasks/04-rate-limit-dependency --factory main:create_app
"""

from fastapi import APIRouter, Depends, FastAPI

from ratelimit import RateLimiter, RateLimitOptions

DEFAULT_OPTIONS = RateLimitOptions(capacity=3, refill_per_sec=1.0)


def create_app(options: RateLimitOptions = DEFAULT_OPTIONS) -> FastAPI:
    app = FastAPI(title="Rate limit")

    # Jedna instance na aplikaci: kbelíky žijí v ní, ne v modulu.
    limiter = RateLimiter(options)
    # Dependency na routeru platí pro každou jeho route (≈ @UseGuards na controlleru).
    limited = APIRouter(dependencies=[Depends(limiter)])

    @limited.get("/ping")
    async def ping() -> dict[str, bool]:
        return {"pong": True}

    @app.get("/health")  # bez limitu
    async def health() -> dict[str, bool]:
        return {"ok": True}

    app.include_router(limited)
    return app
