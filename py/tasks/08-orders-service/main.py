"""Task 08 — HTTP vrstva nad OrdersService. Zadání: README.md."""

from typing import Annotated

from fastapi import APIRouter, Depends, FastAPI, Request

from inventory import InMemoryInventory
from service import OrdersService

router = APIRouter()


def get_service(request: Request) -> OrdersService:
    service: OrdersService = request.app.state.orders
    return service


ServiceDep = Annotated[OrdersService, Depends(get_service)]


# TODO: tři path operations na `router` (parametr `service: ServiceDep`)
#  - POST /orders                    → 201, tělo OrderOut
#  - GET  /orders/{order_id}         → 200
#  - POST /orders/{order_id}/cancel  → 200


def create_app(service: OrdersService | None = None) -> FastAPI:
    app = FastAPI()
    if service is None:
        inventory = InMemoryInventory(
            stock={"A": 10, "B": 5, "C": 0},
            prices={"A": 250, "B": 1000, "C": 99},
        )
        service = OrdersService(inventory)
    app.state.orders = service

    # TODO: exception handler pro DomainError → {"error": {"code": …, "message": …}}
    #  - OrderNotFound → 404, OutOfStock → 409, InvalidOrder a UnknownSku → 422

    app.include_router(router)
    return app
