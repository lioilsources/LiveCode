"""Task 08 — HTTP vrstva nad OrdersService. Vzorové řešení."""

from typing import Annotated

from fastapi import APIRouter, Depends, FastAPI, Request
from fastapi.responses import JSONResponse

from errors import DomainError, InvalidOrder, OrderNotFound, OutOfStock, UnknownSku
from inventory import InMemoryInventory
from schemas import CreateOrderIn, OrderOut
from service import OrderItem, OrdersService

router = APIRouter()


def get_service(request: Request) -> OrdersService:
    service: OrdersService = request.app.state.orders
    return service


ServiceDep = Annotated[OrdersService, Depends(get_service)]


# Handlery jsou tenké: převést vstup, zavolat service, převést výstup.
# Žádný try/except — doménové chyby chytí handler v create_app.


@router.post("/orders", status_code=201)  # FastAPI dává POSTu 200, Nest 201
async def create_order(body: CreateOrderIn, service: ServiceDep) -> OrderOut:
    order = await service.place_order([OrderItem(item.sku, item.qty) for item in body.items])
    return OrderOut.model_validate(order)


@router.get("/orders/{order_id}")
async def get_order(order_id: str, service: ServiceDep) -> OrderOut:
    return OrderOut.model_validate(service.get_order(order_id))


@router.post("/orders/{order_id}/cancel")  # akce, nic nevzniká → výchozích 200
async def cancel_order(order_id: str, service: ServiceDep) -> OrderOut:
    return OrderOut.model_validate(await service.cancel_order(order_id))


def status_for(exc: DomainError) -> int:
    match exc:  # ≈ type switch nad chybou v Go
        case OrderNotFound():
            return 404
        case OutOfStock():
            return 409  # konflikt se stavem serveru; request sám je v pořádku
        case InvalidOrder() | UnknownSku():
            return 422
        case _:
            return 400


def create_app(service: OrdersService | None = None) -> FastAPI:
    app = FastAPI()
    if service is None:
        inventory = InMemoryInventory(
            stock={"A": 10, "B": 5, "C": 0},
            prices={"A": 250, "B": 1000, "C": 99},
        )
        service = OrdersService(inventory)
    app.state.orders = service

    # Registrace na předka chytí i všechny podtřídy. Nic jiného sem nespadne:
    # HTTPException, validační chyby ani bugy (ty mají zůstat 500).
    @app.exception_handler(DomainError)
    async def domain_error(request: Request, exc: DomainError) -> JSONResponse:
        return JSONResponse(
            status_code=status_for(exc),
            content={"error": {"code": exc.code, "message": str(exc)}},
        )

    app.include_router(router)
    return app
