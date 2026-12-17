"""HTTP vrstva: app factory, dependencies, tenké routy, překlad doménových chyb na status kódy."""

from fastapi import FastAPI, Request

from repository import UserRepository
from service import UserService


# TODO: vrať repozitář TÉTO app (request.app.state.repo).
#       Test ho přepisuje přes app.dependency_overrides[get_repo], routy proto nesmí k datům jinudy.
def get_repo(request: Request) -> UserRepository:
    raise NotImplementedError("TODO")


# TODO: UserService nad repozitářem z get_repo: přidej parametr `repo` s Depends(get_repo)
def get_service() -> UserService:
    raise NotImplementedError("TODO")


# TODO:
#   - app.state.repo = InMemoryUserRepository()        každé volání create_app() = čerstvá data
#   - GET  /users             → service.list_users     dotaz jako Annotated[ListUsersQuery, Query()]
#   - GET  /users/{user_id}   → service.get_user
#   - POST /users             → service.create_user    201 + hlavička Location: /users/{id}
#   - UserNotFoundError → 404, EmailTakenError → 409, tělo {"detail": str(exc)}
def create_app() -> FastAPI:
    app = FastAPI(title="Users API")
    return app
