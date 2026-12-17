"""Books CRUD přes HTTP (TestClient) a jeden unit test service bez HTTP.

Každý test dostane čerstvou appku z `create_app()`, takže si testy navzájem
nevidí do dat.
"""

from typing import Any

import pytest
from fastapi import FastAPI
from fastapi.testclient import TestClient

from main import create_app, get_service
from schemas import BookCreate
from service import BooksService

DUNE: dict[str, Any] = {
    "title": "Dune",
    "author": "Frank Herbert",
    "isbn": "9780441013593",
    "year": 1965,
}
HYPERION: dict[str, Any] = {
    "title": "Hyperion",
    "author": "Dan Simmons",
    "isbn": "9780553283686",
    "year": 1989,
    "tags": ["sci-fi", "classic"],
}


@pytest.fixture
def app() -> FastAPI:
    return create_app()


@pytest.fixture
def client(app: FastAPI) -> TestClient:
    return TestClient(app)


@pytest.fixture
def seeded(client: TestClient) -> TestClient:
    """Klient nad appkou, kde už je Dune (id 1) a Hyperion (id 2)."""
    assert client.post("/books", json=DUNE).status_code == 201
    assert client.post("/books", json=HYPERION).status_code == 201
    return client


# --- POST /books -----------------------------------------------------------


def test_create_returns_201_ids_from_1_and_default_tags(client: TestClient) -> None:
    first = client.post("/books", json=DUNE)
    assert first.status_code == 201, "default u POST je 200 → status_code=201"
    assert first.json() == {"id": 1, **DUNE, "tags": []}

    second = client.post("/books", json=HYPERION)
    assert second.status_code == 201
    assert second.json() == {"id": 2, **HYPERION}


def test_create_with_existing_isbn_is_409(client: TestClient) -> None:
    client.post("/books", json=DUNE)
    res = client.post("/books", json={**DUNE, "title": "Dune (reprint)"})
    assert res.status_code == 409
    assert len(client.get("/books").json()) == 1


@pytest.mark.parametrize(
    ("label", "body"),
    [
        ("prázdný title", {**DUNE, "title": ""}),
        ("title delší než 200 znaků", {**DUNE, "title": "x" * 201}),
        ("chybí author", {k: v for k, v in DUNE.items() if k != "author"}),
        ("isbn není 13 číslic", {**DUNE, "isbn": "978-0441013593"}),
        ("year není celé číslo", {**DUNE, "year": 1965.5}),
        ("year pod 1450", {**DUNE, "year": 1200}),
        ("year jako string: lax mode by ho převedl, chce to strict", {**DUNE, "year": "1965"}),
        ("tags nejsou seznam stringů", {**DUNE, "tags": [1, 2]}),
        ('pole navíc: bez extra="forbid" tiše zmizí', {**DUNE, "price": 10}),
    ],
)
def test_create_rejects_invalid_body(client: TestClient, label: str, body: dict[str, Any]) -> None:
    assert client.post("/books", json=body).status_code == 422, label
    assert client.get("/books").json() == [], "nevalidní kniha se nesmí uložit"


# --- GET -------------------------------------------------------------------


def test_list_returns_books_in_insertion_order(seeded: TestClient) -> None:
    res = seeded.get("/books")
    assert res.status_code == 200
    assert [book["id"] for book in res.json()] == [1, 2]


def test_list_filters_by_author_case_insensitively(seeded: TestClient) -> None:
    res = seeded.get("/books", params={"author": "dan simmons"})
    assert res.status_code == 200
    assert res.json() == [{"id": 2, **HYPERION}]
    assert seeded.get("/books", params={"author": "nobody"}).json() == []


def test_get_one(seeded: TestClient) -> None:
    res = seeded.get("/books/1")
    assert res.status_code == 200
    assert res.json() == {"id": 1, **DUNE, "tags": []}


def test_get_unknown_book_is_404_with_detail(seeded: TestClient) -> None:
    res = seeded.get("/books/99")
    assert res.status_code == 404
    assert res.json() == {"detail": "book 99 not found"}


def test_get_with_non_numeric_id_is_422(seeded: TestClient) -> None:
    assert seeded.get("/books/abc").status_code == 422


# --- PATCH /books/{book_id} ------------------------------------------------


