# Example 01 — path operations: parametry z type hintů, automatická konverze, 422.
#
#   uv run python lessons/F4-fastapi-basics/examples/01-routes-params.py
#
# Ukazuje: path / query / header parametry, defaulty, omezení přes Query(...),
# pořadí rout a jak vypadá odpověď při chybě validace. Rozdíl proti Nestu:
# tam `@Param('id') id: number` nic nekonvertoval, tady hint `int` opravdu platí.
# Handlery jsou `async def`, protože nic neblokují; kdy psát `def`, ukazuje example 04.
import json
from typing import Annotated

from fastapi import FastAPI, Header, Query
from fastapi.testclient import TestClient

app = FastAPI()


@app.get("/health")
async def health() -> dict[str, str]:
    return {"status": "ok"}  # dict → JSON, status 200. Žádné `w.Write`, žádné `res.json()`.


@app.get("/items/count")  # statická cesta PŘED parametrickou
async def count_items() -> dict[str, int]:
    return {"count": 3}


@app.get("/items/{item_id}")
async def get_item(item_id: int, verbose: bool = False) -> dict[str, object]:
    # item_id je v cestě → path parametr. Hint `int` = převod "42" → 42 + validace.
    # verbose v cestě není a je to skalár → query parametr; default = volitelný.
    return {"id": item_id, "python_type": type(item_id).__name__, "verbose": verbose}


@app.get("/items")
async def list_items(
    q: str | None = None,  # volitelný, protože má default
    limit: Annotated[int, Query(ge=1, le=100)] = 20,  # omezení: 1..100
    tag: Annotated[list[str] | None, Query()] = None,  # ?tag=a&tag=b → ["a", "b"]
) -> dict[str, object]:
    return {"q": q, "limit": limit, "tag": tag}


@app.get("/search")
async def search(q: str) -> dict[str, str]:
    return {"q": q}  # bez defaultu = POVINNÝ query parametr


@app.get("/whoami")
async def whoami(
    x_request_id: Annotated[str | None, Header()] = None,  # x_request_id ↔ X-Request-Id
    user_agent: Annotated[str | None, Header()] = None,
) -> dict[str, str | None]:
    return {"request_id": x_request_id, "user_agent": user_agent}


@app.get("/users/{user_id}")
async def get_user(user_id: int) -> dict[str, int]:
    return {"id": user_id}


@app.get("/users/me")  # 🧨 pozdě: routy se zkouší shora, /users/me chytí ta nad tím
async def get_me() -> dict[str, str]:
    return {"id": "me"}


def show(client: TestClient, method: str, url: str, headers: dict[str, str] | None = None) -> None:
    res = client.request(method, url, headers=headers)
    print(f"{method} {url} → {res.status_code} {res.text}")


if __name__ == "__main__":
    client = TestClient(app)

    print("### path + query: konverze podle hintu")
    show(client, "GET", "/health")
    show(client, "GET", "/items/42")
    show(client, "GET", "/items/42?verbose=yes")  # bool bere true/1/yes/on
    show(client, "GET", "/items/count")
    show(client, "GET", "/items")
    show(client, "GET", "/items?q=dune&limit=5&tag=scifi&tag=classic")

    print("\n### 422: validaci udělal FastAPI, handler se vůbec nezavolal")
    show(client, "GET", "/items/abc")
    show(client, "GET", "/items?limit=0")
    show(client, "GET", "/search")
    show(client, "GET", "/users/me")

    print("\n### tělo 422: detail = seznam VŠECH chyb, každá má type / loc / msg / input")
    res = client.get("/items/abc?verbose=maybe")
    for err in res.json()["detail"]:
        print("  ", json.dumps(err))

    print("\n### hlavičky")
    show(client, "GET", "/whoami", headers={"X-Request-Id": "abc-1"})
    show(client, "GET", "/whoami")

    print("\n### co nedefinuješ, řeší Starlette")
    show(client, "GET", "/nope")
    show(client, "POST", "/health")


# Výstup:
#
# ### path + query: konverze podle hintu
# GET /health → 200 {"status":"ok"}
# GET /items/42 → 200 {"id":42,"python_type":"int","verbose":false}
# GET /items/42?verbose=yes → 200 {"id":42,"python_type":"int","verbose":true}
# GET /items/count → 200 {"count":3}
# GET /items → 200 {"q":null,"limit":20,"tag":null}
# GET /items?q=dune&limit=5&tag=scifi&tag=classic → 200 {"q":"dune","limit":5,"tag":["scifi","classic"]}
#
# ### 422: validaci udělal FastAPI, handler se vůbec nezavolal
# GET /items/abc → 422 {"detail":[{"type":"int_parsing","loc":["path","item_id"],"msg":"Input should be a valid integer, unable to parse string as an integer","input":"abc"}]}
# GET /items?limit=0 → 422 {"detail":[{"type":"greater_than_equal","loc":["query","limit"],"msg":"Input should be greater than or equal to 1","input":"0","ctx":{"ge":1}}]}
# GET /search → 422 {"detail":[{"type":"missing","loc":["query","q"],"msg":"Field required","input":null}]}
# GET /users/me → 422 {"detail":[{"type":"int_parsing","loc":["path","user_id"],"msg":"Input should be a valid integer, unable to parse string as an integer","input":"me"}]}
#
# ### tělo 422: detail = seznam VŠECH chyb, každá má type / loc / msg / input
#    {"type": "int_parsing", "loc": ["path", "item_id"], "msg": "Input should be a valid integer, unable to parse string as an integer", "input": "abc"}
#    {"type": "bool_parsing", "loc": ["query", "verbose"], "msg": "Input should be a valid boolean, unable to interpret input", "input": "maybe"}
#
# ### hlavičky
# GET /whoami → 200 {"request_id":"abc-1","user_agent":"testclient"}
# GET /whoami → 200 {"request_id":null,"user_agent":"testclient"}
#
# ### co nedefinuješ, řeší Starlette
# GET /nope → 404 {"detail":"Not Found"}
# POST /health → 405 {"detail":"Method Not Allowed"}
