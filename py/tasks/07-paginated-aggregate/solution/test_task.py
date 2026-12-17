import math
from typing import Any

import httpx2
import pytest

from task import to_cents, total_by_customer

PER_PAGE = 3

_ROWS = [
    (1, "Acme Corp", "10.10", "paid"),
    (2, "Globex", "7.00", "paid"),
    (3, "Acme Corp", "0.20", "paid"),
    (4, "Acme Corp", "99.99", "refunded"),
    (5, "Initech", "1.5", "pending"),
    (6, "Acme Corp", "5", "paid"),
    (7, "Globex", "19.99", "paid"),
    (8, "Acme Corp", "0.70", "paid"),
    (9, "Globex", "0.01", "paid"),
    (10, "Acme Corp", "1000.00", "paid"),
    (11, "Whale Inc", "90071992547409.93", "paid"),  # 2**53 + 1 centů: float to neunese
]
ORDERS: list[dict[str, Any]] = [
    {"id": id_, "customer": customer, "amount": amount, "status": status}
    for id_, customer, amount, status in _ROWS
]  # 11 objednávek = 4 stránky


class FakeApi:
    """Handler pro `httpx2.MockTransport`: stránkuje `orders` a pamatuje si requesty."""

    def __init__(
        self,
        orders: list[dict[str, Any]],
        *,
        fail_page: int | None = None,
        fail_with: int | Exception = 500,
    ) -> None:
        self.orders = orders
        self.fail_page = fail_page
        self.fail_with = fail_with
        self.requests: list[httpx2.Request] = []

    def __call__(self, request: httpx2.Request) -> httpx2.Response:
        self.requests.append(request)
        assert len(self.requests) <= 20, "nekonečná smyčka? Zkontroluj podmínku konce stránkování."
        if request.url.path != "/orders":
            return httpx2.Response(404, json={"detail": "Not Found"})

        page = int(request.url.params["page"])
        if page == self.fail_page:
            if isinstance(self.fail_with, Exception):
                raise self.fail_with
            return httpx2.Response(self.fail_with, json={"error": "boom"})

        return httpx2.Response(
            200,
            json={
                "page": page,
                "per_page": PER_PAGE,
                "total": len(self.orders),
                "total_pages": math.ceil(len(self.orders) / PER_PAGE),
                "data": self.orders[(page - 1) * PER_PAGE : page * PER_PAGE],
            },
        )

    @property
    def pages(self) -> list[int]:
        return [int(request.url.params["page"]) for request in self.requests]


def client_for(api: FakeApi) -> httpx2.AsyncClient:
    # timeout=None: klient schválně nemá žádný default, timeout musí nést každý request.
    return httpx2.AsyncClient(
        transport=httpx2.MockTransport(api),
        base_url="https://api.test",
        timeout=None,
    )


# --- to_cents -------------------------------------------------------------------


@pytest.mark.parametrize(
    ("amount", "cents"),
    [
        ("10.10", 1010),
        ("0.20", 20),
        ("0.01", 1),
        ("5", 500),
        ("1.5", 150),
        ("1000.00", 100_000),
        ("19.99", 1999),  # int(float("19.99") * 100) == 1998
        ("-2.05", -205),  # int("-2") * 100 + 5 == -195
        ("-0.50", -50),  # int("-0") zahodí znaménko
        ("90071992547409.93", 9_007_199_254_740_993),  # 2**53 + 1: mimo přesnost floatu
    ],
)
def test_to_cents(amount: str, cents: int) -> None:
    result = to_cents(amount)

    assert result == cents
    assert type(result) is int


@pytest.mark.parametrize("amount", ["abc", "", "1.234", "12.5.0", "1,50"])
def test_to_cents_rejects_garbage_with_value_error(amount: str) -> None:
    with pytest.raises(ValueError):
        to_cents(amount)


# --- total_by_customer ----------------------------------------------------------


async def test_sums_paid_orders_per_customer_across_all_pages() -> None:
    api = FakeApi(ORDERS)

    async with client_for(api) as client:
        totals = await total_by_customer(client)

    assert totals == {
        "Acme Corp": 101_600,  # 10.10 + 0.20 + 5 + 0.70 + 1000.00; refunded 99.99 se nepočítá
        "Globex": 2_700,  # 7.00 + 19.99 + 0.01
        "Whale Inc": 9_007_199_254_740_993,
    }
    assert all(type(cents) is int for cents in totals.values()), "centy jsou int, ne float ani Decimal"
    assert api.pages == [1, 2, 3, 4], "každá stránka právě jednou, popořadě, žádná navíc"


async def test_customer_without_a_paid_order_is_not_in_the_result() -> None:
    api = FakeApi(ORDERS)

    async with client_for(api) as client:
        totals = await total_by_customer(client)

    assert "Initech" not in totals


async def test_single_page_means_single_request() -> None:
    api = FakeApi(ORDERS[:2])

    async with client_for(api) as client:
        totals = await total_by_customer(client)

    assert totals == {"Acme Corp": 1010, "Globex": 700}
    assert api.pages == [1]


async def test_total_pages_zero_returns_empty_dict_after_one_request() -> None:
    api = FakeApi([])

    async with client_for(api) as client:
        totals = await total_by_customer(client)

    assert totals == {}
    assert api.pages == [1], "total_pages: 0 → jeden request a konec, žádná smyčka"


@pytest.mark.parametrize("status", [500, 503, 404])
async def test_error_status_on_a_later_page_fails_the_whole_call(status: int) -> None:
    api = FakeApi(ORDERS, fail_page=3, fail_with=status)

    async with client_for(api) as client:
        with pytest.raises(httpx2.HTTPStatusError) as excinfo:
            await total_by_customer(client)  # částečný součet ze stránek 1–2 je horší než chyba

    assert excinfo.value.response.status_code == status
    assert api.pages == [1, 2, 3], "po chybě se další stránky nestahují"


async def test_network_error_propagates() -> None:
    api = FakeApi(ORDERS, fail_page=2, fail_with=httpx2.ConnectError("connection refused"))

    async with client_for(api) as client:
        with pytest.raises(httpx2.ConnectError):
            await total_by_customer(client)

    assert api.pages == [1, 2]


async def test_every_request_carries_the_default_timeout() -> None:
    api = FakeApi(ORDERS)

    async with client_for(api) as client:
        await total_by_customer(client)

    read_timeouts = [request.extensions["timeout"]["read"] for request in api.requests]
    assert read_timeouts == [5.0] * 4, "klient žádný default nemá; timeout patří na každý request"


async def test_every_request_carries_the_given_timeout() -> None:
    api = FakeApi(ORDERS)

    async with client_for(api) as client:
        await total_by_customer(client, timeout_seconds=2.5)

    read_timeouts = [request.extensions["timeout"]["read"] for request in api.requests]
    assert read_timeouts == [2.5] * 4
