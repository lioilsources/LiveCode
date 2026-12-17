from collections.abc import Iterator

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

from drill import Note, create_app, get_repo


class FakeNotesRepository:
    """Fake, který test podstrčí místo skutečného repozitáře. Má předem jednu poznámku (id 7)."""

    def __init__(self) -> None:
        self.notes = {7: Note(id=7, title="seeded in the fake")}
        self.added: list[str] = []

    def add(self, title: str) -> Note:
        self.added.append(title)
        note = Note(id=100 + len(self.added), title=title)
        self.notes[note.id] = note
        return note

    def get(self, note_id: int) -> Note | None:
        return self.notes.get(note_id)


@pytest.fixture
def app() -> FastAPI:
    return create_app()  # čerstvá app pro každý test


@pytest.fixture
def client(app: FastAPI) -> Iterator[TestClient]:
    with TestClient(app) as test_client:
        yield test_client


@pytest.fixture
def fake(app: FastAPI) -> Iterator[FakeNotesRepository]:
    repo = FakeNotesRepository()
    app.dependency_overrides[get_repo] = lambda: repo
    yield repo
    app.dependency_overrides.clear()


# --- s podstrčeným repozitářem ---------------------------------------------------


def test_get_reads_from_the_overridden_repository(client: TestClient, fake: FakeNotesRepository) -> None:
    res = client.get("/notes/7")

    assert res.status_code == 200, "routa má brát repozitář přes Depends(get_repo)"
    assert res.json() == {"id": 7, "title": "seeded in the fake"}


def test_post_writes_to_the_overridden_repository(client: TestClient, fake: FakeNotesRepository) -> None:
    res = client.post("/notes", json={"title": "buy milk"})

    assert res.status_code == 201
    assert res.json() == {"id": 101, "title": "buy milk"}
    assert fake.added == ["buy milk"]


def test_unknown_note_is_404(client: TestClient, fake: FakeNotesRepository) -> None:
    res = client.get("/notes/999")

    assert res.status_code == 404
    assert "detail" in res.json()


# --- se skutečným in-memory repozitářem --------------------------------------------


def test_round_trip_with_the_real_repository(client: TestClient) -> None:
    first = client.post("/notes", json={"title": "call mom"})
    second = client.post("/notes", json={"title": "buy milk"})

    assert (first.status_code, first.json()) == (201, {"id": 1, "title": "call mom"})
    assert second.json()["id"] == 2
    assert client.get("/notes/2").json() == {"id": 2, "title": "buy milk"}
    assert client.get("/notes/3").status_code == 404


def test_each_app_has_its_own_repository(client: TestClient) -> None:
    client.post("/notes", json={"title": "only in the first app"})

    with TestClient(create_app()) as other:
        assert other.get("/notes/1").status_code == 404, "dvě app sdílejí data: repozitář je modulová proměnná?"
        assert other.post("/notes", json={"title": "fresh"}).json()["id"] == 1


def test_non_numeric_id_is_422(client: TestClient) -> None:
    assert client.get("/notes/abc").status_code == 422


@pytest.mark.parametrize(
    "body",
    [{}, {"title": ""}, {"title": "x" * 101}],
    ids=["missing-title", "empty-title", "title-too-long"],
)
def test_invalid_body_is_422(client: TestClient, body: dict[str, str]) -> None:
    assert client.post("/notes", json=body).status_code == 422
