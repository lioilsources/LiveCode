from typing import is_protocol

import pytest

from drill import EmailTakenError, User, UserNotFoundError, UserRepository, UserService

EVA = User(id=1, email="eva@x.cz", name="Eva")


class FakeUserRepository:
    """Ruční fake: opravdové chování nad slovníkem + záznam toho, co se uložilo.

    Z `UserRepository` nedědí. Stačí, že má stejné metody (structural typing).
    """

    def __init__(self, *users: User) -> None:
        self.rows = {user.id: user for user in users}
        self.added: list[tuple[str, str]] = []

    async def get(self, user_id: int) -> User | None:
        return self.rows.get(user_id)

    async def get_by_email(self, email: str) -> User | None:
        return next((user for user in self.rows.values() if user.email == email), None)

    async def add(self, email: str, name: str) -> User:
        self.added.append((email, name))
        user = User(id=max(self.rows, default=0) + 1, email=email, name=name)
        self.rows[user.id] = user
        return user


@pytest.fixture
def repo() -> FakeUserRepository:
    return FakeUserRepository(EVA)


@pytest.fixture
def service(repo: FakeUserRepository) -> UserService:
    return UserService(repo)


async def test_get_returns_the_user(service: UserService) -> None:
    assert await service.get(1) == EVA  # dostal jsi korutinu místo Usera? Chybí `await` u repozitáře.


async def test_get_unknown_raises_not_found_with_the_id(service: UserService) -> None:
    with pytest.raises(UserNotFoundError, match="42"):
        await service.get(42)


async def test_register_normalizes_the_email_and_stores(service: UserService, repo: FakeUserRepository) -> None:
    user = await service.register("  Olda@X.cz ", "Olda")

    assert user == User(id=2, email="olda@x.cz", name="Olda")
    assert repo.added == [("olda@x.cz", "Olda")]


async def test_register_taken_email_raises_and_adds_nothing(service: UserService, repo: FakeUserRepository) -> None:
    with pytest.raises(EmailTakenError):
        await service.register(" EVA@x.cz", "Impostor")  # jiná velikost písmen, stejný e-mail

    assert repo.added == [], "při konfliktu se `add` nesmí zavolat"


async def test_register_then_get_round_trip(service: UserService) -> None:
    created = await service.register("olda@x.cz", "Olda")

    assert await service.get(created.id) == created
    with pytest.raises(EmailTakenError):
        await service.register("olda@x.cz", "Olda podruhé")


def test_errors_are_plain_domain_exceptions() -> None:
    assert not issubclass(UserNotFoundError, EmailTakenError)
    assert not issubclass(EmailTakenError, UserNotFoundError)
    for error in (UserNotFoundError, EmailTakenError):
        assert issubclass(error, Exception)
        bases = [cls.__name__ for cls in error.__mro__]
        assert "HTTPException" not in bases, "service o HTTP neví; na 404/409 překládá až API vrstva"


def test_the_port_is_a_protocol() -> None:
    assert is_protocol(UserRepository), "UserRepository má být `class UserRepository(Protocol)`"
