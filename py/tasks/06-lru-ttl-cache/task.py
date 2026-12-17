"""Task 06 — generická LRU cache s TTL + singleflight. Zadání: README.md."""

import time
from collections.abc import Awaitable, Callable


class LruTtlCache[K, V]:
    def __init__(
        self,
        capacity: int,
        ttl_seconds: float,
        clock: Callable[[], float] = time.monotonic,  # hodiny v sekundách, v testu falešné
    ) -> None:
        # TODO: capacity < 1 → ValueError
        raise NotImplementedError("TODO")

    def __len__(self) -> int:
        """Počet platných záznamů. Expirované se nepočítají."""
        raise NotImplementedError("TODO")

    def __contains__(self, key: K) -> bool:
        """`key in cache`. Recency nemění."""
        raise NotImplementedError("TODO")

    def get(self, key: K) -> V | None:
        """Hodnota, nebo None. Obnoví recency, TTL neprodlužuje."""
        raise NotImplementedError("TODO")

    def set(self, key: K, value: V) -> None:
        """Uloží s TTL od teď. Když je plno, vyhodí nejdéle nepoužitý klíč."""
        raise NotImplementedError("TODO")

    def delete(self, key: K) -> bool:
        """True, pokud v cache platný záznam byl."""
        raise NotImplementedError("TODO")

    async def get_or_load(self, key: K, loader: Callable[[], Awaitable[V]]) -> V:
        """Hit → hodnota. Miss → `loader()`, pro souběžné missy na stejný klíč jen jednou."""
        raise NotImplementedError("TODO")
