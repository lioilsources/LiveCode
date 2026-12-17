"""Drill 03 — validace query parametrů. Appka nemá stav, stačí modulové `app`."""

import pytest
from fastapi.testclient import TestClient

from drill import app

client = TestClient(app)


def test_defaults_are_applied() -> None:
    res = client.get("/search", params={"q": "dune"})
    assert res.status_code == 200
    assert res.json() == {"q": "dune", "limit": 20, "offset": 0, "sort": "asc", "tags": []}


def test_values_arrive_converted_to_declared_types() -> None:
    res = client.get("/search?q=dune&limit=5&offset=10&sort=desc&tag=scifi&tag=classic")
    assert res.status_code == 200
    # limit je int 5, ne string "5"; opakovaný tag je seznam
    assert res.json() == {"q": "dune", "limit": 5, "offset": 10, "sort": "desc", "tags": ["scifi", "classic"]}


@pytest.mark.parametrize(
    "query",
    ["q=ab", f"q={'x' * 50}", "q=dune&limit=1", "q=dune&limit=100", "q=dune&offset=0"],
)
def test_boundary_values_are_accepted(query: str) -> None:
    assert client.get(f"/search?{query}").status_code == 200, "hranice jsou včetně: ge / le, ne gt / lt"


@pytest.mark.parametrize(
    ("query", "field"),
    [
        ("", "q"),  # chybí povinný parametr
        ("q=a", "q"),
        (f"q={'x' * 51}", "q"),
        ("q=dune&limit=0", "limit"),
        ("q=dune&limit=101", "limit"),
        ("q=dune&limit=ten", "limit"),
        ("q=dune&offset=-1", "offset"),
        ("q=dune&sort=up", "sort"),
    ],
)
def test_invalid_query_is_422_and_names_the_field(query: str, field: str) -> None:
    res = client.get(f"/search?{query}")
    assert res.status_code == 422, "validaci nech na FastAPI; ruční HTTPException(400) sem nepatří"
    assert res.json()["detail"][0]["loc"] == ["query", field]


def test_all_errors_are_reported_at_once() -> None:
    res = client.get("/search?q=a&limit=0&sort=up")
    assert res.status_code == 422
    assert sorted(err["loc"][1] for err in res.json()["detail"]) == ["limit", "q", "sort"]
