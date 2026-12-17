"""Exercise F2 — generický in-memory repozitář (vzorové řešení)."""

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
        super().__init__(f"entity {id} not found")
        self.id = id


class DuplicateIdError(RepositoryError):
    def __init__(self, id: str) -> None:
        super().__init__(f"entity {id} already exists")
        self.id = id


@dataclass(frozen=True)
class Page[T]:
    items: list[T]
    total: int


class InMemoryRepository[T: HasId]:
    def __init__(self) -> None:
        self._items: dict[str, T] = {}  # dict drží pořadí vložení

    def add(self, entity: T) -> T:
        if entity.id in self._items:
            raise DuplicateIdError(entity.id)
        self._items[entity.id] = entity
        return entity

    def find(self, id: str) -> T | None:
        return self._items.get(id)

    def get(self, id: str) -> T:
        try:
            return self._items[id]  # EAFP: jeden lookup místo `in` + `[]`
        except KeyError as e:
            raise NotFoundError(id) from e

    def update(self, entity: T) -> T:
        if entity.id not in self._items:
            raise NotFoundError(entity.id)
        self._items[entity.id] = entity  # přepis existujícího klíče jeho pozici nemění
        return entity

    def delete(self, id: str) -> bool:
        return self._items.pop(id, None) is not None

    def find_by(self, pred: Callable[[T], bool]) -> list[T]:
        return [entity for entity in self._items.values() if pred(entity)]

    def page(
        self,
        *,
        sort_key: Callable[[T], Comparable] | None = None,
        reverse: bool = False,
        offset: int = 0,
        limit: int = 20,
    ) -> Page[T]:
        if offset < 0 or limit < 0:
            # záporný index by slice tiše vzal od konce
            raise ValueError("offset and limit must be >= 0")
        items = list(self._items.values())
        if sort_key is not None:
            items = sorted(items, key=sort_key, reverse=reverse)  # stabilní i s reverse=True
        elif reverse:
            items.reverse()
        return Page(items=items[offset : offset + limit], total=len(items))
