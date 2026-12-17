from collections.abc import Iterator
from datetime import datetime
from typing import Any
from uuid import UUID

import pytest
from fastapi.testclient import TestClient

from main import create_app

MISSING_ID = "00000000-0000-4000-8000-000000000000"


@pytest.fixture
def client() -> Iterator[TestClient]:
    # Nová aplikace pro každý test → čistý in-memory stav.
    # `with` pustí i lifespan, kdyby sis úložiště zakládal tam.
    with TestClient(create_app()) as test_client:
        yield test_client


def create(client: TestClient, **body: Any) -> dict[str, Any]:
    res = client.post("/todos", json=body)
    assert res.status_code == 201, res.text
    todo: dict[str, Any] = res.json()
    return todo


def list_titles(client: TestClient, **params: Any) -> list[str]:
    res = client.get("/todos", params=params)
    assert res.status_code == 200, res.text
    return [todo["title"] for todo in res.json()]


# --- POST /todos ----------------------------------------------------------------


def test_create_returns_201_and_the_todo_with_defaults(client: TestClient) -> None:
    res = client.post("/todos", json={"title": "Write tests"})

    assert res.status_code == 201
    body = res.json()
    assert set(body) == {"id", "title", "description", "done", "created_at", "updated_at"}
    assert body["title"] == "Write tests"
    assert body["description"] is None
    assert body["done"] is False
    assert UUID(body["id"])
    created_at = datetime.fromisoformat(body["created_at"])
    assert created_at.tzinfo is not None, "čas v API vždycky s časovou zónou: datetime.now(UTC)"


def test_create_accepts_description_and_done(client: TestClient) -> None:
    todo = create(client, title="A", description="d", done=True)

    assert (todo["title"], todo["description"], todo["done"]) == ("A", "d", True)


def test_create_strips_whitespace_around_title(client: TestClient) -> None:
    assert create(client, title="  Write tests \n")["title"] == "Write tests"


@pytest.mark.parametrize(
    "body",
    [
        pytest.param({}, id="missing title"),
        pytest.param({"title": ""}, id="empty title"),
        pytest.param({"title": "   "}, id="whitespace-only title"),
        pytest.param({"title": "x" * 201}, id="title too long"),
        pytest.param({"title": 42}, id="title not a string"),
        pytest.param({"title": None}, id="null title"),
        pytest.param({"title": "A", "description": "d" * 1001}, id="description too long"),
        pytest.param({"title": "A", "done": "nope"}, id="done not a bool"),
        pytest.param({"title": "A", "is_admin": True}, id="unknown field"),
    ],
)
def test_create_rejects_invalid_body_with_422(client: TestClient, body: dict[str, Any]) -> None:
    res = client.post("/todos", json=body)

    assert res.status_code == 422, "FastAPI validuje na 422, ne na 400 jako Nest"
    assert client.get("/todos").json() == [], "odmítnutý request nesmí nic uložit"


def test_title_length_is_checked_after_stripping(client: TestClient) -> None:
    assert create(client, title="x" * 200)["title"] == "x" * 200
    assert create(client, title="  " + "y" * 200 + "  ")["title"] == "y" * 200


def test_validation_error_names_the_offending_field(client: TestClient) -> None:
    res = client.post("/todos", json={})

    assert res.status_code == 422
    assert [error["loc"] for error in res.json()["detail"]] == [["body", "title"]]


def test_each_todo_gets_its_own_id(client: TestClient) -> None:
    assert create(client, title="same")["id"] != create(client, title="same")["id"]


# --- GET /todos -------------------------------------------------------------------


def test_list_is_empty_initially(client: TestClient) -> None:
    res = client.get("/todos")

    assert res.status_code == 200
    assert res.json() == []


def test_list_returns_todos_in_creation_order(client: TestClient) -> None:
    for title in ["a", "b", "c"]:
        create(client, title=title)

    assert list_titles(client) == ["a", "b", "c"]


def test_list_filters_by_done(client: TestClient) -> None:
    create(client, title="a")
    create(client, title="b", done=True)
    create(client, title="c", done=True)

    assert list_titles(client, done="true") == ["b", "c"]
    # `if done:` místo `if done is not None:` tady vrátí všechny tři.
    assert list_titles(client, done="false") == ["a"]


def test_list_paginates_with_limit_and_offset(client: TestClient) -> None:
    for title in ["a", "b", "c", "d", "e"]:
        create(client, title=title)

    assert list_titles(client, limit=2) == ["a", "b"]
    assert list_titles(client, limit=2, offset=2) == ["c", "d"]
    assert list_titles(client, offset=4) == ["e"]
    assert list_titles(client, offset=10) == []


def test_list_filters_first_and_paginates_second(client: TestClient) -> None:
    for title, done in [("a", True), ("b", False), ("c", True), ("d", False), ("e", True)]:
        create(client, title=title, done=done)

    assert list_titles(client, done="true", limit=2, offset=1) == ["c", "e"]


def test_list_has_a_default_page_size_of_50(client: TestClient) -> None:
    for i in range(51):
        create(client, title=f"todo {i}")

    assert len(list_titles(client)) == 50, "seznam bez limitu se z API nevrací"
    assert len(list_titles(client, limit=100)) == 51


