"""Port (Protocol) a jeho in-memory implementace."""

from typing import Protocol

from schemas import Role, User, UserCreate


class UserRepository(Protocol):
    """Port: tohle jediné zná service. V produkci by vedle ležela SqlUserRepository."""

    async def find_page(self, *, role: Role | None, offset: int, limit: int) -> tuple[list[User], int]:
        """Vrátí (stránku seřazenou podle id, počet VŠECH uživatelů odpovídajících filtru)."""
        ...

    async def get(self, user_id: int) -> User | None: ...

    async def get_by_email(self, email: str) -> User | None: ...

    async def add(self, data: UserCreate) -> User: ...


class InMemoryUserRepository:
    def __init__(self) -> None:
        self._users: dict[int, User] = {}  # stav na instanci, ne na třídě ani v modulu
        self._next_id = 1

    async def find_page(self, *, role: Role | None, offset: int, limit: int) -> tuple[list[User], int]:
        matching = [u for u in self._users.values() if role is None or u.role == role]
        matching.sort(key=lambda u: u.id)  # stabilní pořadí, jinak se stránky překrývají
        return matching[offset : offset + limit], len(matching)

    async def get(self, user_id: int) -> User | None:
        return self._users.get(user_id)

    async def get_by_email(self, email: str) -> User | None:
        return next((u for u in self._users.values() if u.email == email), None)

    async def add(self, data: UserCreate) -> User:
        user = User(id=self._next_id, **data.model_dump())
        self._users[user.id] = user
        self._next_id += 1
        return user
