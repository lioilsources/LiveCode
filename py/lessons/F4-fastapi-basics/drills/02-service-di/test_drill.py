"""Drill 02 — service přes Depends.

Appka má stav, proto si každý test staví čerstvou přes `create_app()`.
Modulové `app` s modulovým počítadlem by si hodnotu neslo z testu do testu.
"""

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

from drill import CounterService, create_app, get_counter


@pytest.fixture
def app() -> FastAPI:
    return create_app()


@pytest.fixture
def client(app: FastAPI) -> TestClient:
    return TestClient(app)


def test_service_works_without_http() -> None:
    svc = CounterService()
    assert svc.get() == 0
    assert svc.inc() == 1
    assert svc.inc() == 2
    assert svc.get() == 2


def test_state_is_shared_between_requests(client: TestClient) -> None:
    # `Depends(CounterService)` by vyrobil novou instanci na každý request → pořád 1
    assert client.get("/counter").json() == {"value": 0}
    assert client.post("/counter/inc").json() == {"value": 1}
    assert client.post("/counter/inc").json() == {"value": 2}
    assert client.get("/counter").json() == {"value": 2}


def test_routes_use_the_instance_stored_in_app_state(app: FastAPI, client: TestClient) -> None:
    assert isinstance(app.state.counter, CounterService)
    app.state.counter.inc()
    assert client.get("/counter").json() == {"value": 1}


def test_each_app_has_its_own_service() -> None:
    first, second = TestClient(create_app()), TestClient(create_app())
    first.post("/counter/inc")
    assert second.get("/counter").json() == {"value": 0}, "globální singleton prosakuje mezi appkami i testy"


def test_dependency_can_be_overridden(app: FastAPI, client: TestClient) -> None:
    class FakeCounter:
        def get(self) -> int:
            return 41

        def inc(self) -> int:
            return 42

    fake = FakeCounter()
    app.dependency_overrides[get_counter] = lambda: fake
    assert client.get("/counter").json() == {"value": 41}, "routa musí brát service přes Depends(get_counter)"
    assert client.post("/counter/inc").json() == {"value": 42}

    app.dependency_overrides.clear()
    assert client.get("/counter").json() == {"value": 0}
