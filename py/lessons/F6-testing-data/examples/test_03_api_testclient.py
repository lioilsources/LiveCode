# EXAMPLE 03 — testování FastAPI: create_app(), TestClient, dependency_overrides, async klient
#              přes ASGITransport a MockTransport pro odchozí HTTP volání
#
#   uv run pytest lessons/F6-testing-data/examples/test_03_api_testclient.py
#
# Obdoba Go `httptest.NewRecorder()` + `handler.ServeHTTP` a Nest `createTestingModule` + supertest:
# celá aplikace včetně validace, dependencies a chybových odpovědí, ale v procesu a bez portu.

import asyncio
from collections.abc import AsyncIterator, Iterator
from contextlib import asynccontextmanager
from typing import Annotated

import httpx2
import pytest
from fastapi import APIRouter, Depends, FastAPI, Header, HTTPException, Request, Response
from fastapi.testclient import TestClient
from pydantic import BaseModel, Field

RATES_URL = "https://rates.example"

# --- „produkční" kód ------------------------------------------------------------


class ItemIn(BaseModel):
    name: str = Field(min_length=1, max_length=50)
    price_czk: int = Field(gt=0)


class Item(ItemIn):
    id: int


class ItemRepository:
    """In-memory úložiště. Stav patří INSTANCI, ne modulu."""

    def __init__(self) -> None:
        self._rows: dict[int, Item] = {}

    def add(self, data: ItemIn) -> Item:
        item = Item(id=len(self._rows) + 1, **data.model_dump())
        self._rows[item.id] = item
        return item

    def get(self, item_id: int) -> Item | None:
        return self._rows.get(item_id)


class RatesClient:
    """Odchozí HTTP volání na cizí službu s kurzy."""

    def __init__(self, http: httpx2.AsyncClient) -> None:
        self._http = http

    async def czk_per(self, currency: str) -> float:
        res = await self._http.get(f"/rates/{currency}")
        res.raise_for_status()
        return float(res.json()["czk"])


def get_repo(request: Request) -> ItemRepository:
    repo: ItemRepository = request.app.state.repo
    return repo


def get_rates(request: Request) -> RatesClient:
    rates: RatesClient = request.app.state.rates  # nastaví lifespan
    return rates


def get_current_user(x_api_key: Annotated[str | None, Header()] = None) -> str:
    if x_api_key != "s3cret":
        raise HTTPException(status_code=401, detail="invalid api key")
    return "admin"


type RepoDep = Annotated[ItemRepository, Depends(get_repo)]

router = APIRouter()


@router.post("/items", status_code=201, dependencies=[Depends(get_current_user)])
async def create_item(data: ItemIn, repo: RepoDep, response: Response) -> Item:
    item = repo.add(data)
    response.headers["Location"] = f"/items/{item.id}"
    return item


@router.get("/items/{item_id}")
async def get_item(item_id: int, repo: RepoDep) -> Item:
    item = repo.get(item_id)
    if item is None:
        raise HTTPException(status_code=404, detail=f"item {item_id} not found")
    return item


@router.get("/items/{item_id}/price")
async def get_price(
    item_id: int, currency: str, repo: RepoDep, rates: Annotated[RatesClient, Depends(get_rates)]
) -> dict[str, str | float]:
    item = repo.get(item_id)
    if item is None:
        raise HTTPException(status_code=404, detail=f"item {item_id} not found")
    try:
        rate = await rates.czk_per(currency)
    except httpx2.HTTPError as exc:  # 5xx z raise_for_status i timeout/spojení
        raise HTTPException(status_code=502, detail="rates service unavailable") from exc
    return {"currency": currency, "amount": round(item.price_czk / rate, 2)}


def create_app(rates_transport: httpx2.AsyncBaseTransport | None = None) -> FastAPI:
    """App factory: každé volání = nová app s vlastním stavem. `rates_transport` je šev pro testy."""

    @asynccontextmanager
    async def lifespan(app: FastAPI) -> AsyncIterator[None]:
        async with httpx2.AsyncClient(base_url=RATES_URL, transport=rates_transport, timeout=2.0) as http:
            app.state.rates = RatesClient(http)  # startup
            yield
        # shutdown: `async with` klienta zavřel

    app = FastAPI(lifespan=lifespan)
    app.state.repo = ItemRepository()
    app.include_router(router)
    return app


