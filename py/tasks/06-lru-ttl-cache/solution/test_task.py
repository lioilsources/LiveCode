import asyncio
import time

import pytest

from task import LruTtlCache


class FakeClock:
    """Hodiny, které posouvá test. Žádné čekání."""

    def __init__(self) -> None:
        self.now = 0.0

    def __call__(self) -> float:
        return self.now

    def advance(self, seconds: float) -> None:
        self.now += seconds


def make(capacity: int = 3, ttl: float = 10.0) -> tuple[LruTtlCache[str, int], FakeClock]:
    clock = FakeClock()
    return LruTtlCache[str, int](capacity=capacity, ttl_seconds=ttl, clock=clock), clock


# --- LRU ------------------------------------------------------------------------


def test_get_set_basics() -> None:
    cache, _ = make()

    assert cache.get("a") is None
    cache.set("a", 1)

    assert cache.get("a") == 1
    assert "a" in cache
    assert "b" not in cache
    assert len(cache) == 1


def test_evicts_the_least_recently_set_when_full() -> None:
    cache, _ = make(capacity=2)
    cache.set("a", 1)
    cache.set("b", 2)
    cache.set("c", 3)

    assert cache.get("a") is None
    assert cache.get("b") == 2
    assert cache.get("c") == 3
    assert len(cache) == 2


def test_get_refreshes_recency() -> None:
    cache, _ = make(capacity=2)
    cache.set("a", 1)
    cache.set("b", 2)
    cache.get("a")  # a je teď nejčerstvější
    cache.set("c", 3)  # vyhodí b

    assert cache.get("b") is None
    assert cache.get("a") == 1


def test_overwriting_a_key_refreshes_recency_and_does_not_grow() -> None:
    cache, _ = make(capacity=2)
    cache.set("a", 1)
    cache.set("b", 2)
    cache.set("a", 10)  # přepis: v OrderedDict i dictu zůstane klíč na PŮVODNÍ pozici
    cache.set("c", 3)  # má vyhodit b

    assert len(cache) == 2
    assert cache.get("a") == 10
    assert cache.get("b") is None


def test_in_operator_does_not_refresh_recency() -> None:
    cache, _ = make(capacity=2)
    cache.set("a", 1)
    cache.set("b", 2)
    assert "a" in cache  # dotaz, ne použití
    cache.set("c", 3)  # a je pořád nejstarší

    assert cache.get("a") is None, "`in` nesmí být implementované přes get()"
    assert cache.get("b") == 2


def test_falsy_values_are_real_values() -> None:
    cache, _ = make()
    cache.set("zero", 0)

    assert cache.get("zero") == 0
    assert "zero" in cache, "`get(key) is not None`, ne `bool(get(key))`"


def test_delete() -> None:
    cache, _ = make()
    cache.set("a", 1)

    assert cache.delete("a") is True
    assert cache.get("a") is None
    assert len(cache) == 0
    assert cache.delete("a") is False


@pytest.mark.parametrize("capacity", [0, -1])
def test_capacity_below_one_raises_value_error(capacity: int) -> None:
    with pytest.raises(ValueError):
        LruTtlCache[str, int](capacity=capacity, ttl_seconds=10.0)


def test_default_clock_works_without_injection() -> None:
    cache = LruTtlCache[str, int](capacity=2, ttl_seconds=60.0)
    cache.set("a", 1)

    assert cache.get("a") == 1


def test_eviction_is_o1_not_a_scan() -> None:
    cache, _ = make(capacity=5_000)

    start = time.perf_counter()
    for i in range(20_000):
        cache.set(f"k{i}", i)
        cache.get(f"k{i - 2_500}")
    elapsed = time.perf_counter() - start

    assert len(cache) == 5_000
    # OrderedDict: ~20 ms. Hledání nejstaršího přes min() nad všemi klíči: přes sekundu.
    assert elapsed < 0.5, f"{elapsed:.2f} s — eviction prochází celou cache?"


# --- TTL ------------------------------------------------------------------------


def test_entry_expires_after_ttl() -> None:
    cache, clock = make(ttl=10.0)
    cache.set("a", 1)

    clock.advance(9)
    assert cache.get("a") == 1

    clock.advance(1)  # přesně ttl → už neplatí
    assert cache.get("a") is None


def test_expired_entry_is_gone_for_in_len_and_delete() -> None:
    cache, clock = make(ttl=10.0)
    cache.set("a", 1)
    clock.advance(5)
    cache.set("b", 2)
    clock.advance(5)  # a expirovalo, b ještě ne

    assert "a" not in cache
    assert "b" in cache
    assert len(cache) == 1, "expirované záznamy se nepočítají"
    assert cache.delete("a") is False


