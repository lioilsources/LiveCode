"""Exercise F2 — generický in-memory repozitář. Zadání: README.md."""

from collections.abc import Callable
from dataclasses import dataclass
from typing import Any, Protocol


class HasId(Protocol):
    """Cokoli s čitelným `id`. Entity z protokolu nedědí: stačí tvar."""

    @property
    def id(self) -> str: ...


class Comparable(Protocol):
    """Hodnota, kterou umí `sorted` porovnat: int, str, tuple… (≈ Go `cmp.Ordered`)."""

    def __lt__(self, other: Any, /) -> bool: ...


class RepositoryError(Exception):
    """Kořen chyb repozitáře: `except RepositoryError` chytí obě chyby níž."""


class NotFoundError(RepositoryError):
    def __init__(self, id: str) -> None:
        raise NotImplementedError("TODO")


class DuplicateIdError(RepositoryError):
    def __init__(self, id: str) -> None:
        raise NotImplementedError("TODO")


@dataclass(frozen=True)
class Page[T]:
    items: list[T]
    total: int


class InMemoryRepository[T: HasId]:
    def __init__(self) -> None:
        self._items: dict[str, T] = {}  # dict drží pořadí vložení

    def add(self, entity: T) -> T:
        raise NotImplementedError("TODO")

    def find(self, id: str) -> T | None:
        raise NotImplementedError("TODO")

    def get(self, id: str) -> T:
        raise NotImplementedError("TODO")

    def update(self, entity: T) -> T:
        raise NotImplementedError("TODO")

    def delete(self, id: str) -> bool:
        raise NotImplementedError("TODO")

    def find_by(self, pred: Callable[[T], bool]) -> list[T]:
        raise NotImplementedError("TODO")

    def page(
        self,
        *,
        sort_key: Callable[[T], Comparable] | None = None,
        reverse: bool = False,
        offset: int = 0,
        limit: int = 20,
    ) -> Page[T]:
        raise NotImplementedError("TODO")
