# DRILL 03 — repository: Protocol jako port + in-memory implementace
#
# Napiš:
#
#   @dataclass(frozen=True)
#   class User:
#       id: int
#       email: str
#       name: str
#
#   class DuplicateEmailError(Exception)
#
#   class UserRepository(Protocol):                 # port: jen signatury a `...`
#       def add(self, email: str, name: str) -> User: ...
#       def get(self, user_id: int) -> User | None: ...
#       def list_all(self) -> list[User]: ...
#
#   class InMemoryUserRepository:                   # z portu nedědí (structural typing, jako v Go)
#       - data v `dict[int, User]` na INSTANCI (v `__init__`), id od 1
#       - add: e-mail už existuje → DuplicateEmailError a nic se neuloží
#       - get: neznámé id → None (ne KeyError)
#       - list_all: nový list seřazený podle e-mailu
#
# Sval: `class X(Protocol)`, stav v `__init__` (ne na třídě), `dict.get`,
#       `sorted(..., key=lambda u: u.email)`.
# Past: metodu nepojmenuj `list`. Ve třídě by přestínila builtin a `-> list[User]` o metodu níž
#       spadne na `'function' object is not subscriptable`.
#
#   uv run pytest lessons/F6-testing-data/drills/03-repository
