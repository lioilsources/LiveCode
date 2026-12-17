"""HTTP vrstva: tenké handlery, všechno ostatní dělá service."""

from fastapi import APIRouter, Request

from service import TodoService


def get_todo_service(request: Request) -> TodoService:
    """Dependency: service téhle instance aplikace."""
    raise NotImplementedError("TODO")


router = APIRouter(prefix="/todos", tags=["todos"])

# TODO: pět path operations — POST "", GET "", GET "/{todo_id}", PATCH "/{todo_id}", DELETE "/{todo_id}"
