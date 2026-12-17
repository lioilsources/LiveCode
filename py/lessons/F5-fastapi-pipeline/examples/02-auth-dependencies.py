# Example 02 — autentizace + autorizace jako dependencies:
# API klíč → current user → kontrola role, veřejná routa, 401 vs 403.
#
#   uv run python lessons/F5-fastapi-pipeline/examples/02-auth-dependencies.py
#
# Nest: globální AuthGuard + @Public() + @Roles() + @CurrentUser().
# FastAPI: jeden řetěz dependencies. Co je chráněné, určuje to, kam dependency pověsíš.
from collections.abc import Callable
from typing import Annotated

from fastapi import APIRouter, Depends, FastAPI, HTTPException, status
from fastapi.security import APIKeyHeader
from fastapi.testclient import TestClient
from pydantic import BaseModel


class User(BaseModel):
    id: int
    name: str
    roles: list[str]


# „databáze" klíčů — v reálu tabulka nebo ověření JWT
API_KEYS: dict[str, User] = {
    "k-alice": User(id=1, name="alice", roles=["admin"]),
    "k-bob": User(id=2, name="bob", roles=[]),
}

calls: list[str] = []  # jen pro example: kolikrát která dependency běžela

# ── 1) schéma: odkud se bere credential ────────────────────────────────────
# auto_error=False → při chybějící hlavičce vrátí None a o chybě rozhodneš sám.
# (S auto_error=True hodí schéma samo 401 {"detail": "Not authenticated"}.)
api_key_header = APIKeyHeader(name="X-API-Key", auto_error=False)


# ── 2) autentizace: kdo jsi → 401 ──────────────────────────────────────────
def get_current_user(key: Annotated[str | None, Depends(api_key_header)]) -> User:
    calls.append("get_current_user")
    user = API_KEYS.get(key) if key else None
    if user is None:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="invalid or missing API key",
            headers={"WWW-Authenticate": "APIKey"},  # 401 má říct, jak se přihlásit
        )
    return user


CurrentUser = Annotated[User, Depends(get_current_user)]  # ≈ @CurrentUser()


# ── 3) autorizace: smíš to → 403 ───────────────────────────────────────────
def require_role(role: str) -> Callable[[User], User]:
    """Továrna: vrátí dependency pro konkrétní roli (≈ @Roles('admin') + RolesGuard)."""

    def checker(user: CurrentUser) -> User:  # staví na get_current_user → 401 má přednost
        calls.append(f"require_role({role})")
        if role not in user.roles:
            raise HTTPException(status_code=status.HTTP_403_FORBIDDEN, detail=f"requires role: {role}")
        return user

    return checker


# ── routy ──────────────────────────────────────────────────────────────────
public = APIRouter()  # nic na něm nevisí → veřejné
private = APIRouter(dependencies=[Depends(get_current_user)])  # celý router chce přihlášení


@public.get("/cats")
def list_cats() -> list[str]:
    return ["Mourek", "Micka"]


@private.get("/me")
def me(user: CurrentUser) -> User:
    # get_current_user je na routeru i tady, v rámci requestu ale běží JEDNOU (cache)
    return user


@private.get("/me/name")
def my_name(user: CurrentUser) -> dict[str, str]:
    return {"name": user.name}


@private.delete("/cats/{cat_id}", status_code=204, dependencies=[Depends(require_role("admin"))])
def remove_cat(cat_id: int) -> None:
    return None


app = FastAPI()
app.include_router(public)
app.include_router(private)


def call(client: TestClient, method: str, path: str, key: str | None = None) -> None:
    calls.clear()
    res = client.request(method, path, headers={"X-API-Key": key} if key else {})
    challenge = res.headers.get("www-authenticate")
    extra = f"  [WWW-Authenticate: {challenge}]" if challenge else ""
    print(f"{method:<6} {path:<9} {key or '-':<8} → {res.status_code} {res.text}{extra}")
    print(f"{'':<27}dependencies: {calls}")


if __name__ == "__main__":
    client = TestClient(app)
    call(client, "GET", "/cats")  #                  veřejné
    call(client, "GET", "/me")  #                    bez klíče → 401
    call(client, "GET", "/me", "nope")  #            neplatný → 401
    call(client, "GET", "/me", "k-bob")
    call(client, "GET", "/me/name", "k-bob")
    call(client, "DELETE", "/cats/1", "k-bob")  #    přihlášen, ale bez role → 403
    call(client, "DELETE", "/cats/1", "k-alice")
    call(client, "DELETE", "/cats/abc", "k-bob")  #  403 má přednost před 422
    call(client, "DELETE", "/cats/abc")  #           a 401 před obojím

    scheme = app.openapi()["components"]["securitySchemes"]
    print(f"\nOpenAPI securitySchemes: {scheme}")

# Výstup:
#
# GET    /cats     -        → 200 ["Mourek","Micka"]
#                            dependencies: []
# GET    /me       -        → 401 {"detail":"invalid or missing API key"}  [WWW-Authenticate: APIKey]
#                            dependencies: ['get_current_user']
# GET    /me       nope     → 401 {"detail":"invalid or missing API key"}  [WWW-Authenticate: APIKey]
#                            dependencies: ['get_current_user']
# GET    /me       k-bob    → 200 {"id":2,"name":"bob","roles":[]}
#                            dependencies: ['get_current_user']
# GET    /me/name  k-bob    → 200 {"name":"bob"}
#                            dependencies: ['get_current_user']
# DELETE /cats/1   k-bob    → 403 {"detail":"requires role: admin"}
#                            dependencies: ['get_current_user', 'require_role(admin)']
# DELETE /cats/1   k-alice  → 204
#                            dependencies: ['get_current_user', 'require_role(admin)']
# DELETE /cats/abc k-bob    → 403 {"detail":"requires role: admin"}
#                            dependencies: ['get_current_user', 'require_role(admin)']
# DELETE /cats/abc -        → 401 {"detail":"invalid or missing API key"}  [WWW-Authenticate: APIKey]
#                            dependencies: ['get_current_user']
#
# OpenAPI securitySchemes: {'APIKeyHeader': {'type': 'apiKey', 'in': 'header', 'name': 'X-API-Key'}}
#
# Všimni si:
# - 401 = nevím, kdo jsi (chybí / neplatný klíč), 403 = vím, kdo jsi, ale nesmíš,
# - require_role nikdy nevrátí 403 nepřihlášenému: závisí na get_current_user a ta hodí 401 dřív,
# - get_current_user je na routeru i v parametru handleru, přesto běží jednou za request,
# - /cats/abc: dependencies (401, 403) se vyhodnotí dřív než path parametr routy (422),
# - schéma APIKeyHeader se samo propsalo do OpenAPI → tlačítko Authorize v /docs.
