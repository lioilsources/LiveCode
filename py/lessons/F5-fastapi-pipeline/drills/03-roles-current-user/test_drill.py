import pytest
from fastapi.testclient import TestClient

from drill import app

client = TestClient(app)
ALICE = {"Authorization": "Bearer t-alice"}  # admin
BOB = {"Authorization": "Bearer t-bob"}  # user


@pytest.mark.parametrize(
    "headers",
    [
        {},  # bez tokenu
        {"Authorization": "Basic t-alice"},  # jiné schéma
        {"Authorization": "Bearer t-eve"},  # neznámý token
    ],
    ids=["no-token", "wrong-scheme", "unknown-token"],
)
def test_unauthenticated_is_401_with_bearer_challenge(headers: dict[str, str]) -> None:
    res = client.get("/me", headers=headers)
    assert res.status_code == 401
    assert res.headers["www-authenticate"] == "Bearer"


def test_me_returns_the_whole_user() -> None:
    res = client.get("/me", headers=BOB)
    assert res.status_code == 200
    assert res.json() == {"name": "bob", "roles": ["user"]}


def test_me_name_returns_one_field() -> None:
    res = client.get("/me/name", headers=ALICE)
    assert res.status_code == 200
    assert res.json() == {"name": "alice"}


def test_authenticated_without_the_role_is_403() -> None:
    res = client.delete("/admin/users/1", headers=BOB)
    assert res.status_code == 403, "vím, kdo jsi (bob), ale admin nejsi → 403, ne 401"


def test_admin_can_delete() -> None:
    res = client.delete("/admin/users/1", headers=ALICE)
    assert res.status_code == 204
    assert res.content == b""


def test_unauthenticated_on_admin_route_is_401_not_403() -> None:
    # require_role staví na get_current_user: bez identity se k rolím vůbec nedojde
    assert client.delete("/admin/users/1").status_code == 401


def test_factory_checks_the_role_it_was_given() -> None:
    # /reports chce roli "user": bob ji má, alice (jen admin) ne.
    # Natvrdo zadrátované `"admin" in user.roles` tady neprojde.
    assert client.get("/reports", headers=BOB).status_code == 200
    assert client.get("/reports", headers=BOB).json() == {"reports": []}
    assert client.get("/reports", headers=ALICE).status_code == 403


def test_role_check_runs_before_validation_of_the_path_param() -> None:
    # pořadí: dependencies (401 → 403) → teprve pak parametry routy (422)
    assert client.delete("/admin/users/abc", headers=BOB).status_code == 403
    assert client.delete("/admin/users/abc", headers=ALICE).status_code == 422
