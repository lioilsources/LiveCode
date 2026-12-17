"""Drill 05 — stavové kódy. Appka má stav → čerstvá `create_app()` na každý test."""

import pytest
from fastapi.testclient import TestClient

from drill import create_app

HELLO = {"slug": "hello", "text": "world"}


@pytest.fixture
def client() -> TestClient:
    return TestClient(create_app())


def test_note_lifecycle(client: TestClient) -> None:
    assert client.get("/notes/hello").status_code == 404

    created = client.post("/notes", json=HELLO)
    assert created.status_code == 201, "default u POST je 200 → status_code=201"
    assert created.json() == HELLO

    assert client.post("/notes", json={"slug": "hello", "text": "again"}).status_code == 409
    # konflikt nesmí nic přepsat
    assert client.get("/notes/hello").json() == HELLO

    deleted = client.delete("/notes/hello")
    assert deleted.status_code == 204
    assert deleted.content == b"", "204 nemá tělo (ani `null`)"

    assert client.delete("/notes/hello").status_code == 404
    assert client.get("/notes/hello").status_code == 404


def test_error_bodies_carry_detail(client: TestClient) -> None:
    missing = client.get("/notes/missing")
    assert missing.status_code == 404
    assert missing.json() == {"detail": "note missing not found"}

    client.post("/notes", json=HELLO)
    duplicate = client.post("/notes", json=HELLO)
    assert duplicate.status_code == 409
    assert duplicate.json() == {"detail": "note hello already exists"}


def test_delete_of_unknown_note_is_404_not_500(client: TestClient) -> None:
    res = client.delete("/notes/missing")
    assert res.status_code == 404
    assert res.json() == {"detail": "note missing not found"}


def test_invalid_body_is_422_for_free(client: TestClient) -> None:
    assert client.post("/notes", json={"slug": "hello"}).status_code == 422


def test_each_app_has_its_own_notes() -> None:
    first = TestClient(create_app())
    first.post("/notes", json=HELLO)
    second = TestClient(create_app())
    assert second.get("/notes/hello").status_code == 404, "stav patří do create_app(), ne do modulu"
