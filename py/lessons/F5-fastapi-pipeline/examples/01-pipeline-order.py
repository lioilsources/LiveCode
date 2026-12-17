# Example 01 — pořadí request pipeline, změřené výpisem.
#
#   uv run python lessons/F5-fastapi-pipeline/examples/01-pipeline-order.py
#
# Každá vrstva vypíše řádek ve chvíli, kdy běží. Pět requestů:
#   1) projde vším            2) tělo neprojde validací     3) handler hodí doménovou chybu
#   4) dependency odmítne     5) cesta neexistuje
#
# Nest má pevné M → G → I → P → H → I → F. FastAPI má jen dvě vrstvy, middleware
# a dependencies; všechno ostatní (validace, serializace, handlery chyb) dělá framework.
from collections.abc import Iterator
from typing import Annotated, Any, Self

from fastapi import APIRouter, BackgroundTasks, Depends, FastAPI, Header, HTTPException, Request, Response
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from fastapi.testclient import TestClient
from pydantic import BaseModel, Field, model_validator
from starlette.middleware.base import RequestResponseEndpoint
from starlette.types import ASGIApp, Message, Receive, Scope, Send


def log(step: str, text: str) -> None:
    print(f"   {step:>2}  {text}")


# ── middleware ─────────────────────────────────────────────────────────────
class OuterMiddleware:
    """Čistý ASGI middleware: vidí syrové zprávy, takže pozná, kdy odpověď opravdu odchází."""

    def __init__(self, app: ASGIApp) -> None:
        self.app = app

    async def __call__(self, scope: Scope, receive: Receive, send: Send) -> None:
        if scope["type"] != "http":  # lifespan a websocket jen propusť
            await self.app(scope, receive, send)
            return

        async def send_logged(message: Message) -> None:
            if message["type"] == "http.response.start":
                log("9", f"middleware outer ←  odpověď odchází klientovi ({message['status']})")
            await send(message)

        log("1", "middleware outer →")
        await self.app(scope, receive, send_logged)
        log("12", "middleware outer: aplikace doběhla")


# ── dependencies ───────────────────────────────────────────────────────────
def app_dep() -> None:
    log("3", "dependency app        FastAPI(dependencies=[...])")


def router_dep(x_blocked: Annotated[str | None, Header()] = None) -> None:
    log("3", "dependency router     APIRouter(dependencies=[...])")
    if x_blocked:
        raise HTTPException(status_code=403, detail="blocked")


def route_dep() -> None:
    log("3", "dependency route      @router.post(..., dependencies=[...])")


def sub_dep() -> str:
    log("3", "dependency sub        (poddependency parametru — běží před ním)")
    return "sub"


def param_dep(sub: Annotated[str, Depends(sub_dep)]) -> str:
    log("3", "dependency param      (parametr handleru)")
    return f"param+{sub}"


def db_session() -> Iterator[str]:
    log("4", "yield dependency: před yield (otevři session)")
    try:
        yield "session"
    except Exception as exc:
        log("11", f"yield dependency: vidí výjimku {type(exc).__name__}")
        raise  # vždy pošli dál, jinak ji exception handler nedostane
    finally:
        log("11", "yield dependency: úklid po yield (zavři session)")


# ── modely ─────────────────────────────────────────────────────────────────
class OrderIn(BaseModel):
    sku: str
    qty: int = Field(gt=0)

    @model_validator(mode="before")
    @classmethod
    def _trace(cls, data: Any) -> Any:
        log("5", "validace těla (Pydantic)")
        return data


class OrderOut(BaseModel):
    id: int
    sku: str

    @model_validator(mode="after")
    def _trace(self) -> Self:
        log("7", "response_model: validace a filtr výstupu")
        return self


class OutOfStockError(Exception):  # doménová chyba, o HTTP neví
    pass


# ── routy ──────────────────────────────────────────────────────────────────
router = APIRouter(prefix="/orders", dependencies=[Depends(router_dep)])


def send_confirmation(order_id: int) -> None:
    log("10", f"background task (objednávka {order_id})")


@router.post("", status_code=201, response_model=OrderOut, dependencies=[Depends(route_dep)])
def create_order(
    order: OrderIn,
    background: BackgroundTasks,
    extra: Annotated[str, Depends(param_dep)],
    session: Annotated[str, Depends(db_session)],
) -> dict[str, object]:
    log("6", f"handler (sku={order.sku}, qty={order.qty})")
    if order.sku == "ghost":
        raise OutOfStockError(f"{order.sku} is out of stock")
    background.add_task(send_confirmation, 1)
    return {"id": 1, "sku": order.sku, "internal_cost": 42}  # internal_cost ořízne response_model


app = FastAPI(dependencies=[Depends(app_dep)])
app.include_router(router)


@app.middleware("http")  # registrovaný PRVNÍ → vnitřní
async def inner_middleware(request: Request, call_next: RequestResponseEndpoint) -> Response:
    # route ještě není vybraná: middleware neví, který handler poběží
    log("2", f"middleware inner →   route={request.scope.get('route')} path_params={request.path_params}")
    response = await call_next(request)
    route = getattr(request.scope.get("route"), "path", None)
    log("8", f"middleware inner ←   {response.status_code}, route={route}")
    return response


app.add_middleware(OuterMiddleware)  # registrovaný POSLEDNÍ → vnější


@app.exception_handler(OutOfStockError)
async def on_out_of_stock(request: Request, exc: OutOfStockError) -> JSONResponse:
    log("E", "exception handler OutOfStockError → 409")
    return JSONResponse({"error": str(exc)}, status_code=409)


