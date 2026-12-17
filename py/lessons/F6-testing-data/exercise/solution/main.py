"""HTTP vrstva: app factory, dependencies, tenké routy, překlad doménových chyb na status kódy."""

from typing import Annotated

from fastapi import APIRouter, Depends, FastAPI, Query, Request, Response
from fastapi.responses import JSONResponse

from repository import InMemoryUserRepository, UserRepository
from schemas import ListUsersQuery, Page, User, UserCreate
from service import EmailTakenError, UserNotFoundError, UserService


def get_repo(request: Request) -> UserRepository:
    repo: UserRepository = request.app.state.repo  # repozitář TÉTO app, ne modulová proměnná
    return repo


def get_service(repo: Annotated[UserRepository, Depends(get_repo)]) -> UserService:
    return UserService(repo)


type ServiceDep = Annotated[UserService, Depends(get_service)]

router = APIRouter(prefix="/users", tags=["users"])


@router.get("")
async def list_users(query: Annotated[ListUsersQuery, Query()], service: ServiceDep) -> Page[User]:
    return await service.list_users(query)


@router.get("/{user_id}")
async def get_user(user_id: int, service: ServiceDep) -> User:
    return await service.get_user(user_id)


@router.post("", status_code=201)
async def create_user(data: UserCreate, service: ServiceDep, response: Response) -> User:
    user = await service.create_user(data)
    response.headers["Location"] = f"/users/{user.id}"
    return user


async def not_found_handler(_request: Request, exc: Exception) -> JSONResponse:
    return JSONResponse(status_code=404, content={"detail": str(exc)})


async def conflict_handler(_request: Request, exc: Exception) -> JSONResponse:
    return JSONResponse(status_code=409, content={"detail": str(exc)})


def create_app() -> FastAPI:
    app = FastAPI(title="Users API")
    app.state.repo = InMemoryUserRepository()  # každé volání create_app() = čerstvá data
    app.include_router(router)
    app.add_exception_handler(UserNotFoundError, not_found_handler)
    app.add_exception_handler(EmailTakenError, conflict_handler)
    return app
