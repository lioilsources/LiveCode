# Example 03 — Depends: DI bez containeru. Graf závislostí = funkce, které se
# navzájem žádají v parametrech; FastAPI ho vyřeší znovu při každém requestu.
#
#   uv run python lessons/F4-fastapi-basics/examples/03-depends.py
#
# Ukazuje: dependency jako funkci i třídu, sub-dependency, cache v rámci jednoho
# requestu, singleton přes lru_cache, `yield` (setup / teardown, pořadí LIFO)
# a dependency_overrides.
from collections.abc import Iterator
from functools import lru_cache
from typing import Annotated

from fastapi import Depends, FastAPI, Header, HTTPException, Query
from fastapi.testclient import TestClient

log: list[str] = []  # co se kdy zavolalo


# --- 1) singleton: lru_cache = jedna instance na proces ---------------------


class Settings:
    def __init__(self, page_size: int = 20) -> None:
        log.append("Settings() vytvořeno")
        self.page_size = page_size


@lru_cache
def get_settings() -> Settings:
    return Settings()


# --- 2) funkce jako dependency + cache v rámci requestu ---------------------


def get_request_id(x_request_id: Annotated[str | None, Header()] = None) -> str:
    # dependency si bere parametry stejně jako path operation (tady hlavičku)
    log.append("get_request_id()")
    return x_request_id or "generated-id"  # `or` schválně: i prázdná hlavička = nemám


type RequestId = Annotated[str, Depends(get_request_id)]  # alias: napíšeš jednou


def get_logger_prefix(request_id: RequestId) -> str:  # sub-dependency
    return f"[{request_id}]"


# --- 3) třída jako dependency: FastAPI čte signaturu __init__ ---------------


class Pagination:
    def __init__(
        self,
        settings: Annotated[Settings, Depends(get_settings)],
        limit: Annotated[int | None, Query(ge=1, le=100)] = None,
        offset: Annotated[int, Query(ge=0)] = 0,
    ) -> None:
        self.limit = limit if limit is not None else settings.page_size
        self.offset = offset


# --- 4) yield: setup před handlerem, teardown po něm (≈ defer) --------------


def get_db_session() -> Iterator[str]:
    log.append("session: open")
    try:
        yield "session-1"  # ← tady běží handler
        log.append("session: commit")
    except Exception as exc:
        log.append(f"session: rollback ({type(exc).__name__})")
        raise  # vždy pošli dál, jinak ze 409 uděláš 500
    finally:
        log.append("session: close")


def get_unit_of_work(session: Annotated[str, Depends(get_db_session)]) -> Iterator[str]:
    log.append("uow: start")
    try:
        yield f"uow({session})"
    finally:
        log.append("uow: end")


app = FastAPI()


@app.get("/books")
async def list_books(
    page: Annotated[Pagination, Depends()],  # Depends() bez argumentu = Depends(Pagination)
    request_id: RequestId,
    prefix: Annotated[str, Depends(get_logger_prefix)],
) -> dict[str, object]:
    log.append("handler list_books")
    return {"limit": page.limit, "offset": page.offset, "request_id": request_id, "prefix": prefix}


@app.post("/orders", status_code=201)
async def create_order(uow: Annotated[str, Depends(get_unit_of_work)], fail: bool = False) -> dict[str, str]:
    log.append("handler create_order")
    if fail:
        raise HTTPException(status_code=409, detail="out of stock")
    return {"saved_in": uow}


def run(client: TestClient, method: str, url: str, headers: dict[str, str] | None = None) -> None:
    log.clear()
    res = client.request(method, url, headers=headers)
    print(f"{method} {url} → {res.status_code} {res.text}")
    for line in log:
        print(f"    {line}")


if __name__ == "__main__":
    client = TestClient(app)

    print("### třída + funkce + sub-dependency; get_request_id jen 1× na request")
    run(client, "GET", "/books")
    run(client, "GET", "/books?limit=5&offset=10", headers={"X-Request-Id": "abc-1"})
    run(client, "GET", "/books?limit=500")

    print("\n### yield: setup → handler → teardown v opačném pořadí")
    run(client, "POST", "/orders")
    run(client, "POST", "/orders?fail=true")

    print("\n### dependency_overrides: v testu vyměníš uzel grafu")
    app.dependency_overrides[get_settings] = lambda: Settings(page_size=3)
    run(client, "GET", "/books")
    app.dependency_overrides.clear()
    run(client, "GET", "/books")


# Výstup:
#
# ### třída + funkce + sub-dependency; get_request_id jen 1× na request
# GET /books → 200 {"limit":20,"offset":0,"request_id":"generated-id","prefix":"[generated-id]"}
#     Settings() vytvořeno
#     get_request_id()
#     handler list_books
# GET /books?limit=5&offset=10 → 200 {"limit":5,"offset":10,"request_id":"abc-1","prefix":"[abc-1]"}
#     get_request_id()
#     handler list_books
# GET /books?limit=500 → 422 {"detail":[{"type":"less_than_equal","loc":["query","limit"],"msg":"Input should be less than or equal to 100","input":"500","ctx":{"le":100}}]}
#     get_request_id()
#
# ### yield: setup → handler → teardown v opačném pořadí
# POST /orders → 201 {"saved_in":"uow(session-1)"}
#     session: open
#     uow: start
#     handler create_order
#     uow: end
#     session: commit
#     session: close
# POST /orders?fail=true → 409 {"detail":"out of stock"}
#     session: open
#     uow: start
#     handler create_order
#     uow: end
#     session: rollback (HTTPException)
#     session: close
#
# ### dependency_overrides: v testu vyměníš uzel grafu
# GET /books → 200 {"limit":3,"offset":0,"request_id":"generated-id","prefix":"[generated-id]"}
#     Settings() vytvořeno
#     get_request_id()
#     handler list_books
# GET /books → 200 {"limit":20,"offset":0,"request_id":"generated-id","prefix":"[generated-id]"}
#     get_request_id()
#     handler list_books
