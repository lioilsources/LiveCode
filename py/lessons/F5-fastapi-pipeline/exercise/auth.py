"""Autentizace API klíčem: hlavička X-API-Key → uživatel."""

from typing import Annotated

from fastapi import Depends
from pydantic import BaseModel


class User(BaseModel):
    id: str
    name: str


# API klíč → uživatel (v reálu tabulka / secret manager)
API_KEYS: dict[str, User] = {
    "key-alice": User(id="u1", name="alice"),
    "key-bob": User(id="u2", name="bob"),
}

# TODO: schéma pro hlavičku X-API-Key (fastapi.security.APIKeyHeader, auto_error=False)


def get_current_user() -> User:
    """TODO: klíč z hlavičky X-API-Key → uživatel z API_KEYS.

    Chybí nebo je neznámý → 401, detail "invalid or missing API key",
    hlavička WWW-Authenticate: APIKey. (Parametr s hlavičkou si doplň.)
    """
    raise NotImplementedError("TODO")


# hotové: handler napíše `user: CurrentUser` a dostane přihlášeného uživatele
CurrentUser = Annotated[User, Depends(get_current_user)]
