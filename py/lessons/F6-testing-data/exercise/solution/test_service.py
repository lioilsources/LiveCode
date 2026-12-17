"""Unit testy: vstupní model a service. Repozitář je mock, žádné HTTP, žádná app."""

from unittest.mock import Mock, create_autospec

import pytest
from pydantic import ValidationError

from repository import UserRepository
from schemas import ListUsersQuery, Page, User, UserCreate
from service import EmailTakenError, UserNotFoundError, UserService

OLDA = User(id=1, name="Olda", email="olda@x.cz", role="admin")


@pytest.fixture
def repo() -> Mock:
    # autospec zná metody i signatury portu: překlep nebo špatný argument je chyba, ne tichý průchod
    mock: Mock = create_autospec(UserRepository, instance=True)
    return mock


@pytest.fixture
def service(repo: Mock) -> UserService:
    return UserService(repo)


# --- vstupní model: normalizace patří na hranici -----------------------------------


def test_user_create_normalizes_name_and_email() -> None:
    data = UserCreate(name="  Eva ", email="  Eva@X.cz ", role="member")

    assert (data.name, data.email) == ("Eva", "eva@x.cz")


@pytest.mark.parametrize(
    "fields",
    [
        {"name": "   ", "email": "a@x.cz", "role": "member"},
        {"name": "x" * 101, "email": "a@x.cz", "role": "member"},
        {"name": "A", "email": "not-an-email", "role": "member"},
        {"name": "A", "email": "a b@x.cz", "role": "member"},
        {"name": "A", "email": "a@x.cz", "role": "root"},
        {"name": "A", "email": "a@x.cz", "role": "member", "is_admin": True},
    ],
    ids=["blank-name", "name-too-long", "email-without-at", "email-with-space", "unknown-role", "unknown-field"],
)
def test_user_create_rejects_invalid_input(fields: dict[str, object]) -> None:
    with pytest.raises(ValidationError):
        UserCreate.model_validate(fields)


# --- list_users --------------------------------------------------------------------


async def test_list_users_turns_page_into_offset(service: UserService, repo: Mock) -> None:
    repo.find_page.return_value = ([OLDA], 31)

    got = await service.list_users(ListUsersQuery(page=3, size=10, role="admin"))

    repo.find_page.assert_awaited_once_with(role="admin", offset=20, limit=10)
    assert got == Page[User](items=[OLDA], total=31, page=3, size=10)


async def test_list_users_defaults_start_at_offset_zero(service: UserService, repo: Mock) -> None:
    repo.find_page.return_value = ([], 0)

    got = await service.list_users(ListUsersQuery())

    repo.find_page.assert_awaited_once_with(role=None, offset=0, limit=10)
    assert got == Page[User](items=[], total=0, page=1, size=10)


# --- get_user ------------------------------------------------------------------------


async def test_get_user_returns_the_user(service: UserService, repo: Mock) -> None:
    repo.get.return_value = OLDA

    assert await service.get_user(1) == OLDA
    repo.get.assert_awaited_once_with(1)


async def test_get_user_unknown_raises_not_found(service: UserService, repo: Mock) -> None:
    repo.get.return_value = None

    with pytest.raises(UserNotFoundError, match="user 99 not found"):
        await service.get_user(99)


# --- create_user ---------------------------------------------------------------------


async def test_create_user_stores_when_the_email_is_free(service: UserService, repo: Mock) -> None:
    data = UserCreate(name="Eva", email="eva@x.cz", role="member")
    repo.get_by_email.return_value = None
    repo.add.return_value = User(id=5, name="Eva", email="eva@x.cz", role="member")

    got = await service.create_user(data)

    repo.get_by_email.assert_awaited_once_with("eva@x.cz")
    repo.add.assert_awaited_once_with(data)
    assert got.id == 5


async def test_create_user_taken_email_raises_and_adds_nothing(service: UserService, repo: Mock) -> None:
    repo.get_by_email.return_value = OLDA

    with pytest.raises(EmailTakenError, match="olda@x.cz"):
        await service.create_user(UserCreate(name="Impostor", email="olda@x.cz", role="member"))

    repo.add.assert_not_awaited()  # vedlejší efekt se nesmí stát
