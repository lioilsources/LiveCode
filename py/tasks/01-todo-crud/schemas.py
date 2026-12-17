"""Pydantic modely = tvar a validace dat na hranici API."""

from pydantic import BaseModel


class TodoCreate(BaseModel):
    """Tělo POST /todos.

    TODO: title (po ořezu 1–200 znaků), description (volitelný, max 1000),
    done (default False); neznámé pole → 422.
    """


class TodoUpdate(BaseModel):
    """Tělo PATCH /todos/{todo_id}: stejná pole, všechna volitelná. TODO"""


class Todo(BaseModel):
    """Uložený záznam i tvar odpovědi.

    TODO: id (UUID), title, description, done, created_at, updated_at (datetime v UTC)
    """
