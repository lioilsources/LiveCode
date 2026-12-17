# Example 02 — Pydantic v2: model = DTO třída + ValidationPipe v jednom.
#
#   uv run python lessons/F4-fastapi-basics/examples/02-pydantic-models.py
#
# Ukazuje: omezení polí, lax vs strict konverzi ("123" → 123), validátory,
# ConfigDict (extra="forbid", strip, frozen), exclude_unset pro PATCH
# a response_model, který z odpovědi vyhodí tajné pole.
from typing import Annotated, Any, Self

from fastapi import FastAPI
from fastapi.testclient import TestClient
from pydantic import BaseModel, ConfigDict, Field, ValidationError, field_validator, model_validator

# Omezení jako pojmenovaný typ: napíšeš jednou, použiješ v Create i Update modelu.
type Title = Annotated[str, Field(min_length=1, max_length=200)]
type Year = Annotated[int, Field(ge=1450, le=2100)]


class BookCreate(BaseModel):
    model_config = ConfigDict(extra="forbid", str_strip_whitespace=True)

    title: Title
    isbn: str = Field(pattern=r"^\d{13}$")
    year: Year
    tags: list[str] = []  # Pydantic default kopíruje: tady mutable default NEVADÍ


class BookUpdate(BaseModel):  # žádný PartialType: pole opíšeš s `| None = None`
    model_config = ConfigDict(extra="forbid", str_strip_whitespace=True)

    title: Title | None = None
    year: Year | None = None
    tags: list[str] | None = None


class Book(BaseModel):
    model_config = ConfigDict(frozen=True)

    id: int
    title: str
    isbn: str
    year: int
    tags: list[str]


class Signup(BaseModel):
    email: str
    password: str = Field(min_length=8)
    password_again: str

    @field_validator("email")
    @classmethod
    def normalize_email(cls, value: str) -> str:
        # validátor smí hodnotu i ZMĚNIT (tady normalizace); chybu hlásí ValueError
        if "@" not in value:
            raise ValueError("must contain @")
        return value.lower()

    @model_validator(mode="after")
    def passwords_match(self) -> Self:
        # pravidlo přes víc polí; běží, až když všechna pole prošla
        if self.password != self.password_again:
            raise ValueError("passwords do not match")
        return self


class StrictAmount(BaseModel):
    model_config = ConfigDict(strict=True)

    amount: int


class LaxAmount(BaseModel):
    amount: int


def show_errors(label: str, model: type[BaseModel], data: dict[str, Any]) -> None:
    try:
        print(f"{label}: OK {model.model_validate(data)!r}")
    except ValidationError as exc:
        print(f"{label}: ❌ chyb: {exc.error_count()}")
        for err in exc.errors():
            print(f"    {err['loc']} {err['type']}: {err['msg']}")


# --- response_model: co klient NESMÍ vidět ---------------------------------


class UserRecord(BaseModel):  # tvar v úložišti
    id: int
    email: str
    password_hash: str


class UserOut(BaseModel):  # tvar pro klienta
    id: int
    email: str


app = FastAPI()
RECORD = UserRecord(id=1, email="a@example.com", password_hash="<bcrypt hash>")


@app.get("/leak")
async def leak() -> UserRecord:  # návratový typ = response model → vrátí VŠECHNA pole
    return RECORD


@app.get("/safe", response_model=UserOut)
async def safe() -> Any:  # response_model filtruje: co v UserOut není, ven nejde
    return RECORD


