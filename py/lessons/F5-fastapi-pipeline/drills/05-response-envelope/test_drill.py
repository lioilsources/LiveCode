from typing import Any

import pytest
from fastapi.testclient import TestClient
from pydantic import ValidationError

from drill import Envelope, UserOut, app

client = TestClient(app)


def test_single_user_is_wrapped_and_filtered() -> None:
    res = client.get("/users/1")
    assert res.status_code == 200
    # přesná shoda: žádný klíč navíc (password_hash) a žádný nechybí
    assert res.json() == {"data": {"id": 1, "name": "alice", "email": "alice@example.com"}}


def test_list_is_wrapped_and_filtered() -> None:
    res = client.get("/users")
    assert res.status_code == 200
    assert res.json() == {
        "data": [
            {"id": 1, "name": "alice", "email": "alice@example.com"},
            {"id": 2, "name": "bob", "email": "bob@example.com"},
        ]
    }


@pytest.mark.parametrize("path", ["/users", "/users/1", "/users/2"])
def test_password_hash_never_leaves_the_service(path: str) -> None:
    assert "hash" not in client.get(path).text


def test_error_is_not_wrapped() -> None:
    res = client.get("/users/99")
    assert res.status_code == 404
    assert "data" not in res.json(), "obálka je tvar ÚSPĚŠNÉ odpovědi; chyba jde přes exception handler"


def test_envelope_is_really_generic() -> None:
    assert Envelope[int](data=1).model_dump() == {"data": 1}
    assert Envelope[list[str]](data=["a"]).model_dump() == {"data": ["a"]}
    with pytest.raises(ValidationError):
        Envelope[int](data="not a number")  # `data: Any` by tohle pustilo


def test_user_out_has_no_secret_field() -> None:
    assert set(UserOut.model_fields) == {"id", "name", "email"}


def _response_schema(path: str) -> dict[str, Any]:
    response = app.openapi()["paths"][path]["get"]["responses"]["200"]
    schema: dict[str, Any] = response["content"]["application/json"]["schema"]
    return schema


@pytest.mark.parametrize("path", ["/users", "/users/{user_id}"])
def test_contract_is_declared_with_response_model(path: str) -> None:
    # Ručně poskládaný dict vrátí stejný JSON, ale OpenAPI o tvaru odpovědi neví nic
    # (schema je pak prázdné {}). response_model = filtr i dokumentace.
    ref = _response_schema(path).get("$ref", "")
    assert ref.startswith("#/components/schemas/Envelope"), (
        "routa nemá response_model=Envelope[...] (ani návratovou anotaci Envelope[...])"
    )
    component = app.openapi()["components"]["schemas"][ref.rsplit("/", 1)[-1]]
    assert list(component["properties"]) == ["data"]


def test_secret_field_is_not_in_the_published_schema() -> None:
    assert "password_hash" not in str(app.openapi())
