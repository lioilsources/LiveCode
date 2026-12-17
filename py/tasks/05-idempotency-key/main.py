"""Task 05 — Idempotency-Key pro POST /payments. Zadání: README.md."""

from typing import Annotated

from fastapi import APIRouter, Depends, FastAPI, Request
from fastapi.responses import JSONResponse

from idempotency import IdempotencyStore
from payments import InMemoryGateway, Payment, PaymentDeclined, PaymentGateway, PaymentIn

router = APIRouter()


def get_gateway(request: Request) -> PaymentGateway:
    gateway: PaymentGateway = request.app.state.gateway
    return gateway


def get_store(request: Request) -> IdempotencyStore:
    store: IdempotencyStore = request.app.state.idempotency
    return store


def require_idempotency_key() -> str:
    # TODO: přečti hlavičku Idempotency-Key; chybí nebo je prázdná → 400
    raise NotImplementedError("TODO")


@router.post("/payments", status_code=201, response_model=Payment)
async def create_payment(
    body: PaymentIn,
    key: Annotated[str, Depends(require_idempotency_key)],
    store: Annotated[IdempotencyStore, Depends(get_store)],
    gateway: Annotated[PaymentGateway, Depends(get_gateway)],
) -> Payment | JSONResponse:
    # TODO:
    #  - stejný klíč, jiný fingerprint(body) → 422
    #  - stejný klíč, první request ještě běží → 409
    #  - stejný klíč, hotovo → vrať uloženou odpověď (+ hlavička Idempotent-Replayed: true)
    #  - nový klíč → označ InProgress, zavolej gateway.charge(body), ulož Done;
    #    když platba neprojde (nebo request někdo zruší), klíč uvolni
    raise NotImplementedError("TODO")


def create_app(gateway: PaymentGateway | None = None) -> FastAPI:
    app = FastAPI()
    # Stav patří instanci aplikace, ne globálu modulu: každý test má čistý stůl.
    app.state.gateway = gateway if gateway is not None else InMemoryGateway()
    app.state.idempotency = IdempotencyStore()

    @app.exception_handler(PaymentDeclined)
    async def payment_declined(request: Request, exc: PaymentDeclined) -> JSONResponse:
        return JSONResponse(status_code=402, content={"detail": str(exc)})

    app.include_router(router)
    return app