@app.exception_handler(RequestValidationError)
async def on_validation(request: Request, exc: RequestValidationError) -> JSONResponse:
    log("E", "exception handler RequestValidationError → 422")
    first = exc.errors()[0]
    return JSONResponse({"error": f"{'.'.join(map(str, first['loc']))}: {first['msg']}"}, status_code=422)


if __name__ == "__main__":
    client = TestClient(app)
    calls: list[tuple[str, str, dict[str, object] | None, dict[str, str]]] = [
        ("POST", "/orders", {"sku": "book", "qty": 2}, {}),
        ("POST", "/orders", {"sku": "book", "qty": 0}, {}),
        ("POST", "/orders", {"sku": "ghost", "qty": 1}, {}),
        ("POST", "/orders", {"sku": "book", "qty": 2}, {"X-Blocked": "1"}),
        ("GET", "/nope", None, {}),
    ]
    for method, path, body, headers in calls:
        print(f"\n{method} {path} {body or ''} {headers or ''}".rstrip())
        res = client.request(method, path, json=body, headers=headers)
        print(f"→ {res.status_code} {res.text}")

# Výstup:
#
# POST /orders {'sku': 'book', 'qty': 2}
#     1  middleware outer →
#     2  middleware inner →   route=None path_params={}
#     3  dependency app        FastAPI(dependencies=[...])
#     3  dependency router     APIRouter(dependencies=[...])
#     3  dependency route      @router.post(..., dependencies=[...])
#     3  dependency sub        (poddependency parametru — běží před ním)
#     3  dependency param      (parametr handleru)
#     4  yield dependency: před yield (otevři session)
#     5  validace těla (Pydantic)
#     6  handler (sku=book, qty=2)
#     7  response_model: validace a filtr výstupu
#     8  middleware inner ←   201, route=/orders
#     9  middleware outer ←  odpověď odchází klientovi (201)
#    10  background task (objednávka 1)
#    11  yield dependency: úklid po yield (zavři session)
#    12  middleware outer: aplikace doběhla
# → 201 {"id":1,"sku":"book"}
#
# POST /orders {'sku': 'book', 'qty': 0}
#     1  middleware outer →
#     2  middleware inner →   route=None path_params={}
#     3  dependency app        FastAPI(dependencies=[...])
#     3  dependency router     APIRouter(dependencies=[...])
#     3  dependency route      @router.post(..., dependencies=[...])
#     3  dependency sub        (poddependency parametru — běží před ním)
#     3  dependency param      (parametr handleru)
#     4  yield dependency: před yield (otevři session)
#     5  validace těla (Pydantic)
#    11  yield dependency: vidí výjimku RequestValidationError
#    11  yield dependency: úklid po yield (zavři session)
#     E  exception handler RequestValidationError → 422
#     8  middleware inner ←   422, route=/orders
#     9  middleware outer ←  odpověď odchází klientovi (422)
#    12  middleware outer: aplikace doběhla
# → 422 {"error":"body.qty: Input should be greater than 0"}
#
# POST /orders {'sku': 'ghost', 'qty': 1}
#     1  middleware outer →
#     2  middleware inner →   route=None path_params={}
#     3  dependency app        FastAPI(dependencies=[...])
#     3  dependency router     APIRouter(dependencies=[...])
#     3  dependency route      @router.post(..., dependencies=[...])
#     3  dependency sub        (poddependency parametru — běží před ním)
#     3  dependency param      (parametr handleru)
#     4  yield dependency: před yield (otevři session)
#     5  validace těla (Pydantic)
#     6  handler (sku=ghost, qty=1)
#    11  yield dependency: vidí výjimku OutOfStockError
#    11  yield dependency: úklid po yield (zavři session)
#     E  exception handler OutOfStockError → 409
#     8  middleware inner ←   409, route=/orders
#     9  middleware outer ←  odpověď odchází klientovi (409)
#    12  middleware outer: aplikace doběhla
# → 409 {"error":"ghost is out of stock"}
#
# POST /orders {'sku': 'book', 'qty': 2} {'X-Blocked': '1'}
#     1  middleware outer →
#     2  middleware inner →   route=None path_params={}
#     3  dependency app        FastAPI(dependencies=[...])
#     3  dependency router     APIRouter(dependencies=[...])
#     8  middleware inner ←   403, route=/orders
#     9  middleware outer ←  odpověď odchází klientovi (403)
#    12  middleware outer: aplikace doběhla
# → 403 {"detail":"blocked"}
#
# GET /nope
#     1  middleware outer →
#     2  middleware inner →   route=None path_params={}
#     8  middleware inner ←   404, route=None
#     9  middleware outer ←  odpověď odchází klientovi (404)
#    12  middleware outer: aplikace doběhla
# → 404 {"detail":"Not Found"}
#
# Všimni si:
# - vnější je middleware registrovaný jako POSLEDNÍ (add_middleware vkládá na začátek seznamu),
# - dependencies jdou app → router → route → parametry, poddependency před svým rodičem,
# - tělo se validuje až PO všech dependencies; při 422 handler vůbec neběží,
# - úspěch: odpověď odejde (9), teprve pak background task (10) a úklid yield dependency (11),
# - výjimka: úklid yield dependency proběhne PŘED exception handlerem, protože výjimka
#   stoupá zásobníkem zevnitř ven; background task se nenaplánoval, takže neběží,
# - odpověď z exception handleru projde oběma middlewary (řádky 8 a 9),
# - dependency, která hodí HTTPException, zastaví všechno za sebou (4. request),
# - 404 pro neznámou cestu: běží jen middleware, žádná dependency — ani ta na úrovni app.
