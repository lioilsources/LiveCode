"""Logika a úložiště v paměti. Žádný Request, žádný router: jde otestovat bez HTTP."""

from schemas import Book, BookCreate, BookUpdate


class BooksService:
    def __init__(self) -> None:
        # TODO: úložiště (dict[int, Book]) a počítadlo id
        pass

    def find_all(self, author: str | None = None) -> list[Book]:
        raise NotImplementedError("TODO")

    def find_one(self, book_id: int) -> Book:
        # TODO: neexistuje → 404 se zprávou "book <id> not found"
        raise NotImplementedError("TODO")

    def create(self, data: BookCreate) -> Book:
        # TODO: ISBN už existuje → 409
        raise NotImplementedError("TODO")

    def update(self, book_id: int, patch: BookUpdate) -> Book:
        # TODO: změň jen pole, která klient poslal; ISBN jiné knihy → 409
        raise NotImplementedError("TODO")

    def remove(self, book_id: int) -> None:
        raise NotImplementedError("TODO")
