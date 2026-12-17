"""Tvar dat: co přijde (BookCreate, BookUpdate) a co odejde (Book)."""

from typing import Annotated, Self

from pydantic import BaseModel, ConfigDict, Field, model_validator

# Omezení napsaná jednou a použitá v Create i Update: Pydantic nemá PartialType.
type Title = Annotated[str, Field(min_length=1, max_length=200)]
type Author = Annotated[str, Field(min_length=1, max_length=100)]
type Isbn = Annotated[str, Field(pattern=r"^\d{13}$")]
type Year = Annotated[int, Field(ge=1450, le=2100, strict=True)]  # strict: "1965" neprojde


class BookCreate(BaseModel):
    model_config = ConfigDict(extra="forbid")

    title: Title
    author: Author
    isbn: Isbn
    year: Year
    tags: list[str] = []  # Pydantic default pro každou instanci kopíruje


class BookUpdate(BaseModel):
    model_config = ConfigDict(extra="forbid")

    title: Title | None = None
    author: Author | None = None
    isbn: Isbn | None = None
    year: Year | None = None
    tags: list[str] | None = None

    @model_validator(mode="after")
    def reject_explicit_null(self) -> Self:
        # `| None` je tu jen kvůli "neposláno". Poslané null by exclude_unset pustil
        # dál a model_copy(update=...) nevaliduje → kniha s title=None. Proto 422.
        nulls = sorted(name for name in self.model_fields_set if getattr(self, name) is None)
        if nulls:
            raise ValueError(f"null is not allowed: {', '.join(nulls)}")
        return self


class Book(BaseModel):
    id: int
    title: str
    author: str
    isbn: str
    year: int
    tags: list[str]
