import pytest
from fastapi import HTTPException
from fastapi.testclient import TestClient

from drill import ConflictError, DomainError, NotFoundError, RuleError, app

client = TestClient(app)


def test_domain_errors_are_plain_exceptions() -> None:
    err = NotFoundError("user", 7)
    assert isinstance(err, DomainError)
    assert isinstance(err, Exception)
    assert str(err) == "user 7 not found"
    assert str(ConflictError("name taken")) == "name taken"


@pytest.mark.parametrize("cls", [DomainError, NotFoundError, ConflictError, RuleError])
def test_domain_knows_nothing_about_http(cls: type[Exception]) -> None:
    # `class NotFoundError(HTTPException)` funguje i bez handleru, ale service pak
    # nejde použít z CLI, workeru ani z jiného transportu
    assert not issubclass(cls, HTTPException)


def test_success_is_untouched() -> None:
    res = client.get("/users/1")
    assert res.status_code == 200
    assert res.json() == {"id": 1, "name": "alice"}


def test_not_found_maps_to_404() -> None:
    res = client.get("/users/7")
    assert res.status_code == 404
    assert res.json() == {"error": {"code": "NOT_FOUND", "message": "user 7 not found"}}


def test_conflict_maps_to_409() -> None:
    res = client.post("/users", json={"name": "alice"})
    assert res.status_code == 409
    assert res.json() == {"error": {"code": "CONFLICT", "message": "name taken"}}


def test_rule_violation_maps_to_422() -> None:
    res = client.post("/users", json={"name": "admin"})
    assert res.status_code == 422
    assert res.json() == {"error": {"code": "RULE_VIOLATION", "message": "name is reserved"}}


def test_created() -> None:
    res = client.post("/users", json={"name": "bob"})
    assert res.status_code == 201
    assert res.json() == {"id": 2, "name": "bob"}


@pytest.mark.parametrize(
    ("method", "path", "body", "field"),
    [
        ("POST", "/users", {}, "name"),  # chybí povinné pole
        ("POST", "/users", {"name": 5}, "name"),  # špatný typ
        ("GET", "/users/abc", None, "user_id"),  # path parametr není int
    ],
    ids=["missing-field", "wrong-type", "bad-path-param"],
)
def test_validation_error_has_the_same_shape(
    method: str, path: str, body: dict[str, object] | None, field: str
) -> None:
    res = client.request(method, path, json=body)
    assert res.status_code == 422
    payload = res.json()
    assert "detail" not in payload, "pořád defaultní tvar FastAPI — handler na RequestValidationError chybí"
    assert set(payload) == {"error"}
    assert set(payload["error"]) == {"code", "message"}
    assert payload["error"]["code"] == "VALIDATION"
    assert isinstance(payload["error"]["message"], str)
    assert field in payload["error"]["message"], "zpráva má říct, KTERÉ pole je špatně (exc.errors()[i]['loc'])"


def test_http_exception_keeps_the_default_shape() -> None:
    # 404 pro neznámou cestu hází router jako HTTPException; DomainError handler ji nechytá
    res = client.get("/nope")
    assert res.status_code == 404
    assert res.json() == {"detail": "Not Found"}
