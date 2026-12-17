"""Tvary dat na hranici aplikace. `User` a `Page` jsou dané; do `UserCreate` a `ListUsersQuery` doplň validaci."""

from typing import Literal

from pydantic import BaseModel

type Role = Literal["admin", "member"]


class User(BaseModel):  # DANÉ
    id: int
    name: str
    email: str
    role: Role


class Page[T](BaseModel):  # DANÉ
    items: list[T]
    total: int
    page: int
    size: int


# TODO: name   bez okrajových mezer, 1..100 znaků
#       email  bez okrajových mezer, malými písmeny, tvar x@y.z bez mezer, max 254 znaků
#       role   jen "admin" | "member" (to už hlídá typ)
#       neznámé pole je chyba
class UserCreate(BaseModel):
    name: str
    email: str
    role: Role


# TODO: page >= 1, size 1..100, neznámý parametr je chyba (defaulty nech)
class ListUsersQuery(BaseModel):
    page: int = 1
    size: int = 10
    role: Role | None = None
