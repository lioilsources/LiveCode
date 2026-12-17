"""Logika a úložiště. O HTTP tu nepadne ani slovo."""

from uuid import UUID

from schemas import Todo, TodoCreate, TodoUpdate


class TodoNotFound(Exception):
    """Doménová chyba. Na 404 ji přelož až na hranici HTTP."""

    def __init__(self, todo_id: UUID) -> None:
        super().__init__(f"Todo {todo_id} not found")
        self.todo_id = todo_id


class TodoService:
    """In-memory úložiště. Jedna instance na aplikaci."""

    def create(self, data: TodoCreate) -> Todo:
        raise NotImplementedError("TODO")

    def find(self, *, done: bool | None = None, limit: int = 50, offset: int = 0) -> list[Todo]:
        """V pořadí vytvoření. Nejdřív filtr, potom stránka."""
        raise NotImplementedError("TODO")

    def get(self, todo_id: UUID) -> Todo:
        """Neexistuje → TodoNotFound."""
        raise NotImplementedError("TODO")

    def update(self, todo_id: UUID, patch: TodoUpdate) -> Todo:
        """Změní jen pole, která klient poslal. Neexistuje → TodoNotFound."""
        raise NotImplementedError("TODO")

    def delete(self, todo_id: UUID) -> None:
        """Neexistuje → TodoNotFound."""
        raise NotImplementedError("TODO")
