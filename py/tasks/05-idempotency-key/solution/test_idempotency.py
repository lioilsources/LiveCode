import asyncio

import httpx2
import pytest
from fastapi.testclient import TestClient

from main import create_app
from payments import Payment, PaymentDeclined, PaymentIn

BODY = {"amount": 1000, "currency": "CZK"}


class FakeGateway:
    """Ručně psaný fake platební brány. `calls` = kolikrát se doopravdy strhly peníze."""

    def __init__(self) -> None:
        self.calls = 0
        self.decline_next = 0  # kolik příštích plateb brána odmítne
        self.hold_first: asyncio.Event | None = None  # drží PRVNÍ platbu otevřenou
        self.first_entered = asyncio.Event()

    async def charge(self, payment: PaymentIn) -> Payment:
        self.calls += 1
        call = self.calls
        if call == 1:
            self.first_entered.set()
            if self.hold_first is not None:
                await self.hold_first.wait()
        if self.decline_next > 0:
            self.decline_next -= 1
            raise PaymentDeclined("card declined")
        return Payment(id=f"pay_{call}", amount=payment.amount, currency=payment.currency)


@pytest.fixture
def gateway() -> FakeGateway:
    return FakeGateway()


@pytest.fixture
def client(gateway: FakeGateway) -> TestClient:
    return TestClient(create_app(gateway))  # čerstvá aplikace pro každý test


def pay(client: TestClient, key: str | None, body: dict[str, object] | None = None) -> httpx2.Response:
    headers = {} if key is None else {"Idempotency-Key": key}
    return client.post("/payments", json=BODY if body is None else body, headers=headers)


# --- jeden request po druhém -----------------------------------------------------


def test_first_request_charges_and_returns_201(client: TestClient, gateway: FakeGateway) -> None:
    response = pay(client, "k1")

    assert response.status_code == 201
    assert response.json() == {"id": "pay_1", "amount": 1000, "currency": "CZK"}
    assert "idempotent-replayed" not in response.headers
    assert gateway.calls == 1


def test_repeat_with_same_key_and_body_replays_the_stored_response(
    client: TestClient, gateway: FakeGateway
) -> None:
    first = pay(client, "k1")
    second = pay(client, "k1")

    assert second.status_code == 201
    assert second.json() == first.json(), "stejné id platby, ne nová platba"
    assert second.headers["idempotent-replayed"] == "true"
    assert gateway.calls == 1, "replay bránu nevolá"


def test_key_order_in_the_json_body_does_not_matter(client: TestClient, gateway: FakeGateway) -> None:
    first = pay(client, "k1", {"amount": 1000, "currency": "CZK"})
    second = pay(client, "k1", {"currency": "CZK", "amount": 1000})

    assert second.status_code == 201
    assert second.json()["id"] == first.json()["id"]
    assert gateway.calls == 1


def test_different_keys_are_independent_payments(client: TestClient, gateway: FakeGateway) -> None:
    a = pay(client, "k1")
    b = pay(client, "k2")

    assert (a.status_code, b.status_code) == (201, 201)
    assert a.json()["id"] != b.json()["id"]
    assert "idempotent-replayed" not in b.headers
    assert gateway.calls == 2


def test_same_key_with_a_different_body_is_422(client: TestClient, gateway: FakeGateway) -> None:
    pay(client, "k1", {"amount": 1000, "currency": "CZK"})
    response = pay(client, "k1", {"amount": 9999, "currency": "CZK"})

    assert response.status_code == 422
    assert isinstance(response.json()["detail"], str), "422 od tebe, ne validační chyba Pydanticu"
    assert gateway.calls == 1


@pytest.mark.parametrize("key", [None, ""])
def test_missing_or_empty_key_is_400_and_nothing_is_charged(
    client: TestClient, gateway: FakeGateway, key: str | None
) -> None:
    response = pay(client, key)

    # Povinný Header() by tady vrátil 422. Zadání chce 400.
    assert response.status_code == 400
    assert gateway.calls == 0


def test_declined_payment_is_not_cached_so_a_retry_charges_again(
    client: TestClient, gateway: FakeGateway
) -> None:
    gateway.decline_next = 1

    declined = pay(client, "k1")
    retry = pay(client, "k1")
    replay = pay(client, "k1")

    assert declined.status_code == 402
    assert retry.status_code == 201, "po neúspěchu jde klíč použít znovu"
    assert "idempotent-replayed" not in retry.headers
    assert gateway.calls == 2

    assert replay.status_code == 201
    assert replay.json() == retry.json()
    assert replay.headers["idempotent-replayed"] == "true"
    assert gateway.calls == 2


def test_after_a_declined_payment_the_key_accepts_a_corrected_body(
    client: TestClient, gateway: FakeGateway
) -> None:
    gateway.decline_next = 1

    assert pay(client, "k1", {"amount": 999_999, "currency": "CZK"}).status_code == 402
    corrected = pay(client, "k1", {"amount": 500, "currency": "CZK"})

    assert corrected.status_code == 201, "neúspěch po sobě nesmí nechat ani fingerprint"
    assert corrected.json()["amount"] == 500


