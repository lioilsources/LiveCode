"""Tvar dat: co přijde (BookCreate, BookUpdate) a co odejde (Book).

TODO: doplň omezení podle README.md. Teď modely berou všechno, co sedí typem:
prázdný title, rok 3000, pole navíc i year poslaný jako string.
"""

from pydantic import BaseModel


class BookCreate(BaseModel):
    # TODO: title 1–200 znaků, author 1–100, isbn přesně 13 číslic,
    #       year 1450–2100 a žádný převod ze stringu, neznámé pole = chyba
    title: str
    author: str
    isbn: str
    year: int
    tags: list[str] = []


class BookUpdate(BaseModel):
    # TODO: stejná pravidla jako BookCreate, jen jsou všechna pole volitelná
    title: str | None = None
    author: str | None = None
    isbn: str | None = None
    year: int | None = None
    tags: list[str] | None = None


class Book(BaseModel):
    """Výstupní model: tohle API vrací. Hotové, neměň."""

    id: int
    title: str
    author: str
    isbn: str
    year: int
    tags: list[str]
