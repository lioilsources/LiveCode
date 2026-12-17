"""Books API: tenké routy → BooksService. Appku staví create_app()."""

from typing import Annotated

from fastapi import APIRouter, Depends, FastAPI, Request, status

from schemas import Book, BookCreate, BookUpdate
from service import BooksService


def get_service(request: Request) -> BooksService:
    service: BooksService = request.app.state.books  # app.state je netypovaný (Any)
    return service


type ServiceDep = Annotated[BooksService, Depends(get_service)]

router = APIRouter(prefix="/books", tags=["books"])

# `async def`: nic tu neblokuje a všechny handlery běží na jednom vlákně,
# takže kontrola ISBN + zápis proběhnou bez přerušení (žádný zámek).


@router.get("")
async def list_books(service: ServiceDep, author: str | None = None) -> list[Book]:
    return service.find_all(author)


@router.get("/{book_id}")
async def get_book(book_id: int, service: ServiceDep) -> Book:
    return service.find_one(book_id)


@router.post("", status_code=status.HTTP_201_CREATED)
async def create_book(data: BookCreate, service: ServiceDep) -> Book:
    return service.create(data)


@router.patch("/{book_id}")
async def update_book(book_id: int, patch: BookUpdate, service: ServiceDep) -> Book:
    return service.update(book_id, patch)


@router.delete("/{book_id}", status_code=status.HTTP_204_NO_CONTENT)
async def delete_book(book_id: int, service: ServiceDep) -> None:
    service.remove(book_id)


def create_app() -> FastAPI:
    app = FastAPI(title="Books")
    app.state.books = BooksService()  # jedna instance na appku = čistý stav v každém testu
    app.include_router(router)
    return app