def test_invalid_body_never_reaches_the_gateway_and_does_not_burn_the_key(
    client: TestClient, gateway: FakeGateway
) -> None:
    invalid = pay(client, "k1", {"amount": -5, "currency": "CZK"})  # validace běží před handlerem
    valid = pay(client, "k1", {"amount": 500, "currency": "CZK"})

    assert invalid.status_code == 422
    assert valid.status_code == 201
    assert gateway.calls == 1


def test_state_lives_in_the_app_instance_not_in_a_module_global() -> None:
    gateway_a, gateway_b = FakeGateway(), FakeGateway()
    app_a, app_b = TestClient(create_app(gateway_a)), TestClient(create_app(gateway_b))

    a = pay(app_a, "k1")
    b = pay(app_b, "k1")

    assert (a.status_code, b.status_code) == (201, 201)
    assert "idempotent-replayed" not in b.headers, "druhá aplikace o klíči první nic neví"
    assert (gateway_a.calls, gateway_b.calls) == (1, 1)


# --- souběžné requesty -------------------------------------------------------------
#
# TestClient posílá requesty jeden po druhém. Tady běží opravdu naráz: AsyncClient
# nad ASGITransport volá aplikaci přímo v event loopu testu, bez sítě.

HEADERS = {"Idempotency-Key": "k1"}


def async_client(gateway: FakeGateway) -> httpx2.AsyncClient:
    transport = httpx2.ASGITransport(app=create_app(gateway))
    return httpx2.AsyncClient(transport=transport, base_url="http://test")


async def in_flight(pending: asyncio.Task[httpx2.Response], gateway: FakeGateway) -> None:
    """Počká, až první request visí v bráně. Když mezitím skončil, ukáže proč."""
    entered = asyncio.ensure_future(gateway.first_entered.wait())
    await asyncio.wait({pending, entered}, timeout=1, return_when=asyncio.FIRST_COMPLETED)
    entered.cancel()
    if pending.done():
        pending.result()  # vyhodí výjimku requestu, např. NotImplementedError z kostry
    assert gateway.first_entered.is_set(), "první request se k bráně vůbec nedostal"


async def test_duplicate_while_the_first_request_is_in_flight_gets_409() -> None:
    gateway = FakeGateway()
    gateway.hold_first = asyncio.Event()

    async with async_client(gateway) as client:
        first = asyncio.create_task(client.post("/payments", json=BODY, headers=HEADERS))
        try:
            await in_flight(first, gateway)
            async with asyncio.timeout(1):  # řešení, které místo 409 čeká na první request, tu skončí
                duplicate = await client.post("/payments", json=BODY, headers=HEADERS)
        finally:
            gateway.hold_first.set()
            await asyncio.wait({first})  # nech první request doběhnout, ať test dopadne jakkoli
        first_response = first.result()
        replay = await client.post("/payments", json=BODY, headers=HEADERS)

    assert duplicate.status_code == 409
    assert first_response.status_code == 201
    assert gateway.calls == 1, "dvě souběžné platby se stejným klíčem = zákazník zaplatil dvakrát"

    assert replay.status_code == 201
    assert replay.json() == first_response.json()
    assert replay.headers["idempotent-replayed"] == "true"
    assert gateway.calls == 1


async def test_other_keys_are_not_blocked_by_a_request_in_flight() -> None:
    gateway = FakeGateway()
    gateway.hold_first = asyncio.Event()

    async with async_client(gateway) as client:
        first = asyncio.create_task(client.post("/payments", json=BODY, headers=HEADERS))
        try:
            await in_flight(first, gateway)
            async with asyncio.timeout(1):
                other = await client.post("/payments", json=BODY, headers={"Idempotency-Key": "k2"})
        finally:
            gateway.hold_first.set()
            await asyncio.wait({first})

    assert other.status_code == 201
    assert first.result().status_code == 201
    assert gateway.calls == 2


async def test_cancelled_request_releases_the_key() -> None:
    gateway = FakeGateway()
    gateway.hold_first = asyncio.Event()  # nikdo ji nenastaví: první platba „visí"

    async with async_client(gateway) as client:
        first = asyncio.create_task(client.post("/payments", json=BODY, headers=HEADERS))
        await in_flight(first, gateway)

        first.cancel()  # timeout nad requestem, shutdown serveru…
        await asyncio.wait({first}, timeout=1)
        assert first.cancelled()

        retry = await client.post("/payments", json=BODY, headers=HEADERS)

    # CancelledError není Exception. Úklid v `except Exception:` se nespustí
    # a klíč zůstane navěky „in progress" → 409.
    assert retry.status_code == 201
    assert "idempotent-replayed" not in retry.headers
    assert gateway.calls == 2
