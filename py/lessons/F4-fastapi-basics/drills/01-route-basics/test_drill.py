"""Drill 01 — path operations. Appka nemá stav, proto stačí modulové `app`."""

from fastapi.testclient import TestClient

from drill import app

client = TestClient(app)


def test_health_returns_ok() -> None:
    res = client.get("/health")
    assert res.status_code == 200
    assert res.json() == {"status": "ok"}


def test_path_param_is_converted_to_int() -> None:
    res = client.get("/items/21")
    assert res.status_code == 200
    # bez hintu `item_id: int` dostaneš str a "21" * 2 == "2121"
    assert res.json() == {"id": 21, "double": 42, "q": None}


def test_non_numeric_id_is_rejected_before_the_handler() -> None:
    res = client.get("/items/abc")
    assert res.status_code == 422, "chyba validace je ve FastAPI 422, ne 400"
    assert res.json()["detail"][0]["loc"] == ["path", "item_id"]


def test_optional_query_param() -> None:
    res = client.get("/items/21", params={"q": "dune"})
    assert res.status_code == 200
    assert res.json() == {"id": 21, "double": 42, "q": "dune"}


def test_static_route_is_not_swallowed_by_the_param_route() -> None:
    res = client.get("/items/count")
    assert res.status_code == 200, "routy se zkouší shora: /items/count patří NAD /items/{item_id}"
    assert res.json() == {"count": 0}
