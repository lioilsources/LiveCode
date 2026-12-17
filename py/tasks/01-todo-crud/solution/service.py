"""Logika a úložiště. O HTTP tu nepadne ani slovo."""

from collections.abc import Callable
from datetime import UTC, datetime
from uuid import UUID, uuid4

from schemas import Todo, TodoCreate, TodoUpdate


def utc_now() -> datetime:
    return datetime.now(UTC)


class TodoNotFound(Exception):
    """Doménová chyba. Na 404 ji přeloží exception handler v main.py."""

    def __init__(self, todo_id: UUID) -> None:
        super().__init__(f"Todo {todo_id} not found")
        self.todo_id = todo_id


class TodoService:
    """In-memory úložiště. Jedna instance na aplikaci (viz create_app)."""

    def __init__(self, now: Callable[[], datetime] = utc_now) -> None:
        self._now = now  # čas jako závislost: test může dosadit pevné hodiny
        # dict místo listu: O(1) podle id a drží pořadí vložení.
        self._todos: dict[UUID, Todo] = {}

    def create(self, data: TodoCreate) -> Todo:
        now = self._now()
        todo = Todo(id=uuid4(), **data.model_dump(), created_at=now, updated_at=now)
        self._todos[todo.id] = todo
        return todo

    def find(self, *, done: bool | None = None, limit: int = 50, offset: int = 0) -> list[Todo]:
        # `done is None`, ne `not done`: False je platný filtr („jen nehotové").
        matching = [todo for todo in self._todos.values() if done is None or todo.done == done]
        return matching[offset : offset + limit]  # nejdřív filtr, potom stránka

    def get(self, todo_id: UUID) -> Todo:
        try:
            return self._todos[todo_id]
        except KeyError:
            raise TodoNotFound(todo_id) from None

    def update(self, todo_id: UUID, patch: TodoUpdate) -> Todo:
        todo = self.get(todo_id)
        # exclude_unset = jen pole, která klient poslal. Holé model_dump() by vrátilo
        # i title=None a přepsalo název; exclude_none by neumělo popis smazat.
        changes = patch.model_dump(exclude_unset=True)
        updated = todo.model_copy(update={**changes, "updated_at": self._now()})
        self._todos[todo_id] = updated
        return updated

    def delete(self, todo_id: UUID) -> None:
        if self._todos.pop(todo_id, None) is None:
            raise TodoNotFound(todo_id)
