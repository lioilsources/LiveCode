"""Pydantic modely = tvar a validace dat na hranici API."""

from datetime import datetime
from typing import Annotated
from uuid import UUID

from pydantic import BaseModel, ConfigDict, StringConstraints, field_validator

# Nejdřív ořez, potom délka: "   " neprojde a "  a  " se uloží jako "a".
Title = Annotated[str, StringConstraints(strip_whitespace=True, min_length=1, max_length=200)]
Description = Annotated[str, StringConstraints(max_length=1000)]


class TodoCreate(BaseModel):
    # Default je neznámá pole tiše zahodit. "forbid" z nich udělá 422.
    model_config = ConfigDict(extra="forbid")

    title: Title
    description: Description | None = None
    done: bool = False


class TodoUpdate(BaseModel):
    """PATCH: všechno volitelné. Co klient opravdu poslal, řekne `exclude_unset`."""

    model_config = ConfigDict(extra="forbid")

    title: Title | None = None
    description: Description | None = None  # explicitní null = smazat popis
    done: bool | None = None

    @field_validator("title", "done")
    @classmethod
    def _not_null(cls, value: object) -> object:
        # Validátor běží jen pro POSLANÁ pole (default se nevaliduje): vynechané
        # pole projde, explicitní null dostane 422. Bez toho by PATCH {"title": null}
        # uložil todo bez názvu.
        if value is None:
            raise ValueError("must not be null")
        return value


class Todo(BaseModel):
    """Uložený záznam i tvar odpovědi. S databází by to byly dvě třídy:
    ORM entita a response model s `from_attributes=True`.
    """

    id: UUID
    title: str
    description: str | None
    done: bool
    created_at: datetime
    updated_at: datetime
