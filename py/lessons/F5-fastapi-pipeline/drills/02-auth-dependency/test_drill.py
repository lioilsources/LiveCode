import pytest
from fastapi.testclient import TestClient

from drill import app

client = TestClient(app)
KEY = {"X-API-Key": "secret"}


def test_missing_key_is_401_not_422() -> None:
    res = client.get("/reports")
    assert res.status_code == 401, (
        "povinný parametr `x_api_key: Annotated[str, Header()]` dá při chybějící hlavičce 422; "
        "hlavička musí být volitelná a 401 hodíš sám"
    )


def test_401_has_the_agreed_body_and_challenge_header() -> None:
    res = client.get("/reports")
    assert res.json() == {"detail": "invalid or missing API key"}
    # 401 má podle RFC říct, JAK se přihlásit
    assert res.headers["www-authenticate"] == "APIKey"


def test_wrong_key_is_401_with_the_same_body() -> None:
    res = client.get("/reports", headers={"X-API-Key": "nope"})
    assert res.status_code == 401
    assert res.json() == {"detail": "invalid or missing API key"}
    assert res.headers["www-authenticate"] == "APIKey"


def test_valid_key_passes() -> None:
    res = client.get("/reports", headers=KEY)
    assert res.status_code == 200
    assert res.json() == {"reports": []}


@pytest.mark.parametrize("path", ["/reports", "/reports/7"])
def test_every_route_of_the_router_is_protected(path: str) -> None:
    # dependency patří na router, ne na jednotlivé routy (na jednu se zapomene)
    assert client.get(path).status_code == 401
    assert client.get(path, headers=KEY).status_code == 200


def test_path_param_is_converted() -> None:
    assert client.get("/reports/7", headers=KEY).json() == {"id": 7}


def test_auth_runs_before_validation_of_the_route_params() -> None:
    # dependencies se řeší dřív než parametry samotné routy: nepřihlášený se
    # nedozví ani to, že poslal špatné id
    assert client.get("/reports/abc").status_code == 401
    assert client.get("/reports/abc", headers=KEY).status_code == 422


def test_public_route_needs_no_key() -> None:
    res = client.get("/health")
    assert res.status_code == 200, "dependency na celé app (FastAPI(dependencies=...)) zamkne i /health"
    assert res.json() == {"ok": True}
