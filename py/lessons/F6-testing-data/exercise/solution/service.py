"""Doménová logika. O HTTP neví nic: hází doménové chyby, status kódy řeší main.py."""

from repository import UserRepository
from schemas import ListUsersQuery, Page, User, UserCreate


class UserNotFoundError(Exception):
    def __init__(self, user_id: int) -> None:
        super().__init__(f"user {user_id} not found")


class EmailTakenError(Exception):
    def __init__(self, email: str) -> None:
        super().__init__(f"email {email} is already taken")


class UserService:
    def __init__(self, repo: UserRepository) -> None:
        self._repo = repo

    async def list_users(self, query: ListUsersQuery) -> Page[User]:
        offset = (query.page - 1) * query.size
        items, total = await self._repo.find_page(role=query.role, offset=offset, limit=query.size)
        return Page[User](items=items, total=total, page=query.page, size=query.size)

    async def get_user(self, user_id: int) -> User:
        user = await self._repo.get(user_id)
        if user is None:
            raise UserNotFoundError(user_id)
        return user

    async def create_user(self, data: UserCreate) -> User:
        # e-mail je už normalizovaný modelem UserCreate; tady jen pravidlo, které potřebuje úložiště
        if await self._repo.get_by_email(data.email) is not None:
            raise EmailTakenError(data.email)
        return await self._repo.add(data)
