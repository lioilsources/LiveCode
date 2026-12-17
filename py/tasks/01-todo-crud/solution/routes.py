"""HTTP vrstva: tenké handlery, všechno ostatní dělá service."""

from typing import Annotated
from uuid import UUID

from fastapi import APIRouter, Depends, Query, Request, status

from schemas import Todo, TodoCreate, TodoUpdate
from service import TodoService


def get_todo_service(request: Request) -> TodoService:
    """Dependency: service téhle instance aplikace (create_app ji uloží do app.state)."""
    service: TodoService = request.app.state.todo_service  # app.state je netypované (Any)
    return service


# Alias, ať se `Annotated[..., Depends(...)]` neopisuje do každého handleru.
TodoServiceDep = Annotated[TodoService, Depends(get_todo_service)]

router = APIRouter(prefix="/todos", tags=["todos"])


# Handlery jsou `async def`: nic neblokují a běží na event loopu jeden po druhém,
# takže se o slovník v service nepoperou. S blokujícím DB driverem by to bylo `def`.
@router.post("", status_code=status.HTTP_201_CREATED)
async def create_todo(data: TodoCreate, service: TodoServiceDep) -> Todo:
    return service.create(data)


@router.get("")
async def list_todos(
    service: TodoServiceDep,
    done: bool | None = None,
    limit: Annotated[int, Query(ge=1, le=100)] = 50,
    offset: Annotated[int, Query(ge=0)] = 0,
) -> list[Todo]:
    return service.find(done=done, limit=limit, offset=offset)


@router.get("/{todo_id}")
async def get_todo(todo_id: UUID, service: TodoServiceDep) -> Todo:  # ne-UUID v cestě → 422
    return service.get(todo_id)


@router.patch("/{todo_id}")
async def update_todo(todo_id: UUID, patch: TodoUpdate, service: TodoServiceDep) -> Todo:
    return service.update(todo_id, patch)


@router.delete("/{todo_id}", status_code=status.HTTP_204_NO_CONTENT)
async def delete_todo(todo_id: UUID, service: TodoServiceDep) -> None:
    service.delete(todo_id)
