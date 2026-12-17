from typing import is_protocol

import pytest

from drill import DuplicateEmailError, InMemoryUserRepository, User, UserRepository


@pytest.fixture
def repo() -> UserRepository:
    return InMemoryUserRepository()  # čerstvý repozitář pro každý test


def test_the_port_is_a_protocol_with_three_methods() -> None:
    assert is_protocol(UserRepository), "UserRepository má být `class UserRepository(Protocol)`"
    for method in ("add", "get", "list_all"):
        assert callable(getattr(UserRepository, method, None)), f"portu chybí metoda {method}"
    assert not is_protocol(InMemoryUserRepository)


def test_add_assigns_ids_from_one(repo: UserRepository) -> None:
    eva = repo.add("eva@x.cz", "Eva")
    olda = repo.add("olda@x.cz", "Olda")

    assert eva == User(id=1, email="eva@x.cz", name="Eva")
    assert olda.id == 2


def test_get_returns_the_user_or_none(repo: UserRepository) -> None:
    repo.add("eva@x.cz", "Eva")
    olda = repo.add("olda@x.cz", "Olda")

    assert repo.get(olda.id) == olda
    assert repo.get(99) is None, "neznámé id má vrátit None, ne vyhodit KeyError"


def test_duplicate_email_is_rejected_and_nothing_is_stored(repo: UserRepository) -> None:
    eva = repo.add("eva@x.cz", "Eva")

    with pytest.raises(DuplicateEmailError):
        repo.add("eva@x.cz", "Impostor")

    assert repo.list_all() == [eva]


def test_list_all_is_ordered_by_email_not_by_insertion(repo: UserRepository) -> None:
    for email, name in [("zed@x.cz", "Zed"), ("adam@x.cz", "Adam"), ("mia@x.cz", "Mia")]:
        repo.add(email, name)

    assert [u.email for u in repo.list_all()] == ["adam@x.cz", "mia@x.cz", "zed@x.cz"]


def test_list_all_returns_a_new_list(repo: UserRepository) -> None:
    repo.add("eva@x.cz", "Eva")

    repo.list_all().clear()  # volající si se svým listem může dělat, co chce

    assert len(repo.list_all()) == 1


def test_every_instance_has_its_own_data(repo: UserRepository) -> None:
    repo.add("eva@x.cz", "Eva")

    other = InMemoryUserRepository()

    assert other.list_all() == [], "stav patří do __init__, ne na třídu (sdílený dict mezi instancemi)"
    assert other.add("eva@x.cz", "Eva").id == 1


def test_user_is_an_immutable_value() -> None:
    eva = User(id=1, email="eva@x.cz", name="Eva")

    assert eva == User(id=1, email="eva@x.cz", name="Eva")
    with pytest.raises(AttributeError):  # frozen=True → FrozenInstanceError (podtřída AttributeError)
        eva.name = "Hacked"  # type: ignore[misc]
