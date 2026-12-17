"""Autentizace API klíčem: hlavička X-API-Key → uživatel."""

from typing import Annotated

from fastapi import Depends, HTTPException, status
from fastapi.security import APIKeyHeader
from pydantic import BaseModel


class User(BaseModel):
    id: str
    name: str


# API klíč → uživatel (v reálu tabulka / secret manager)
API_KEYS: dict[str, User] = {
    "key-alice": User(id="u1", name="alice"),
    "key-bob": User(id="u2", name="bob"),
}

# auto_error=False: chybějící hlavička → None, o 401 rozhodneme sami (jedna zpráva pro oba případy)
api_key_header = APIKeyHeader(name="X-API-Key", auto_error=False)


def get_current_user(key: Annotated[str | None, Depends(api_key_header)]) -> User:
    user = API_KEYS.get(key) if key else None
    if user is None:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="invalid or missing API key",
            headers={"WWW-Authenticate": "APIKey"},
        )
    return user


CurrentUser = Annotated[User, Depends(get_current_user)]
