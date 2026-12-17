"""Logika a úložiště v paměti. Žádný Request, žádný router: jde otestovat bez HTTP.

Pragmatická varianta: service hází HTTPException rovnou. Čistší je doménová
výjimka (BookNotFoundError) a exception handler, který ji přeloží na 404 (F5).
"""

from fastapi import HTTPException, status

from schemas import Book, BookCreate, BookUpdate


class BooksService:
    def __init__(self) -> None:
        self._books: dict[int, Book] = {}  # dict drží pořadí vložení
        self._next_id = 1

    def find_all(self, author: str | None = None) -> list[Book]:
        books = list(self._books.values())
        if author is None:
            return books
        wanted = author.casefold()
        return [book for book in books if book.author.casefold() == wanted]

    def find_one(self, book_id: int) -> Book:
        book = self._books.get(book_id)
        if book is None:
            raise HTTPException(status_code=status.HTTP_404_NOT_FOUND, detail=f"book {book_id} not found")
        return book

    def create(self, data: BookCreate) -> Book:
        self._ensure_isbn_free(data.isbn)
        book = Book(id=self._next_id, **data.model_dump())
        self._next_id += 1  # nikdy len(self._books) + 1: po smazání by se id vrátilo
        self._books[book.id] = book
        return book

    def update(self, book_id: int, patch: BookUpdate) -> Book:
        book = self.find_one(book_id)
        changes = patch.model_dump(exclude_unset=True)  # jen to, co klient opravdu poslal
        if "isbn" in changes:
            self._ensure_isbn_free(changes["isbn"], except_id=book_id)
        updated = book.model_copy(update=changes)
        self._books[book_id] = updated
        return updated

    def remove(self, book_id: int) -> None:
        self.find_one(book_id)
        del self._books[book_id]

    def _ensure_isbn_free(self, isbn: str, except_id: int | None = None) -> None:
        for book in self._books.values():
            if book.isbn == isbn and book.id != except_id:
                raise HTTPException(
                    status_code=status.HTTP_409_CONFLICT, detail=f"isbn {isbn} already exists"
                )