def test_patch_changes_only_the_sent_fields(seeded: TestClient) -> None:
    expected = {"id": 1, **DUNE, "year": 1966, "tags": ["desert"]}

    res = seeded.patch("/books/1", json={"year": 1966, "tags": ["desert"]})
    assert res.status_code == 200
    assert res.json() == expected, "model_dump() bez exclude_unset přepíše neposlaná pole na None"

    assert seeded.get("/books/1").json() == expected
    assert seeded.get("/books/2").json() == {"id": 2, **HYPERION}


def test_patch_cannot_overwrite_the_id(seeded: TestClient) -> None:
    assert seeded.patch("/books/1", json={"id": 5}).status_code == 422
    assert seeded.get("/books/5").status_code == 404


@pytest.mark.parametrize("body", [{"year": "x"}, {"year": 3000}, {"title": ""}, {"isbn": "123"}])
def test_patch_validates_the_fields_that_are_present(seeded: TestClient, body: dict[str, Any]) -> None:
    assert seeded.patch("/books/1", json=body).status_code == 422
    assert seeded.get("/books/1").json() == {"id": 1, **DUNE, "tags": []}


def test_patch_with_isbn_of_another_book_is_409(seeded: TestClient) -> None:
    assert seeded.patch("/books/1", json={"isbn": HYPERION["isbn"]}).status_code == 409
    assert seeded.get("/books/1").json()["isbn"] == DUNE["isbn"]


def test_patch_with_its_own_isbn_is_not_a_conflict(seeded: TestClient) -> None:
    res = seeded.patch("/books/1", json={"isbn": DUNE["isbn"], "year": 1966})
    assert res.status_code == 200
    assert res.json()["year"] == 1966


def test_patch_unknown_book_is_404(seeded: TestClient) -> None:
    assert seeded.patch("/books/99", json={"year": 2000}).status_code == 404


def test_patch_with_explicit_null_does_not_corrupt_the_book(app: FastAPI) -> None:
    # raise_server_exceptions=False: pád v handleru uvidíš jako 500, ne jako výjimku v testu
    client = TestClient(app, raise_server_exceptions=False)
    client.post("/books", json=DUNE)

    res = client.patch("/books/1", json={"title": None})
    assert res.status_code in (200, 422), (
        "exclude_unset pustí explicitní null dál a model_copy(update=...) nevaliduje; "
        "rozhodni se: 422, nebo null ignoruj"
    )

    after = client.get("/books/1")
    assert after.status_code == 200
    assert after.json() == {"id": 1, **DUNE, "tags": []}, "v úložišti zůstala kniha s title=None"


# --- DELETE /books/{book_id} -----------------------------------------------


def test_delete_returns_204_and_then_404(client: TestClient) -> None:
    client.post("/books", json=DUNE)

    res = client.delete("/books/1")
    assert res.status_code == 204
    assert res.content == b"", "204 nemá tělo"

    assert client.get("/books/1").status_code == 404
    assert client.delete("/books/1").status_code == 404


def test_isbn_is_free_after_delete_and_ids_are_not_recycled(client: TestClient) -> None:
    client.post("/books", json=DUNE)
    client.delete("/books/1")

    res = client.post("/books", json=DUNE)
    assert res.status_code == 201
    assert res.json()["id"] == 2, "len(books) + 1 by tu vrátilo zase 1"


# --- DI a izolace stavu ----------------------------------------------------


def test_each_app_starts_empty() -> None:
    first = TestClient(create_app())
    first.post("/books", json=DUNE)
    assert TestClient(create_app()).get("/books").json() == [], "stav patří do app.state, ne do modulu"


def test_routes_get_the_service_through_depends(app: FastAPI, client: TestClient) -> None:
    stub = BooksService()
    stub.create(BookCreate(**HYPERION))

    app.dependency_overrides[get_service] = lambda: stub
    assert [book["title"] for book in client.get("/books").json()] == ["Hyperion"]

    app.dependency_overrides.clear()
    assert client.get("/books").json() == []


# --- service bez HTTP ------------------------------------------------------


def test_service_works_without_http() -> None:
    service = BooksService()
    book = service.create(BookCreate(**DUNE))

    assert book.id == 1
    assert book.tags == []
    assert service.find_one(book.id) == book
    assert service.find_all() == [book]
    # HTTPException i vlastní doménová výjimka projdou, pokud nesou tuhle zprávu
    with pytest.raises(Exception, match="book 42 not found"):
        service.find_one(42)
