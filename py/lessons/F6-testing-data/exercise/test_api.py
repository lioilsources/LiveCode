"""API testy: celá app přes TestClient. Každý test dostane čerstvou app z create_app(), tedy čerstvá data."""

from collections.abc import Iterator

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

from main import create_app, get_repo
from schemas import Role, User, UserCreate

GHOST = User(id=777, name="Ghost", email="ghost@x.cz", role="member")


class StubUserRepository:
    """Zná jediného uživatele. Stačí na ověření, že routy berou repozitář přes get_repo."""

    async def find_page(self, *, role: Role | None, offset: int, limit: int) -> tuple[list[User], int]:
        return [GHOST], 1

    async def get(self, user_id: int) -> User | None:
        return GHOST if user_id == GHOST.id else None

    async def get_by_email(self, email: str) -> User | None:
        return None

    async def add(self, data: UserCreate) -> User:
        raise AssertionError("tenhle test nic nevytváří")


@pytest.fixture
def app() -> FastAPI:
    return create_app()


@pytest.fixture
def client(app: FastAPI) -> Iterator[TestClient]:
    with TestClient(app) as test_client:
        yield test_client


@pytest.fixture
def seeded(client: TestClient) -> TestClient:
    """Klient nad app s 12 uživateli: id 1..12, každý třetí (3, 6, 9, 12) je admin."""
    for i in range(1, 13):
        role = "admin" if i % 3 == 0 else "member"
        client.post("/users", json={"name": f"user-{i}", "email": f"user{i}@x.cz", "role": role})
    return client


def ids(body: dict[str, list[dict[str, int]]]) -> list[int]:
    return [user["id"] for user in body["items"]]


# --- GET /users ----------------------------------------------------------------------


def test_list_defaults_to_first_page_of_ten(seeded: TestClient) -> None:
    res = seeded.get("/users")

    assert res.status_code == 200
    body = res.json()
    assert (body["total"], body["page"], body["size"]) == (12, 1, 10), "nesedí total? Zkontroluj POST /users."
    assert len(body["items"]) == 10
    assert body["items"][0] == {"id": 1, "name": "user-1", "email": "user1@x.cz", "role": "member"}


def test_list_second_page(seeded: TestClient) -> None:
    res = seeded.get("/users?page=2")

    assert res.status_code == 200
    assert ids(res.json()) == [11, 12]


def test_list_filters_by_role_before_paging(seeded: TestClient) -> None:
    res = seeded.get("/users", params={"role": "admin", "size": 2, "page": 2})

    assert res.status_code == 200
    body = res.json()
    assert (body["total"], body["page"], body["size"]) == (4, 2, 2)  # total = všichni admini, ne délka stránky
    assert ids(body) == [9, 12]


def test_list_page_past_the_end_is_empty_not_404(seeded: TestClient) -> None:
    res = seeded.get("/users?page=50")

    assert res.status_code == 200
    assert res.json() == {"items": [], "total": 12, "page": 50, "size": 10}


@pytest.mark.parametrize(
    ("query", "bad_param"),
    [
        ("page=0", "page"),
        ("page=abc", "page"),
        ("size=0", "size"),
        ("size=101", "size"),
        ("role=root", "role"),
        ("sort=name", "sort"),
    ],
    ids=["page-zero", "page-not-a-number", "size-zero", "size-over-max", "unknown-role", "unknown-param"],
)
def test_list_invalid_query_is_422(client: TestClient, query: str, bad_param: str) -> None:
    res = client.get(f"/users?{query}")

    assert res.status_code == 422
    assert [error["loc"] for error in res.json()["detail"]] == [["query", bad_param]]


# --- GET /users/{user_id} --------------------------------------------------------------


def test_get_user(seeded: TestClient) -> None:
    res = seeded.get("/users/3")

    assert res.status_code == 200
    assert res.json() == {"id": 3, "name": "user-3", "email": "user3@x.cz", "role": "admin"}


def test_get_unknown_user_is_404_with_the_domain_message(client: TestClient) -> None:
    res = client.get("/users/999")

    assert res.status_code == 404
    assert res.json() == {"detail": "user 999 not found"}  # ne výchozí "Not Found" z chybějící routy


def test_get_user_with_non_numeric_id_is_422(client: TestClient) -> None:
    assert client.get("/users/abc").status_code == 422


# --- POST /users -----------------------------------------------------------------------


def test_create_returns_201_with_the_user_and_location(client: TestClient) -> None:
    res = client.post("/users", json={"name": "Eva", "email": "eva@y.cz", "role": "member"})

    assert res.status_code == 201
    assert res.json() == {"id": 1, "name": "Eva", "email": "eva@y.cz", "role": "member"}
    assert res.headers["location"] == "/users/1"
    assert client.get("/users/1").json() == res.json()


def test_create_normalizes_name_and_email(client: TestClient) -> None:
    res = client.post("/users", json={"name": "  Eva  ", "email": "  Eva@Y.cz ", "role": "admin"})

    assert res.status_code == 201
    assert res.json() == {"id": 1, "name": "Eva", "email": "eva@y.cz", "role": "admin"}


def test_create_with_taken_email_in_another_case_is_409(seeded: TestClient) -> None:
    res = seeded.post("/users", json={"name": "Impostor", "email": "USER1@x.cz", "role": "member"})

    assert res.status_code == 409
    assert res.json() == {"detail": "email user1@x.cz is already taken"}
    assert seeded.get("/users").json()["total"] == 12  # nic se neuložilo


@pytest.mark.parametrize(
    ("body", "bad_field"),
    [
        ({"email": "a@x.cz", "role": "member"}, "name"),
        ({"name": "   ", "email": "a@x.cz", "role": "member"}, "name"),
        ({"name": "A", "email": "not-an-email", "role": "member"}, "email"),
        ({"name": "A", "email": "a b@x.cz", "role": "member"}, "email"),
        ({"name": "A", "email": "a@x.cz", "role": "root"}, "role"),
        ({"name": "A", "email": "a@x.cz"}, "role"),
        ({"name": "A", "email": "a@x.cz", "role": "member", "is_admin": True}, "is_admin"),
    ],
    ids=[
        "missing-name",
        "blank-name",
        "email-without-at",
        "email-with-space",
        "unknown-role",
        "missing-role",
        "unknown-field",
    ],
)
def test_create_invalid_body_is_422(client: TestClient, body: dict[str, object], bad_field: str) -> None:
    res = client.post("/users", json=body)

    assert res.status_code == 422
    assert [error["loc"] for error in res.json()["detail"]] == [["body", bad_field]]
    assert client.get("/users").json()["total"] == 0


# --- stav a dependency_overrides ---------------------------------------------------------


def test_each_app_has_its_own_users(seeded: TestClient) -> None:
    with TestClient(create_app()) as other:
        res = other.get("/users")

    assert res.status_code == 200
    assert res.json()["total"] == 0, "druhá app vidí cizí data: repozitář je modulová proměnná?"


def test_repository_can_be_swapped_through_dependency_overrides(app: FastAPI, client: TestClient) -> None:
    app.dependency_overrides[get_repo] = lambda: StubUserRepository()

    assert client.get("/users/777").json() == GHOST.model_dump()
    assert client.get("/users").json() == {"items": [GHOST.model_dump()], "total": 1, "page": 1, "size": 10}

    app.dependency_overrides.clear()
    assert client.get("/users/777").json() == {"detail": "user 777 not found"}
