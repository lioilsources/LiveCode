# Example 03 — doménový exception handler, přepsaný handler validace, lifespan
# s resource v app.state, settings z prostředí a jejich override.
#
#   uv run python lessons/F5-fastapi-pipeline/examples/03-handlers-lifespan-settings.py
#
# Proměnné prostředí si example nastavuje sám (APP_API_KEY, APP_PAGE_SIZE), ať je
# výstup pokaždé stejný. V reálu je dodá shell, docker compose nebo Kubernetes.
import os
from collections.abc import AsyncIterator
from contextlib import asynccontextmanager
from functools import lru_cache
from typing import Annotated

from fastapi import Depends, FastAPI, Request
from fastapi.exceptions import RequestValidationError
from fastapi.responses import JSONResponse
from fastapi.testclient import TestClient
from pydantic import BaseModel, Field, SecretStr, ValidationError
from pydantic_settings import BaseSettings, SettingsConfigDict


# ── config: prostředí čtené na JEDNOM místě, validované při startu ──────────
class Settings(BaseSettings):
    model_config = SettingsConfigDict(env_prefix="APP_")  # APP_API_KEY → api_key

    api_key: SecretStr  # bez defaultu = povinné; SecretStr se nevypíše do logu
    page_size: int = Field(default=20, ge=1, le=100)
    debug: bool = False


@lru_cache  # jedna instance na proces; prostředí se čte jen jednou
def get_settings() -> Settings:
    return Settings()


SettingsDep = Annotated[Settings, Depends(get_settings)]


# ── doména: žádný import z fastapi ─────────────────────────────────────────
class DomainError(Exception):
    code = "DOMAIN_ERROR"


class NotFoundError(DomainError):
    code = "NOT_FOUND"

    def __init__(self, entity: str, entity_id: object) -> None:
        super().__init__(f"{entity} {entity_id} not found")


class Cat(BaseModel):
    id: int
    name: str


class CatRepo:
    """Stojí za „connection pool": otevírá se při startu, zavírá při shutdownu."""

    def __init__(self) -> None:
        self.connected = False
        self._cats = {1: Cat(id=1, name="Mourek"), 2: Cat(id=2, name="Micka"), 3: Cat(id=3, name="Líza")}

    async def connect(self) -> None:
        self.connected = True

    async def close(self) -> None:
        self.connected = False

    def get(self, cat_id: int) -> Cat:
        cat = self._cats.get(cat_id)
        if cat is None:
            raise NotFoundError("cat", cat_id)
        return cat

    def first(self, limit: int) -> list[Cat]:
        return list(self._cats.values())[:limit]


# ── lifespan: vše před yield = startup, vše za yield = shutdown ─────────────
@asynccontextmanager
async def lifespan(app: FastAPI) -> AsyncIterator[None]:
    settings = get_settings()  # chybná konfigurace shodí START, ne první request
    repo = CatRepo()
    await repo.connect()
    app.state.repo = repo
    print(f"[lifespan] startup  (page_size={settings.page_size}, api_key={settings.api_key})")
    try:
        yield
    finally:
        await repo.close()
        print("[lifespan] shutdown (repo zavřené)")


def get_repo(request: Request) -> CatRepo:
    repo: CatRepo = request.app.state.repo  # app.state je netypovaný pytel → anotace
    return repo


RepoDep = Annotated[CatRepo, Depends(get_repo)]

app = FastAPI(lifespan=lifespan)


# ── exception handlery: jediné místo, kde se doména potká s HTTP ────────────
STATUS_BY_ERROR: dict[type[DomainError], int] = {NotFoundError: 404}


def error_body(code: str, message: str) -> dict[str, dict[str, str]]:
    return {"error": {"code": code, "message": message}}


@app.exception_handler(DomainError)  # chytí i potomky (hledá se po MRO)
async def on_domain_error(request: Request, exc: DomainError) -> JSONResponse:
    return JSONResponse(error_body(exc.code, str(exc)), status_code=STATUS_BY_ERROR.get(type(exc), 400))


@app.exception_handler(RequestValidationError)  # přepíše defaultní 422 {"detail": [...]}
async def on_validation_error(request: Request, exc: RequestValidationError) -> JSONResponse:
    first = exc.errors()[0]
    where = ".".join(str(part) for part in first["loc"])
    # tady měníme i status na 400; nech 422, nebo dej 400 — hlavně v celém API stejně
    return JSONResponse(error_body("VALIDATION", f"{where}: {first['msg']}"), status_code=400)