# --- testy: fixtures --------------------------------------------------------------

PEN = {"name": "pen", "price_czk": 50}


def rates_stub(request: httpx2.Request) -> httpx2.Response:
    """Hraje cizí službu: EUR zná, na GBP nestihne odpovědět, jinak vrací 503."""
    if request.url.path == "/rates/EUR":
        return httpx2.Response(200, json={"czk": 25.0})
    if request.url.path == "/rates/GBP":
        raise httpx2.ReadTimeout("too slow", request=request)
    return httpx2.Response(503, json={"error": "down"})


def new_app() -> FastAPI:
    return create_app(rates_transport=httpx2.MockTransport(rates_stub))  # žádný test nesmí na síť


@pytest.fixture
def app() -> Iterator[FastAPI]:
    application = new_app()  # čerstvá app = čerstvý stav
    application.dependency_overrides[get_current_user] = lambda: "tester"  # auth se testuje zvlášť
    yield application
    application.dependency_overrides.clear()  # u čerstvé app pojistka, u sdílené nutnost


@pytest.fixture
def client(app: FastAPI) -> Iterator[TestClient]:
    with TestClient(app) as test_client:  # `with` spustí lifespan: startup … test … shutdown
        yield test_client


@pytest.fixture
async def aclient(app: FastAPI) -> AsyncIterator[httpx2.AsyncClient]:
    transport = httpx2.ASGITransport(app=app)  # volá app přímo ve stejném event loopu
    async with app.router.lifespan_context(app):  # ⚠️ ASGITransport lifespan sám nespustí
        async with httpx2.AsyncClient(transport=transport, base_url="http://test") as async_client:
            yield async_client


# --- 1) status + tělo + hlavičky -----------------------------------------------------


def test_post_returns_201_with_body_and_location(client: TestClient) -> None:
    res = client.post("/items", json=PEN)

    assert res.status_code == 201
    assert res.json() == {"id": 1, "name": "pen", "price_czk": 50}
    assert res.headers["location"] == "/items/1"  # jména hlaviček jsou case-insensitive


def test_unknown_item_is_404_with_a_detail(client: TestClient) -> None:
    res = client.get("/items/99")

    assert res.status_code == 404
    assert res.json() == {"detail": "item 99 not found"}


@pytest.mark.parametrize(
    ("body", "bad_field"),
    [
        ({"price_czk": 50}, "name"),
        ({"name": "", "price_czk": 50}, "name"),
        ({"name": "pen", "price_czk": 0}, "price_czk"),
        ({"name": "pen", "price_czk": "abc"}, "price_czk"),
    ],
    ids=["missing-name", "empty-name", "zero-price", "price-not-a-number"],
)
def test_invalid_body_is_422_and_names_the_field(client: TestClient, body: dict[str, object], bad_field: str) -> None:
    res = client.post("/items", json=body)

    assert res.status_code == 422
    assert [error["loc"] for error in res.json()["detail"]] == [["body", bad_field]]


# --- 2) dependency_overrides ----------------------------------------------------------


def test_real_auth_without_the_override() -> None:
    with TestClient(new_app()) as plain:  # žádný override → platí skutečný get_current_user
        assert plain.post("/items", json=PEN).status_code == 401
        assert plain.post("/items", json=PEN, headers={"X-API-Key": "s3cret"}).status_code == 201


def test_override_swaps_the_repository(app: FastAPI, client: TestClient) -> None:
    seeded = ItemRepository()
    seeded.add(ItemIn(name="book", price_czk=300))
    app.dependency_overrides[get_repo] = lambda: seeded  # klíč = funkce z Depends(...), ne string

    assert client.get("/items/1").json() == {"id": 1, "name": "book", "price_czk": 300}


