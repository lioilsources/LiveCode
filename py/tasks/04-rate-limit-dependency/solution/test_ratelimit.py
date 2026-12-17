import pytest
from fastapi.testclient import TestClient

from clock import get_clock
from main import create_app
from ratelimit import RateLimitOptions

OPTIONS = RateLimitOptions(capacity=3, refill_per_sec=0.5)  # 1 token za 2 s


class FakeClock:
    """Hodiny, které se hýbou, jen když jim to test řekne."""

    def __init__(self) -> None:
        self.t = 1_000.0

    def now(self) -> float:
        return self.t

    def advance(self, seconds: float) -> None:
        self.t += seconds


def make_client(clock: FakeClock, options: RateLimitOptions = OPTIONS) -> TestClient:
    app = create_app(options)
    # ≈ overrideProvider(Clock).useValue(clock): klíčem je funkce get_clock.
    app.dependency_overrides[get_clock] = lambda: clock
    return TestClient(app)


@pytest.fixture
def clock() -> FakeClock:
    return FakeClock()


@pytest.fixture
def client(clock: FakeClock) -> TestClient:
    return make_client(clock)


def ping(client: TestClient, key: str | None = None) -> int:
    headers = {"X-API-Key": key} if key else {}
    return client.get("/ping", headers=headers).status_code


def drain(client: TestClient, key: str) -> None:
    """Vybere celý kbelík (3 tokeny) a ověří, že čtvrtý request neprojde."""
    assert [ping(client, key) for _ in range(4)] == [200, 200, 200, 429]


def test_missing_api_key_is_401(client: TestClient) -> None:
    res = client.get("/ping")

    assert res.status_code == 401


def test_allowed_request_reaches_the_handler(client: TestClient) -> None:
    res = client.get("/ping", headers={"X-API-Key": "k1"})

    assert res.status_code == 200
    assert res.json() == {"pong": True}


def test_burst_up_to_capacity_then_429_with_retry_after(client: TestClient) -> None:
    assert [ping(client, "k1") for _ in range(3)] == [200, 200, 200]

    res = client.get("/ping", headers={"X-API-Key": "k1"})

    assert res.status_code == 429
    assert res.headers["retry-after"] == "2", "prázdný kbelík, 0,5 tokenu/s → celý token za 2 s"


def test_refills_lazily_from_the_injected_clock(client: TestClient, clock: FakeClock) -> None:
    drain(client, "k1")

    clock.advance(1.0)  # půl tokenu — pořád málo
    res = client.get("/ping", headers={"X-API-Key": "k1"})
    assert res.status_code == 429
    assert res.headers["retry-after"] == "1"

    clock.advance(1.0)  # celý token
    assert ping(client, "k1") == 200
    assert ping(client, "k1") == 429


def test_retry_after_is_rounded_up_to_whole_seconds(client: TestClient, clock: FakeClock) -> None:
    drain(client, "k1")

    clock.advance(0.5)  # čtvrt tokenu, zbývá 1,5 s
    res = client.get("/ping", headers={"X-API-Key": "k1"})

    assert res.status_code == 429
    assert res.headers["retry-after"] == "2"


def test_bucket_never_exceeds_capacity_after_a_long_idle_period(
    client: TestClient, clock: FakeClock
) -> None:
    assert ping(client, "k1") == 200  # kbelík existuje a jeden token chybí

    clock.advance(60 * 60)  # hodina klidu nesmí nastřádat 1800 tokenů

    drain(client, "k1")


def test_buckets_are_independent_per_api_key(client: TestClient) -> None:
    drain(client, "k1")

    assert ping(client, "k2") == 200
    assert ping(client, "k1") == 429


def test_rejected_requests_do_not_consume_tokens(client: TestClient, clock: FakeClock) -> None:
    drain(client, "k1")
    assert [ping(client, "k1") for _ in range(5)] == [429] * 5

    clock.advance(2.0)  # přesně jeden token, ať se mezitím bušilo, jak chtělo

    assert ping(client, "k1") == 200


def test_routes_outside_the_limited_router_are_not_limited(client: TestClient) -> None:
    assert [client.get("/health").status_code for _ in range(10)] == [200] * 10


def test_each_app_instance_has_its_own_buckets(clock: FakeClock) -> None:
    first, second = make_client(clock), make_client(clock)

    drain(first, "k1")

    # Kbelíky v globální proměnné modulu by sdílely všechny aplikace (a všechny testy).
    assert ping(second, "k1") == 200


def test_options_come_from_create_app(clock: FakeClock) -> None:
    client = make_client(clock, RateLimitOptions(capacity=1, refill_per_sec=8.0))

    assert [ping(client, "k1") for _ in range(2)] == [200, 429]

    clock.advance(0.125)  # 8 tokenů/s → jeden za 125 ms
    assert ping(client, "k1") == 200
