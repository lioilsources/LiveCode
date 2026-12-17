"""Drill 06 — `yield` dependency. Test dodá fake spojení, které si zapisuje, co se s ním dělo."""

import pytest
from fastapi.testclient import TestClient

from drill import create_app


class FakeConnection:
    def __init__(self, events: list[str]) -> None:
        self._events = events

    def execute(self, sql: str) -> None:
        self._events.append(f"execute {sql}")
        if "boom" in sql:
            raise RuntimeError("connection lost")

    def commit(self) -> None:
        self._events.append("commit")

    def rollback(self) -> None:
        self._events.append("rollback")

    def close(self) -> None:
        self._events.append("close")


@pytest.fixture
def events() -> list[str]:
    return []


@pytest.fixture
def client(events: list[str]) -> TestClient:
    def connect() -> FakeConnection:
        events.append("connect")
        return FakeConnection(events)

    # raise_server_exceptions=False: neošetřená výjimka = odpověď 500 jako v produkci,
    # místo aby vyletěla do testu
    return TestClient(create_app(connect), raise_server_exceptions=False)


def test_nothing_is_opened_before_the_first_request(events: list[str], client: TestClient) -> None:
    assert events == [], "spojení se otevírá v dependency při requestu, ne v create_app()"


def test_success_commits_and_closes(client: TestClient, events: list[str]) -> None:
    res = client.post("/items/apple")
    assert res.status_code == 201
    assert res.json() == {"added": "apple"}
    assert events == ["connect", "execute insert apple", "commit", "close"]


def test_http_exception_rolls_back_and_still_reaches_the_client(
    client: TestClient, events: list[str]
) -> None:
    res = client.post("/items/dup")
    assert res.status_code == 409, "spolknutá výjimka v dependency (chybí `raise`) udělá ze 409 pětistovku"
    assert events == ["connect", "rollback", "close"], "úklid musí běžet i po výjimce → try / finally"


def test_unexpected_error_rolls_back_and_closes(client: TestClient, events: list[str]) -> None:
    res = client.post("/items/boom")
    assert res.status_code == 500
    assert events == ["connect", "execute insert boom", "rollback", "close"]


def test_every_request_gets_its_own_connection(client: TestClient, events: list[str]) -> None:
    client.post("/items/apple")
    client.post("/items/pear")
    assert events == [
        "connect", "execute insert apple", "commit", "close",
        "connect", "execute insert pear", "commit", "close",
    ]  # fmt: skip