@pytest.mark.parametrize(
    "params",
    [{"done": "maybe"}, {"limit": 0}, {"limit": 101}, {"limit": "abc"}, {"offset": -1}],
    ids=lambda params: "&".join(f"{k}={v}" for k, v in params.items()),
)
def test_list_rejects_invalid_query_with_422(client: TestClient, params: dict[str, Any]) -> None:
    assert client.get("/todos", params=params).status_code == 422


# --- GET /todos/{todo_id} ---------------------------------------------------------


def test_get_returns_the_todo(client: TestClient) -> None:
    todo = create(client, title="a", description="d")

    res = client.get(f"/todos/{todo['id']}")

    assert res.status_code == 200
    assert res.json() == todo


def test_get_unknown_id_is_404(client: TestClient) -> None:
    create(client, title="a")

    res = client.get(f"/todos/{MISSING_ID}")

    assert res.status_code == 404
    assert "detail" in res.json()


def test_get_malformed_id_is_422(client: TestClient) -> None:
    assert client.get("/todos/not-a-uuid").status_code == 422


# --- PATCH /todos/{todo_id} -------------------------------------------------------


def test_patch_changes_only_the_sent_fields(client: TestClient) -> None:
    todo = create(client, title="keep me", description="d")

    res = client.patch(f"/todos/{todo['id']}", json={"done": True})

    assert res.status_code == 200
    patched = res.json()
    # Holé model_dump() by sem dostalo title=None a description=None.
    assert patched == {**todo, "done": True, "updated_at": patched["updated_at"]}
    assert client.get(f"/todos/{todo['id']}").json() == patched, "změna se má uložit"


def test_patch_with_explicit_null_clears_description(client: TestClient) -> None:
    todo = create(client, title="a", description="d")

    res = client.patch(f"/todos/{todo['id']}", json={"description": None})

    # „Neposláno" a „posláno null" jsou dvě různé věci: exclude_unset, ne exclude_none.
    assert res.status_code == 200
    assert res.json()["description"] is None
    assert res.json()["title"] == "a"


def test_patch_strips_whitespace_around_title(client: TestClient) -> None:
    todo = create(client, title="old")

    res = client.patch(f"/todos/{todo['id']}", json={"title": "  new  "})

    assert res.status_code == 200
    assert res.json()["title"] == "new"


@pytest.mark.parametrize(
    "body",
    [
        pytest.param({"title": ""}, id="empty title"),
        pytest.param({"title": "   "}, id="whitespace-only title"),
        pytest.param({"title": "x" * 201}, id="title too long"),
        pytest.param({"title": None}, id="null title"),
        pytest.param({"done": None}, id="null done"),
        pytest.param({"done": "nope"}, id="done not a bool"),
        pytest.param({"description": "d" * 1001}, id="description too long"),
        pytest.param({"id": MISSING_ID}, id="id is not patchable"),
        pytest.param({"created_at": "2020-01-01T00:00:00Z"}, id="created_at is not patchable"),
    ],
)
def test_patch_rejects_invalid_body_with_422(client: TestClient, body: dict[str, Any]) -> None:
    todo = create(client, title="keep me", description="d")

    res = client.patch(f"/todos/{todo['id']}", json=body)

    assert res.status_code == 422
    assert client.get(f"/todos/{todo['id']}").json() == todo, "odmítnutý PATCH nesmí nic změnit"


def test_patch_keeps_created_at_and_moves_updated_at_forward(client: TestClient) -> None:
    todo = create(client, title="a")

    patched = client.patch(f"/todos/{todo['id']}", json={"done": True}).json()

    assert patched["created_at"] == todo["created_at"]
    assert datetime.fromisoformat(patched["updated_at"]) >= datetime.fromisoformat(todo["updated_at"])


def test_patch_with_empty_body_changes_no_field(client: TestClient) -> None:
    todo = create(client, title="a", description="d", done=True)

    res = client.patch(f"/todos/{todo['id']}", json={})

    assert res.status_code == 200
    assert {**res.json(), "updated_at": None} == {**todo, "updated_at": None}


def test_patch_unknown_id_is_404(client: TestClient) -> None:
    create(client, title="a")

    assert client.patch(f"/todos/{MISSING_ID}", json={"done": True}).status_code == 404


# --- DELETE /todos/{todo_id} ------------------------------------------------------


def test_delete_returns_204_with_empty_body_then_404(client: TestClient) -> None:
    todo = create(client, title="a")

    res = client.delete(f"/todos/{todo['id']}")

    assert res.status_code == 204
    assert res.content == b""
    assert client.get(f"/todos/{todo['id']}").status_code == 404
    assert client.delete(f"/todos/{todo['id']}").status_code == 404


def test_delete_removes_only_that_todo(client: TestClient) -> None:
    first = create(client, title="a")
    create(client, title="b")

    client.delete(f"/todos/{first['id']}")

    assert list_titles(client) == ["b"]


def test_delete_unknown_id_is_404(client: TestClient) -> None:
    create(client, title="a")

    assert client.delete(f"/todos/{MISSING_ID}").status_code == 404


# --- izolace ------------------------------------------------------------------------


def test_each_app_instance_has_its_own_storage() -> None:
    with TestClient(create_app()) as first, TestClient(create_app()) as second:
        create(first, title="only in the first app")

        # Globální `todos = {}` v modulu by sdílely všechny aplikace (a všechny testy).
        assert second.get("/todos").json() == []
