"""Task 01 — Todo CRUD. Zadání: README.md.

Ručně: uv run uvicorn --app-dir tasks/01-todo-crud --factory main:create_app --reload
"""

from fastapi import FastAPI


def create_app() -> FastAPI:
    """Nová aplikace s vlastním (prázdným) úložištěm. Test ji staví pro každý test znovu."""
    app = FastAPI(title="Todo API")
    # TODO: TodoService pro tuhle instanci aplikace, připojit router, TodoNotFound → 404
    return app
