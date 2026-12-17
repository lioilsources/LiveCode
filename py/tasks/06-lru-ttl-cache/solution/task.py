"""Task 06 — generická LRU cache s TTL + singleflight. Vzorové řešení."""

import asyncio
import time
from collections import OrderedDict
from collections.abc import Awaitable, Callable
from dataclasses import dataclass


@dataclass(frozen=True, slots=True)
class _Entry[V]:
    value: V
    expires_at: float


class LruTtlCache[K, V]:
    """LRU + TTL nad jedním `OrderedDict`.

    Konec slovníku = naposledy použitý klíč, začátek = kandidát na vyhození.
    `move_to_end` i `popitem(last=False)` jsou O(1), spojový seznam si nepíšeš.
    Zámek není potřeba: metody neobsahují `await`, takže je event loop nepřeruší.
    """

    def __init__(
        self,
        capacity: int,
        ttl_seconds: float,
        clock: Callable[[], float] = time.monotonic,  # ne time.time: ten skáče s NTP
    ) -> None:
        if capacity < 1:
            raise ValueError(f"capacity must be >= 1, got {capacity}")
        self._capacity = capacity
        self._ttl = ttl_seconds
        self._clock = clock
        self._entries: OrderedDict[K, _Entry[V]] = OrderedDict()
        # singleflight: klíč → rozběhnutý Task. Task (na rozdíl od korutiny) jde awaitnout víckrát.
        self._inflight: dict[K, asyncio.Task[V]] = {}

    def _live(self, key: K) -> _Entry[V] | None:
        """Platný záznam, nebo None. Expirovaný rovnou smaže. Recency nemění."""
        entry = self._entries.get(key)
        if entry is None:
            return None
        if entry.expires_at <= self._clock():
            del self._entries[key]
            return None
        return entry

    def __len__(self) -> int:
        # O(n): pořadí ve slovníku je podle použití, ne podle expirace, takže
        # expirované záznamy můžou ležet kdekoli. Líné mazání jinak dělá `_live`.
        now = self._clock()
        for key in [k for k, e in self._entries.items() if e.expires_at <= now]:
            del self._entries[key]
        return len(self._entries)

    def __contains__(self, key: K) -> bool:
        return self._live(key) is not None

    def get(self, key: K) -> V | None:
        entry = self._live(key)
        if entry is None:
            return None
        self._entries.move_to_end(key)  # touch; TTL se neprodlužuje
        return entry.value

    def set(self, key: K, value: V) -> None:
        self._entries[key] = _Entry(value, self._clock() + self._ttl)
        # Přepis existujícího klíče jeho pozici NEMĚNÍ, proto move_to_end i tady.
        self._entries.move_to_end(key)
        while len(self._entries) > self._capacity:
            self._entries.popitem(last=False)  # nejdéle nepoužitý

    def delete(self, key: K) -> bool:
        if self._live(key) is None:
            return False
        del self._entries[key]
        return True

    async def get_or_load(self, key: K, loader: Callable[[], Awaitable[V]]) -> V:
        # Ptám se na záznam, ne na hodnotu: `if value:` by 0 a "" načítalo pořád znovu.
        entry = self._live(key)
        if entry is not None:
            self._entries.move_to_end(key)
            return entry.value

        task = self._inflight.get(key)
        if task is None:
            # Mezi `get` a zápisem do `_inflight` není `await` → druhý volající
            # už task uvidí. Kontrola a zápis přes `await` by byl race.
            task = asyncio.create_task(self._load(key, loader))
            self._inflight[key] = task
        # shield: když jednoho čekajícího někdo zruší (timeout requestu), načítání
        # běží dál pro ostatní. Holé `await task` by zrušení poslalo i do tasku.
        return await asyncio.shield(task)

    async def _load(self, key: K, loader: Callable[[], Awaitable[V]]) -> V:
        try:
            value = await loader()
            self.set(key, value)
            return value
        finally:
            # I při chybě: neúspěch se necachuje, další volání zkusí loader znovu.
            del self._inflight[key]