def test_get_does_not_extend_ttl_but_set_does() -> None:
    cache, clock = make(ttl=10.0)

    cache.set("a", 1)
    clock.advance(6)
    assert cache.get("a") == 1
    clock.advance(6)
    assert cache.get("a") is None, "get() TTL neprodlužuje"

    cache.set("b", 2)
    clock.advance(6)
    cache.set("b", 3)
    clock.advance(6)
    assert cache.get("b") == 3, "set() počítá TTL znovu od teď"


# --- get_or_load (singleflight) ---------------------------------------------------


class Loader:
    """Počítá volání. S `hold=True` visí, dokud test nezavolá `release.set()`."""

    def __init__(self, *results: int | Exception, hold: bool = False) -> None:
        self.results = list(results)
        self.calls = 0
        self.started = asyncio.Event()
        self.release = asyncio.Event()
        if not hold:
            self.release.set()

    async def __call__(self) -> int:
        self.calls += 1
        result = self.results[min(self.calls, len(self.results)) - 1]
        self.started.set()
        await self.release.wait()
        if isinstance(result, Exception):
            raise result
        return result


async def test_loads_on_miss_and_serves_hit_from_cache() -> None:
    cache, _ = make()
    loader = Loader(42)

    assert await cache.get_or_load("a", loader) == 42
    assert await cache.get_or_load("a", loader) == 42
    assert loader.calls == 1
    assert cache.get("a") == 42


async def test_loaded_falsy_value_is_a_hit() -> None:
    cache, _ = make()
    loader = Loader(0)

    assert await cache.get_or_load("zero", loader) == 0
    assert await cache.get_or_load("zero", loader) == 0
    assert loader.calls == 1, "`if value:` udělá z nuly věčný miss"


async def test_value_stored_by_set_is_a_hit() -> None:
    cache, _ = make()
    cache.set("a", 1)
    loader = Loader(99)

    assert await cache.get_or_load("a", loader) == 1
    assert loader.calls == 0


async def test_concurrent_misses_for_one_key_share_one_load() -> None:
    cache, _ = make()
    loader = Loader(7, hold=True)

    waiters = [asyncio.create_task(cache.get_or_load("a", loader)) for _ in range(3)]
    async with asyncio.timeout(1):
        await loader.started.wait()  # načítání běží, všichni tři už čekají
    loader.release.set()
    results = await asyncio.gather(*waiters)

    assert results == [7, 7, 7]
    assert loader.calls == 1, "check → await loader() → set je race: každý miss si načte svoje"
    assert cache.get("a") == 7


async def test_different_keys_load_independently() -> None:
    cache, _ = make()
    load_a = Loader(1, hold=True)
    load_b = Loader(2, hold=True)

    waiters = [
        asyncio.create_task(cache.get_or_load("a", load_a)),
        asyncio.create_task(cache.get_or_load("b", load_b)),
    ]
    async with asyncio.timeout(1):  # singleflight je per klíč, ne jeden zámek na celou cache
        await load_a.started.wait()
        await load_b.started.wait()  # b se načítá, i když a ještě visí
    load_a.release.set()
    load_b.release.set()

    assert await asyncio.gather(*waiters) == [1, 2]
    assert (load_a.calls, load_b.calls) == (1, 1)


async def test_failed_load_reaches_every_waiter_and_is_not_cached() -> None:
    cache, _ = make()
    loader = Loader(RuntimeError("db down"), 5, hold=True)

    waiters = [asyncio.create_task(cache.get_or_load("a", loader)) for _ in range(2)]
    async with asyncio.timeout(1):
        await loader.started.wait()
    loader.release.set()
    results = await asyncio.gather(*waiters, return_exceptions=True)

    assert [type(r) for r in results] == [RuntimeError, RuntimeError]
    assert [str(r) for r in results] == ["db down", "db down"]
    assert loader.calls == 1
    assert "a" not in cache

    assert await cache.get_or_load("a", loader) == 5, "po chybě se má loader zavolat znovu"
    assert loader.calls == 2


async def test_reloads_after_ttl_expiry() -> None:
    cache, clock = make(ttl=10.0)
    loader = Loader(1, 2)

    assert await cache.get_or_load("a", loader) == 1
    clock.advance(10)

    assert await cache.get_or_load("a", loader) == 2
    assert loader.calls == 2


async def test_loaded_value_respects_capacity() -> None:
    cache, _ = make(capacity=2)
    cache.set("a", 1)
    cache.set("b", 2)

    assert await cache.get_or_load("c", Loader(3)) == 3

    assert len(cache) == 2
    assert cache.get("a") is None
