import pytest
from fastapi.testclient import TestClient
from pydantic import ValidationError

from drill import ListQuery, app


@pytest.fixture
def client() -> TestClient:
    return TestClient(app)


def test_defaults(client: TestClient) -> None:
    res = client.get("/items")

    assert res.status_code == 200
    assert res.json() == {"page": 1, "size": 20, "sort": "name", "q": None}


def test_strings_from_the_url_become_typed_values(client: TestClient) -> None:
    res = client.get("/items?page=3&size=50&sort=-price&q=pen")

    assert res.status_code == 200
    assert res.json() == {"page": 3, "size": 50, "sort": "-price", "q": "pen"}  # 3, ne "3"


@pytest.mark.parametrize("query", ["size=1", "size=100", "sort=price", "q=x", "q=" + "x" * 50])
def test_boundary_values_are_accepted(client: TestClient, query: str) -> None:
    assert client.get(f"/items?{query}").status_code == 200


@pytest.mark.parametrize(
    ("query", "bad_param"),
    [
        ("page=0", "page"),
        ("page=-1", "page"),
        ("page=abc", "page"),
        ("page=1.5", "page"),
        ("size=0", "size"),
        ("size=101", "size"),
        ("sort=password", "sort"),
        ("sort=NAME", "sort"),
        ("q=", "q"),
        ("q=" + "x" * 51, "q"),
        ("foo=bar", "foo"),
    ],
    ids=[
        "page-zero",
        "page-negative",
        "page-not-a-number",
        "page-float",
        "size-zero",
        "size-over-max",
        "sort-not-whitelisted",
        "sort-wrong-case",
        "q-empty",
        "q-too-long",
        "unknown-param",
    ],
)
def test_invalid_query_is_422_and_names_the_parameter(client: TestClient, query: str, bad_param: str) -> None:
    res = client.get(f"/items?{query}")

    assert res.status_code == 422
    assert [error["loc"] for error in res.json()["detail"]] == [["query", bad_param]]


def test_the_model_can_be_tested_without_http() -> None:
    assert ListQuery().model_dump() == {"page": 1, "size": 20, "sort": "name", "q": None}
    with pytest.raises(ValidationError):
        ListQuery(size=101)
    with pytest.raises(ValidationError):
        ListQuery.model_validate({"sort": "password"})
    with pytest.raises(ValidationError):
        ListQuery.model_validate({"foo": "bar"})
