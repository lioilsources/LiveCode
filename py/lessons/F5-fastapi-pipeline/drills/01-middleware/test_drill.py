import re

import pytest
from fastapi.testclient import TestClient

from drill import app


@pytest.fixture
def client() -> TestClient:
    # raise_server_exceptions=False: nezachycená výjimka neproletí do testu,
    # dostaneš odpověď 500 — stejně jako skutečný klient
    return TestClient(app, raise_server_exceptions=False)


def test_incoming_request_id_is_echoed(client: TestClient) -> None:
    res = client.get("/ping", headers={"X-Request-ID": "abc-123"})
    assert res.status_code == 200
    assert res.json() == {"pong": True}
    assert res.headers["x-request-id"] == "abc-123"


def test_missing_request_id_is_generated(client: TestClient) -> None:
    res = client.get("/ping")
    assert res.status_code == 200
    # uuid4().hex (32 znaků) i str(uuid4()) (36 znaků s pomlčkami) projdou
    assert re.fullmatch(r"[0-9a-f-]{32,36}", res.headers["x-request-id"])


def test_two_requests_get_two_different_ids(client: TestClient) -> None:
    first = client.get("/ping").headers["x-request-id"]
    second = client.get("/ping").headers["x-request-id"]
    assert first != second, "id se generuje pro každý request, ne jednou při importu modulu"


def test_handler_reads_the_id_from_request_state(client: TestClient) -> None:
    res = client.get("/whoami", headers={"X-Request-ID": "xyz"})
    assert res.status_code == 200
    assert res.json() == {"request_id": "xyz"}


def test_middleware_runs_even_when_no_route_matches(client: TestClient) -> None:
    # middleware běží PŘED routingem: 404 z routeru jím projde taky
    res = client.get("/nope", headers={"X-Request-ID": "abc-404"})
    assert res.status_code == 404
    assert res.headers["x-request-id"] == "abc-404"


def test_unhandled_error_becomes_json_500(client: TestClient) -> None:
    res = client.get("/boom", headers={"X-Request-ID": "abc-500"})
    assert res.status_code == 500
    assert res.headers["content-type"].startswith("application/json"), (
        "holá 'Internal Server Error' (text/plain) = výjimku nikdo nechytil; "
        "catch_errors má vrátit JSONResponse"
    )
    assert res.json() == {"error": "internal", "request_id": "abc-500"}


def test_request_id_is_the_outer_middleware(client: TestClient) -> None:
    res = client.get("/boom", headers={"X-Request-ID": "abc-500"})
    assert res.status_code == 500
    assert res.headers.get("x-request-id") == "abc-500", (
        "odpověď z catch_errors neprošla přes request_id → máš je obráceně; "
        "vnější je middleware registrovaný jako POSLEDNÍ"
    )