def test_overrides_and_state_stay_on_a_shared_app() -> None:
    shared = new_app()  # představ si modulové `app = FastAPI()`, které sdílí všechny testy
    shared.dependency_overrides[get_current_user] = lambda: "tester"
    with TestClient(shared) as first:
        assert first.post("/items", json=PEN).json()["id"] == 1

    with TestClient(shared) as second:  # „další test": nic nepřepsal, nic nevytvořil…
        res = second.post("/items", json=PEN)
    assert res.status_code == 201  # …a auth je pořád vypnutý 🧨
    assert res.json()["id"] == 2  # …a vidí data z minulého testu 🧨

    shared.dependency_overrides.clear()
    with TestClient(shared) as third:
        assert third.post("/items", json=PEN).status_code == 401


def test_each_app_from_the_factory_has_its_own_state(client: TestClient) -> None:
    client.post("/items", json=PEN)

    with TestClient(new_app()) as other:
        assert other.get("/items/1").status_code == 404  # jiná app o tom itemu neví
    assert client.get("/items/1").status_code == 200


# --- 3) lifespan -----------------------------------------------------------------------


def test_without_with_the_lifespan_never_runs(app: FastAPI) -> None:
    app.state.repo.add(ItemIn(name="pen", price_czk=50))
    no_lifespan = TestClient(app)  # bez `with` 🧨

    with pytest.raises(AttributeError, match="rates"):  # app.state.rates nikdo nenastavil
        no_lifespan.get("/items/1/price", params={"currency": "EUR"})


# --- 4) odchozí HTTP přes MockTransport ----------------------------------------------------


def test_price_uses_the_rate_from_the_stubbed_upstream(client: TestClient) -> None:
    client.post("/items", json={"name": "book", "price_czk": 300})

    res = client.get("/items/1/price", params={"currency": "EUR"})

    assert res.status_code == 200
    assert res.json() == {"currency": "EUR", "amount": 12.0}


@pytest.mark.parametrize("currency", ["USD", "GBP"], ids=["upstream-503", "upstream-timeout"])
def test_upstream_failure_becomes_502(client: TestClient, currency: str) -> None:
    client.post("/items", json=PEN)

    res = client.get("/items/1/price", params={"currency": currency})

    assert res.status_code == 502
    assert res.json() == {"detail": "rates service unavailable"}


async def test_rates_client_sends_the_expected_request() -> None:
    seen: list[httpx2.Request] = []

    def handler(request: httpx2.Request) -> httpx2.Response:
        seen.append(request)
        return httpx2.Response(200, json={"czk": 25.0})

    async with httpx2.AsyncClient(transport=httpx2.MockTransport(handler), base_url=RATES_URL) as http:
        assert await RatesClient(http).czk_per("EUR") == 25.0

    assert [(r.method, str(r.url)) for r in seen] == [("GET", "https://rates.example/rates/EUR")]


async def test_rates_client_raises_on_5xx() -> None:
    async with httpx2.AsyncClient(transport=httpx2.MockTransport(rates_stub), base_url=RATES_URL) as http:
        with pytest.raises(httpx2.HTTPStatusError) as excinfo:
            await RatesClient(http).czk_per("USD")

    assert excinfo.value.response.status_code == 503


# --- 5) async klient: když test sám potřebuje `await` ---------------------------------------


async def test_async_client_fires_requests_concurrently(aclient: httpx2.AsyncClient) -> None:
    responses = await asyncio.gather(
        *(aclient.post("/items", json={"name": f"item-{i}", "price_czk": 10}) for i in range(5))
    )

    assert [r.status_code for r in responses] == [201] * 5
    assert sorted(r.json()["id"] for r in responses) == [1, 2, 3, 4, 5]  # žádné id dvakrát


async def test_async_client_and_lifespan_share_the_loop(aclient: httpx2.AsyncClient) -> None:
    await aclient.post("/items", json={"name": "book", "price_czk": 300})

    res = await aclient.get("/items/1/price", params={"currency": "EUR"})

    assert res.json() == {"currency": "EUR", "amount": 12.0}