if __name__ == "__main__":
    print("### 1) omezení: model_validate = parsování i validace")
    dune = {"title": "  Dune  ", "isbn": "9780441013593", "year": 1965}
    show_errors("validní", BookCreate, dune)
    show_errors("nevalidní", BookCreate, {"title": "   ", "isbn": "123", "year": 1200, "price": 10})

    print("\n### 2) lax mode (default): co všechno projde jako int")
    samples: list[object] = ["123", " 12 ", "1_000", 123.0, True, 123.5, "12a", None]
    for raw in samples:
        try:
            print(f"    lax    {raw!r:8} → {LaxAmount.model_validate({'amount': raw}).amount!r}")
        except ValidationError as exc:
            print(f"    lax    {raw!r:8} ❌ {exc.errors()[0]['type']}")
    for raw in ["123", 123.0, True, 123]:
        try:
            print(f"    strict {raw!r:8} → {StrictAmount.model_validate({'amount': raw}).amount!r}")
        except ValidationError as exc:
            print(f"    strict {raw!r:8} ❌ {exc.errors()[0]['type']}")

    print("\n### 3) validátory")
    ok = {"email": "Reader@Example.COM", "password": "correct-horse", "password_again": "correct-horse"}
    show_errors("signup", Signup, ok)
    show_errors("bez @", Signup, {**ok, "email": "nope"})
    show_errors("hesla", Signup, {**ok, "password_again": "something-else"})

    print("\n### 4) frozen: model jde číst, ne měnit")
    book = Book(id=1, title="Dune", isbn="9780441013593", year=1965, tags=[])
    try:
        book.year = 1966  # type: ignore[misc]  # mypy: Property "year" defined in "Book" is read-only
    except ValidationError as exc:
        print(f"    book.year = 1966 ❌ {exc.errors()[0]['type']}")

    print("\n### 5) PATCH: exclude_unset rozliší 'neposláno' od 'posláno null'")
    patch = BookUpdate.model_validate({"year": 1966, "tags": None})
    print(f"    model_dump()                   {patch.model_dump()}")
    print(f"    model_dump(exclude_unset=True) {patch.model_dump(exclude_unset=True)}")
    print(f"    model_dump(exclude_none=True)  {patch.model_dump(exclude_none=True)}")
    print(f"    model_fields_set               {sorted(patch.model_fields_set)}")
    updated = book.model_copy(update={"year": 1966})
    print(f"    model_copy(update=…)           {updated!r}")
    broken = book.model_copy(update={"year": "not-a-year"})  # 🧨 model_copy NEVALIDUJE
    print(f"    model_copy s nesmyslem         year={broken.year!r}")

    print("\n### 6) response_model: stejný objekt, jiný tvar ven")
    client = TestClient(app)
    for path in ["/leak", "/safe"]:
        res = client.get(path)
        print(f"    GET {path} → {res.status_code} {res.text}")


# Výstup:
#
# ### 1) omezení: model_validate = parsování i validace
# validní: OK BookCreate(title='Dune', isbn='9780441013593', year=1965, tags=[])
# nevalidní: ❌ chyb: 4
#     ('title',) string_too_short: String should have at least 1 character
#     ('isbn',) string_pattern_mismatch: String should match pattern '^\d{13}$'
#     ('year',) greater_than_equal: Input should be greater than or equal to 1450
#     ('price',) extra_forbidden: Extra inputs are not permitted
#
# ### 2) lax mode (default): co všechno projde jako int
#     lax    '123'    → 123
#     lax    ' 12 '   → 12
#     lax    '1_000'  → 1000
#     lax    123.0    → 123
#     lax    True     → 1
#     lax    123.5    ❌ int_from_float
#     lax    '12a'    ❌ int_parsing
#     lax    None     ❌ int_type
#     strict '123'    ❌ int_type
#     strict 123.0    ❌ int_type
#     strict True     ❌ int_type
#     strict 123      → 123
#
# ### 3) validátory
# signup: OK Signup(email='reader@example.com', password='correct-horse', password_again='correct-horse')
# bez @: ❌ chyb: 1
#     ('email',) value_error: Value error, must contain @
# hesla: ❌ chyb: 1
#     () value_error: Value error, passwords do not match
#
# ### 4) frozen: model jde číst, ne měnit
#     book.year = 1966 ❌ frozen_instance
#
# ### 5) PATCH: exclude_unset rozliší 'neposláno' od 'posláno null'
#     model_dump()                   {'title': None, 'year': 1966, 'tags': None}
#     model_dump(exclude_unset=True) {'year': 1966, 'tags': None}
#     model_dump(exclude_none=True)  {'year': 1966}
#     model_fields_set               ['tags', 'year']
#     model_copy(update=…)           Book(id=1, title='Dune', isbn='9780441013593', year=1966, tags=[])
#     model_copy s nesmyslem         year='not-a-year'
#
# ### 6) response_model: stejný objekt, jiný tvar ven
#     GET /leak → 200 {"id":1,"email":"a@example.com","password_hash":"<bcrypt hash>"}
#     GET /safe → 200 {"id":1,"email":"a@example.com"}
