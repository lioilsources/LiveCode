"""Task 05 — Idempotency-Key pro POST /payments. Vzorové řešení."""

from typing import Annotated

from fastapi import APIRouter, Depends, FastAPI, Header, HTTPException, Request
from fastapi.responses import JSONResponse

from idempotency import Done, IdempotencyStore, InProgress, fingerprint
from payments import InMemoryGateway, Payment, PaymentDeclined, PaymentGateway, PaymentIn

router = APIRouter()


def get_gateway(request: Request) -> PaymentGateway:
    gateway: PaymentGateway = request.app.state.gateway
    return gateway


def get_store(request: Request) -> IdempotencyStore:
    store: IdempotencyStore = request.app.state.idempotency
    return store


def require_idempotency_key(
    # `str | None = None`, ne povinný Header(): chybějící povinnou hlavičku by FastAPI
    # odmítlo samo, a to kódem 422. Zadání chce 400.
    idempotency_key: Annotated[str | None, Header()] = None,
) -> str:
    if not idempotency_key:  # None i prázdný string
        raise HTTPException(status_code=400, detail="Idempotency-Key header is required")
    return idempotency_key


@router.post("/payments", status_code=201, response_model=Payment)
async def create_payment(
    body: PaymentIn,
    key: Annotated[str, Depends(require_idempotency_key)],
    store: Annotated[IdempotencyStore, Depends(get_store)],
    gateway: Annotated[PaymentGateway, Depends(get_gateway)],
) -> Payment | JSONResponse:
    fp = fingerprint(body)

    existing = store.get(key)
    if existing is not None:
        if existing.fingerprint != fp:
            raise HTTPException(status_code=422, detail="Idempotency-Key reused with a different body")
        if isinstance(existing, InProgress):
            raise HTTPException(status_code=409, detail="A request with this Idempotency-Key is in progress")
        # Replay: vracím uloženou odpověď tak, jak je. Response vrácená přímo
        # obchází response_model, nic se nepřepočítává a brána se nevolá.
        return JSONResponse(
            content=existing.body,
            status_code=existing.status_code,
            headers={"Idempotent-Replayed": "true"},
        )

    # `get` a `set` bez `await` mezi nimi = atomické (jeden event loop, jedno vlákno).
    # Proto `async def`: sync `def` by běžel v threadpoolu a potřeboval zámek.
    # Redis: SET key … NX. SQL: UNIQUE(key) + INSERT … ON CONFLICT DO NOTHING.
    store.set(key, InProgress(fp))
    try:
        payment = await gateway.charge(body)
    except BaseException:
        # Neúspěch se necachuje, klíč jde použít znovu. BaseException, ne Exception:
        # zrušený request (CancelledError) by jinak nechal klíč navěky „in progress".
        store.delete(key)
        raise

    store.set(key, Done(fp, 201, payment.model_dump(mode="json")))
    return payment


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
