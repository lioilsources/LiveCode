"""Task 01 — Todo CRUD. Vzorové řešení.

Ručně: uv run uvicorn --app-dir tasks/01-todo-crud/solution --factory main:create_app
"""

from fastapi import FastAPI, Request, status
from fastapi.responses import JSONResponse

from routes import router
from service import TodoNotFound, TodoService


def create_app() -> FastAPI:
    """Nová aplikace s vlastním (prázdným) úložištěm. Test ji staví pro každý test znovu."""
    app = FastAPI(title="Todo API")
    # Stav patří instanci aplikace, ne modulu: globální `todos = {}` by sdílely
    # všechny testy i všechny aplikace v procesu.
    app.state.todo_service = TodoService()
    app.include_router(router)

    @app.exception_handler(TodoNotFound)
    async def todo_not_found(request: Request, exc: TodoNotFound) -> JSONResponse:
        # Jediné místo, kde se doménová chyba mění na HTTP. Stejný tvar jako HTTPException.
        return JSONResponse(status_code=status.HTTP_404_NOT_FOUND, content={"detail": str(exc)})

    return app
