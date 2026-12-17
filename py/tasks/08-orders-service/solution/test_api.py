"""API testy přes TestClient: skutečný OrdersService + InMemoryInventory, čerstvá aplikace na test."""

import itertools
from datetime import UTC, datetime
from typing import Any

import httpx2
import pytest
from fastapi.testclient import TestClient

from inventory import InMemoryInventory
from main import create_app
from service import OrdersService

STOCK = {"A": 10, "B": 5, "C": 0}
PRICES = {"A": 250, "B": 1000, "C": 99}
NOW = datetime(2026, 1, 5, 12, 0, tzinfo=UTC)


def build_client(inventory: InMemoryInventory, *, raise_server_exceptions: bool = True) -> TestClient:
    ids = (f"ord-{n}" for n in itertools.count(1))
    service = OrdersService(inventory, clock=lambda: NOW, new_id=lambda: next(ids))
    return TestClient(create_app(service), raise_server_exceptions=raise_server_exceptions)


@pytest.fixture
def inventory() -> InMemoryInventory:
    return InMemoryInventory(stock=STOCK, prices=PRICES)


@pytest.fixture
def client(inventory: InMemoryInventory) -> TestClient:
    return build_client(inventory)


def order(client: TestClient, items: Any) -> httpx2.Response:
    return client.post("/orders", json={"items": items})


def assert_error(response: httpx2.Response, status: int, code: str) -> None:
    """Jeden tvar pro všechny doménové chyby: {"error": {"code": …, "message": …}}."""
    assert response.status_code == status
    body = response.json()
    assert set(body) == {"error"}
    assert set(body["error"]) == {"code", "message"}
    assert body["error"]["code"] == code
    assert isinstance(body["error"]["message"], str) and body["error"]["message"]


# --- POST /orders -----------------------------------------------------------------


def test_create_order_reserves_stock_and_returns_201(
    client: TestClient, inventory: InMemoryInventory
) -> None:
    response = order(client, [{"sku": "A", "qty": 3}, {"sku": "B", "qty": 2}])

    assert response.status_code == 201, "FastAPI dává POSTu 200, pokud neřekneš jinak"
    assert response.json() == {
        "id": "ord-1",
        "items": [{"sku": "A", "qty": 3}, {"sku": "B", "qty": 2}],
        "total_cents": 2750,
        "status": "reserved",
        "created_at": "2026-01-05T12:00:00Z",
    }
    assert inventory.stock == {"A": 7, "B": 3, "C": 0}


def test_out_of_stock_is_409_and_nothing_stays_reserved(
    client: TestClient, inventory: InMemoryInventory
) -> None:
    response = order(client, [{"sku": "A", "qty": 3}, {"sku": "B", "qty": 6}])

    assert_error(response, 409, "out_of_stock")
    assert "B" in response.json()["error"]["message"]
    assert inventory.stock == STOCK, "A se zarezervovalo dřív, než B selhalo, a musí se vrátit"


def test_unknown_sku_is_422_and_nothing_stays_reserved(
    client: TestClient, inventory: InMemoryInventory
) -> None:
    response = order(client, [{"sku": "A", "qty": 1}, {"sku": "NOPE", "qty": 1}])

    assert_error(response, 422, "unknown_sku")
    assert inventory.stock == STOCK


def test_duplicate_sku_is_a_domain_rule_422(client: TestClient, inventory: InMemoryInventory) -> None:
    # Tvar requestu je v pořádku, Pydantic ho pustí. Odmítne ho až service (InvalidOrder).
    response = order(client, [{"sku": "A", "qty": 1}, {"sku": "A", "qty": 2}])

    assert_error(response, 422, "invalid_order")
    assert inventory.stock == STOCK


@pytest.mark.parametrize(
    "body",
    [
        pytest.param({}, id="no items field"),
        pytest.param({"items": []}, id="empty items"),
        pytest.param({"items": "A"}, id="items not a list"),
        pytest.param({"items": [{"sku": "A", "qty": 0}]}, id="qty 0"),
        pytest.param({"items": [{"sku": "A", "qty": 1.5}]}, id="qty not an integer"),
        pytest.param({"items": [{"sku": "A", "qty": "2"}]}, id="qty as string"),
        pytest.param({"items": [{"sku": "A", "qty": True}]}, id="qty as bool"),
        pytest.param({"items": [{"qty": 1}]}, id="missing sku"),
        pytest.param({"items": [{"sku": "", "qty": 1}]}, id="empty sku"),
        pytest.param({"items": [{"sku": "A", "qty": 1, "price": 5}]}, id="unknown nested field"),
        pytest.param({"items": [{"sku": "A", "qty": 1}], "coupon": "X"}, id="unknown top-level field"),
    ],
)
def test_request_validation_is_422_and_touches_nothing(
    client: TestClient, inventory: InMemoryInventory, body: dict[str, Any]
) -> None:
    response = client.post("/orders", json=body)

    assert response.status_code == 422
    assert inventory.stock == STOCK


# --- GET /orders/{id} -------------------------------------------------------------


def test_get_order_returns_what_was_created(client: TestClient) -> None:
    created = order(client, [{"sku": "A", "qty": 1}]).json()

    response = client.get(f"/orders/{created['id']}")

    assert response.status_code == 200
    assert response.json() == created


def test_get_unknown_order_is_404_in_the_same_error_shape(client: TestClient) -> None:
    response = client.get("/orders/does-not-exist")

    assert_error(response, 404, "order_not_found")


# --- POST /orders/{id}/cancel -----------------------------------------------------


def test_cancel_returns_stock_and_a_second_cancel_changes_nothing(
    client: TestClient, inventory: InMemoryInventory
) -> None:
    created = order(client, [{"sku": "A", "qty": 4}, {"sku": "B", "qty": 5}]).json()
    assert inventory.stock == {"A": 6, "B": 0, "C": 0}

    first = client.post(f"/orders/{created['id']}/cancel")

    assert first.status_code == 200, "akce, nic nevzniká: 200, ne 201"
    assert first.json() == {**created, "status": "cancelled"}
    assert inventory.stock == STOCK

    second = client.post(f"/orders/{created['id']}/cancel")

    assert second.status_code == 200
    assert second.json()["status"] == "cancelled"
    assert inventory.stock == STOCK, "idempotentní: zboží se nevrací podruhé"
    assert client.get(f"/orders/{created['id']}").json()["status"] == "cancelled"


def test_cancel_unknown_order_is_404(client: TestClient) -> None:
    response = client.post("/orders/nope/cancel")

    assert_error(response, 404, "order_not_found")


# --- co doménový handler chytat NEMÁ ----------------------------------------------


def test_unknown_route_keeps_the_framework_default(client: TestClient) -> None:
    response = client.get("/no-such-route")

    assert response.status_code == 404
    assert response.json() == {"detail": "Not Found"}


class BrokenInventory(InMemoryInventory):
    async def reserve(self, sku: str, qty: int) -> None:
        raise RuntimeError("connection to the inventory lost")


def test_infrastructure_failure_is_500_not_a_domain_error() -> None:
    # raise_server_exceptions=False: TestClient chybu nepřehodí do testu a vrátí
    # odpověď, kterou by dostal skutečný klient.
    client = build_client(BrokenInventory(stock=STOCK, prices=PRICES), raise_server_exceptions=False)

    response = order(client, [{"sku": "A", "qty": 1}])

    # `except Exception` / handler na Exception, který ze všeho udělá 4xx, zamaskuje bug.
    assert response.status_code == 500
