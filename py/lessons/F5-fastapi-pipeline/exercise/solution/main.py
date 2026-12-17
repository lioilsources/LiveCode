"""HTTP vrstva: obálka, request id, mapování chyb, routy a jejich zapojení."""

import uuid
from typing import Annotated

from fastapi import APIRouter, Depends, FastAPI, Request, Response, status
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from pydantic import BaseModel, Field
from starlette.middleware.base import RequestResponseEndpoint

from auth import CurrentUser, User, get_current_user
from errors import AccessDeniedError, DomainError, NotFoundError
from projects import ProjectService


# ── tvar odpovědí ──────────────────────────────────────────────────────────
class Envelope[T](BaseModel):
    data: T


class ProjectOut(BaseModel):  # bez deploy_token → response_model ho ořízne
    id: str
    name: str
    owner_id: str


class ProjectCreate(BaseModel):
    name: str = Field(min_length=1)


# jediné místo, kde se doménová chyba potká s HTTP statusem
STATUS_BY_ERROR: dict[type[DomainError], int] = {
    NotFoundError: status.HTTP_404_NOT_FOUND,
    AccessDeniedError: status.HTTP_403_FORBIDDEN,
}


def error_response(request: Request, status_code: int, code: str, message: str) -> JSONResponse:
    body = {"error": {"code": code, "message": message, "request_id": request.state.request_id}}
    return JSONResponse(body, status_code=status_code)


# ── dependencies ───────────────────────────────────────────────────────────
def get_projects(request: Request) -> ProjectService:
    service: ProjectService = request.app.state.projects
    return service


Projects = Annotated[ProjectService, Depends(get_projects)]


# ── routy ──────────────────────────────────────────────────────────────────
public = APIRouter()
api = APIRouter(dependencies=[Depends(get_current_user)])  # vše pod ním chce klíč


@public.get("/health")
def health() -> dict[str, str]:
    return {"status": "ok"}


@api.get("/me", response_model=Envelope[User])
def me(user: CurrentUser) -> dict[str, object]:
    return {"data": user}


@api.get("/projects", response_model=Envelope[list[ProjectOut]])
def list_projects(user: CurrentUser, projects: Projects) -> dict[str, object]:
    return {"data": projects.list_for(user.id)}


@api.get("/projects/{project_id}", response_model=Envelope[ProjectOut])
def get_project(project_id: str, user: CurrentUser, projects: Projects) -> dict[str, object]:
    return {"data": projects.get_for(user.id, project_id)}


@api.post("/projects", status_code=status.HTTP_201_CREATED, response_model=Envelope[ProjectOut])
def create_project(body: ProjectCreate, user: CurrentUser, projects: Projects) -> dict[str, object]:
    return {"data": projects.create(user.id, body.name)}


# ── složení aplikace ───────────────────────────────────────────────────────
def create_app() -> FastAPI:
    app = FastAPI()
    app.state.projects = ProjectService()  # stav patří appce → čerstvá app = čerstvý stav

    @app.middleware("http")
    async def request_id(request: Request, call_next: RequestResponseEndpoint) -> Response:
        rid = request.headers.get("x-request-id") or uuid.uuid4().hex
        request.state.request_id = rid  # pro handlery a exception handlery
        response = await call_next(request)
        response.headers["X-Request-ID"] = rid
        return response

    @app.exception_handler(DomainError)
    async def on_domain_error(request: Request, exc: DomainError) -> JSONResponse:
        return error_response(request, STATUS_BY_ERROR.get(type(exc), 400), exc.code, str(exc))

    @app.exception_handler(RequestValidationError)
    async def on_validation_error(request: Request, exc: RequestValidationError) -> JSONResponse:
        first = exc.errors()[0]
        where = ".".join(str(part) for part in first["loc"])
        return error_response(request, 422, "VALIDATION", f"{where}: {first['msg']}")

    app.include_router(public)
    app.include_router(api)
    return app