# ── routy ──────────────────────────────────────────────────────────────────
@app.get("/cats")
def list_cats(repo: RepoDep, settings: SettingsDep) -> list[Cat]:
    return repo.first(limit=settings.page_size)


@app.get("/cats/{cat_id}")
def get_cat(cat_id: int, repo: RepoDep) -> Cat:
    return repo.get(cat_id)  # hází NotFoundError; handler ji přeloží na 404


@app.get("/boom")
def boom() -> None:
    raise RuntimeError("password=hunter2")  # výjimka, na kterou žádný handler není


def show(client: TestClient, path: str) -> None:
    res = client.get(path)
    print(f"GET {path:<10} → {res.status_code} {res.text}  [{res.headers['content-type']}]")


if __name__ == "__main__":
    print("### 1) settings: fail fast")
    os.environ.pop("APP_API_KEY", None)
    try:
        Settings()
    except ValidationError as exc:
        err = exc.errors()[0]
        print(f"bez APP_API_KEY:  ValidationError {err['loc']} {err['msg']}")
    os.environ["APP_API_KEY"] = "s3cret"
    os.environ["APP_PAGE_SIZE"] = "500"
    try:
        Settings()
    except ValidationError as exc:
        err = exc.errors()[0]
        print(f"APP_PAGE_SIZE=500: ValidationError {err['loc']} {err['msg']}")
    os.environ["APP_PAGE_SIZE"] = "2"
    print(f"v pořádku:        {get_settings()!r}")

    print("\n### 2) bez `with` lifespan neproběhne")
    try:
        TestClient(app).get("/cats/1")
    except AttributeError as exc:
        print(f"AttributeError: {exc}")

    print("\n### 3) lifespan + handlery")
    # raise_server_exceptions=False: chceme vidět 500 tak, jak ji vidí klient
    with TestClient(app, raise_server_exceptions=False) as client:
        show(client, "/cats/1")
        show(client, "/cats/42")  #   doménová chyba → 404
        show(client, "/cats/abc")  #  validace → náš tvar, 400
        show(client, "/boom")  #      nezachycená → 500 bez detailů
        show(client, "/cats")  #      page_size=2 z prostředí

        print("\n### 4) override settings (takhle to dělá test)")
        app.dependency_overrides[get_settings] = lambda: Settings(api_key=SecretStr("test"), page_size=1)
        show(client, "/cats")
        app.dependency_overrides.clear()
    print(f"repo po shutdownu: connected={app.state.repo.connected}")

# Výstup:
#
# ### 1) settings: fail fast
# bez APP_API_KEY:  ValidationError ('api_key',) Field required
# APP_PAGE_SIZE=500: ValidationError ('page_size',) Input should be less than or equal to 100
# v pořádku:        Settings(api_key=SecretStr('**********'), page_size=2, debug=False)
#
# ### 2) bez `with` lifespan neproběhne
# AttributeError: 'State' object has no attribute 'repo'
#
# ### 3) lifespan + handlery
# [lifespan] startup  (page_size=2, api_key=**********)
# GET /cats/1    → 200 {"id":1,"name":"Mourek"}  [application/json]
# GET /cats/42   → 404 {"error":{"code":"NOT_FOUND","message":"cat 42 not found"}}  [application/json]
# GET /cats/abc  → 400 {"error":{"code":"VALIDATION","message":"path.cat_id: Input should be a valid integer, unable to parse string as an integer"}}  [application/json]
# GET /boom      → 500 Internal Server Error  [text/plain; charset=utf-8]
# GET /cats      → 200 [{"id":1,"name":"Mourek"},{"id":2,"name":"Micka"}]  [application/json]
#
# ### 4) override settings (takhle to dělá test)
# GET /cats      → 200 [{"id":1,"name":"Mourek"}]  [application/json]
# [lifespan] shutdown (repo zavřené)
# repo po shutdownu: connected=False
#
# Všimni si:
# - chybějící nebo neplatná proměnná shodí už konstrukci Settings → proces nenastartuje,
# - SecretStr se v repr i ve výpisu maskuje; hodnotu dá až .get_secret_value(),
# - TestClient bez `with` lifespan nespustí → app.state.repo neexistuje,
# - handler na DomainError chytil potomka NotFoundError,
# - nezachycená výjimka = 500 "Internal Server Error" jako text/plain; text výjimky ven nejde,
# - override vrací Settings(...) s explicitními hodnotami; env se přitom dál čte pro pole,
#   která nezadáš (tady debug).
