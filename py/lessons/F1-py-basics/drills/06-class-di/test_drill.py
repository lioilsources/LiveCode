from datetime import UTC, datetime, timedelta
from typing import is_protocol

import pytest

from drill import Clock, SessionService, SystemClock

T0 = datetime(2030, 1, 1, 12, 0, tzinfo=UTC)
TTL = timedelta(minutes=30)
SECOND = timedelta(seconds=1)


class FakeClock:
    """Čas, který řídí test. Nedědí z Clock: stačí, že má now() (jako fake v Go testu)."""

    def __init__(self, now: datetime) -> None:
        self.current = now

    def now(self) -> datetime:
        return self.current

    def advance(self, delta: timedelta) -> None:
        self.current += delta


@pytest.fixture
def clock() -> FakeClock:
    return FakeClock(T0)


@pytest.fixture
def service(clock: FakeClock) -> SessionService:
    return SessionService(clock, TTL)


def test_start_returns_expiry_computed_from_the_injected_clock(service: SessionService) -> None:
    # s datetime.now() přímo ve službě by tu vyšel dnešek, ne rok 2030
    assert service.start("eva") == T0 + TTL


def test_session_is_active_until_ttl_passes(clock: FakeClock, service: SessionService) -> None:
    service.start("eva")
    assert service.is_active("eva") is True
    clock.advance(TTL - SECOND)
    assert service.is_active("eva") is True
    clock.advance(SECOND)
    assert service.is_active("eva") is False, "přesně v čase vypršení už session neplatí (now < expires_at)"


def test_unknown_user_is_not_active(service: SessionService) -> None:
    assert service.is_active("nobody") is False


def test_start_again_moves_the_expiry(clock: FakeClock, service: SessionService) -> None:
    service.start("eva")
    clock.advance(TTL - SECOND)
    assert service.start("eva") == T0 + TTL - SECOND + TTL
    clock.advance(TTL - SECOND)
    assert service.is_active("eva") is True


def test_users_are_tracked_separately(clock: FakeClock, service: SessionService) -> None:
    service.start("eva")
    clock.advance(TTL - SECOND)
    service.start("adam")
    clock.advance(SECOND)
    assert service.is_active("eva") is False
    assert service.is_active("adam") is True


def test_two_services_do_not_share_state(clock: FakeClock) -> None:
    a = SessionService(clock, TTL)
    b = SessionService(clock, TTL)
    a.start("eva")
    assert b.is_active("eva") is False, "dict se stavem založ v __init__ (self._x = {}), ne na úrovni třídy"


def test_system_clock_returns_aware_utc_time() -> None:
    now = SystemClock().now()
    assert now.tzinfo is not None, "datetime.now(UTC); datetime.now() a utcnow() vrací naivní čas"
    assert now.utcoffset() == timedelta(0)


def test_clock_is_a_protocol_and_system_clock_does_not_inherit_from_it() -> None:
    assert is_protocol(Clock), "class Clock(Protocol): …"
    assert Clock not in SystemClock.__mro__, "SystemClock z Clock nedědí; pasuje tvarem (structural typing)"
    assert SessionService(SystemClock(), TTL).is_active("eva") is False
