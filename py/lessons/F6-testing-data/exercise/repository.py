"""Port (Protocol) a jeho in-memory implementace."""

from typing import Protocol

from schemas import Role, User, UserCreate


class UserRepository(Protocol):
    """DANÉ — port: tohle jediné zná service. V produkci by vedle ležela SqlUserRepository."""

    async def find_page(self, *, role: Role | None, offset: int, limit: int) -> tuple[list[User], int]:
        """Vrátí (stránku seřazenou podle id, počet VŠECH uživatelů odpovídajících filtru)."""
        ...

    async def get(self, user_id: int) -> User | None: ...

    async def get_by_email(self, email: str) -> User | None: ...

    async def add(self, data: UserCreate) -> User: ...


# TODO: data v dict[int, User] na instanci, id od 1, find_page řadí podle id
class InMemoryUserRepository:
    async def find_page(self, *, role: Role | None, offset: int, limit: int) -> tuple[list[User], int]:
        raise NotImplementedError("TODO")

    async def get(self, user_id: int) -> User | None:
        raise NotImplementedError("TODO")

    async def get_by_email(self, email: str) -> User | None:
        raise NotImplementedError("TODO")

    async def add(self, data: UserCreate) -> User:
        raise NotImplementedError("TODO")
