"""Doménová logika. O HTTP neví nic: hází doménové chyby, status kódy řeší main.py."""

from repository import UserRepository
from schemas import ListUsersQuery, Page, User, UserCreate


class UserNotFoundError(Exception):  # DANÉ
    def __init__(self, user_id: int) -> None:
        super().__init__(f"user {user_id} not found")


class EmailTakenError(Exception):  # DANÉ
    def __init__(self, email: str) -> None:
        super().__init__(f"email {email} is already taken")


class UserService:
    def __init__(self, repo: UserRepository) -> None:
        self._repo = repo

    # TODO: page/size → offset; zavolej repo.find_page(...) a vrať Page[User]
    async def list_users(self, query: ListUsersQuery) -> Page[User]:
        raise NotImplementedError("TODO")

    # TODO: repozitář vrátí None → UserNotFoundError(user_id)
    async def get_user(self, user_id: int) -> User:
        raise NotImplementedError("TODO")

    # TODO: e-mail už existuje → EmailTakenError(email) a add se nevolá; jinak vrať repo.add(data)
    async def create_user(self, data: UserCreate) -> User:
        raise NotImplementedError("TODO")
