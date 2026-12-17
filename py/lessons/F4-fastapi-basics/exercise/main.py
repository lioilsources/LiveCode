"""Books API: tenké routy → BooksService. Appku staví create_app()."""

from typing import Annotated

from fastapi import APIRouter, Depends, FastAPI, Request

from service import BooksService


def get_service(request: Request) -> BooksService:
    # TODO: vrať instanci, kterou create_app() uložila do app.state
    raise NotImplementedError("TODO")


type ServiceDep = Annotated[BooksService, Depends(get_service)]

router = APIRouter(prefix="/books", tags=["books"])

# TODO: path operations na `router`. Každá dostane `service: ServiceDep` a jen deleguje.
#   GET    /books?author=     → list[Book]
#   GET    /books/{book_id}   → Book
#   POST   /books             → 201 + Book
#   PATCH  /books/{book_id}   → Book
#   DELETE /books/{book_id}   → 204 bez těla


def create_app() -> FastAPI:
    app = FastAPI(title="Books")
    # TODO: vytvoř BooksService, ulož ji do app.state a připoj router
    return app
