"""Tvary dat na hranici aplikace. Co projde těmihle modely, je už zvalidované a normalizované."""

from typing import Annotated, Literal

from pydantic import BaseModel, ConfigDict, Field, StringConstraints

type Role = Literal["admin", "member"]

EMAIL_PATTERN = r"^[^@\s]+@[^@\s]+\.[^@\s]+$"


class User(BaseModel):
    id: int
    name: str
    email: str
    role: Role


class Page[T](BaseModel):
    items: list[T]
    total: int
    page: int
    size: int


class UserCreate(BaseModel):
    model_config = ConfigDict(extra="forbid")

    name: Annotated[str, StringConstraints(strip_whitespace=True, min_length=1, max_length=100)]
    # pořadí uvnitř Pydanticu: strip → délka → pattern → lower
    email: Annotated[
        str,
        StringConstraints(strip_whitespace=True, to_lower=True, max_length=254, pattern=EMAIL_PATTERN),
    ]
    role: Role


class ListUsersQuery(BaseModel):
    model_config = ConfigDict(extra="forbid")

    page: int = Field(default=1, ge=1)
    size: int = Field(default=10, ge=1, le=100)  # horní mez: klient si nesmí říct o milion řádků
    role: Role | None = None
