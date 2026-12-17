import pytest
from fastapi.testclient import TestClient

from drill import app, pagination

client = TestClient(app)

ROUTES = [("/users", "user", 45), ("/orders", "order", 7)]


@pytest.mark.parametrize(("path", "prefix", "total"), ROUTES)
def test_defaults_are_limit_20_offset_0(path: str, prefix: str, total: int) -> None:
    res = client.get(path)
    assert res.status_code == 200
    body = res.json()
    assert body["limit"] == 20
    assert body["offset"] == 0
    assert body["total"] == total
    assert body["items"] == [f"{prefix}-{i}" for i in range(1, min(total, 20) + 1)]


def test_limit_and_offset_cut_a_window() -> None:
    res = client.get("/users", params={"limit": 5, "offset": 40})
    assert res.status_code == 200
    assert res.json() == {
        "items": ["user-41", "user-42", "user-43", "user-44", "user-45"],
        "total": 45,
        "limit": 5,
        "offset": 40,
    }


def test_last_page_may_be_shorter_than_limit() -> None:
    res = client.get("/orders", params={"limit": 3, "offset": 6})
    assert res.json()["items"] == ["order-7"]
    assert res.json()["total"] == 7


def test_offset_past_the_end_is_an_empty_page_not_an_error() -> None:
    res = client.get("/orders", params={"offset": 100})
    assert res.status_code == 200
    assert res.json()["items"] == []
    assert res.json()["total"] == 7


@pytest.mark.parametrize("path", ["/users", "/orders"])
@pytest.mark.parametrize(
    ("param", "value"),
    [("limit", "0"), ("limit", "101"), ("limit", "abc"), ("offset", "-1")],
)
def test_out_of_range_is_422_on_both_routes(path: str, param: str, value: str) -> None:
    res = client.get(path, params={param: value})
    assert res.status_code == 422, (
        f"{param}={value} má skončit 422 na obou routách; tiché oříznutí (min/max) "
        "nebo validace jen v jedné routě neprojde"
    )
    # chyba říká, KDE je problém: ["query", "limit"]
    assert res.json()["detail"][0]["loc"] == ["query", param]


@pytest.mark.parametrize("limit", [1, 100])
def test_bounds_are_inclusive(limit: int) -> None:
    res = client.get("/users", params={"limit": limit})
    assert res.status_code == 200
    assert len(res.json()["items"]) == min(limit, 45)


def test_dependency_is_a_plain_function_you_can_call() -> None:
    # S `Annotated[int, Query(...)] = 20` je default obyčejný int. Ve starém stylu
    # `limit: int = Query(20, ge=1)` by tady v limit seděl objekt Query, ne 20.
    page = pagination()
    assert (page.limit, page.offset) == (20, 0)
    page = pagination(limit=5, offset=10)
    assert (page.limit, page.offset) == (5, 10)
