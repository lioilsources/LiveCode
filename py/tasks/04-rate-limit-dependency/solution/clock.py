"""Hodiny jako závislost: produkce čte monotónní čas, test dosadí vlastní."""

import time
from typing import Protocol


class Clock(Protocol):
    def now(self) -> float:
        """Sekundy. Smysl mají jen rozdíly dvou čtení."""
        ...


class SystemClock:
    def now(self) -> float:
        # monotonic, ne time.time(): hodiny na zdi umí skočit zpátky (NTP, ruční nastavení).
        return time.monotonic()


def get_clock() -> Clock:
    """Dependency. Funkce sama je „DI token": test ji přepíše přes
    `app.dependency_overrides[get_clock] = lambda: fake_clock`.
    """
    return SystemClock()
