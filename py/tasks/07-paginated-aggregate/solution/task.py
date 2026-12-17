"""Task 07 — stránkované REST API + agregace. Vzorové řešení."""

import re
from collections import defaultdict
from typing import Literal

import httpx2
from pydantic import BaseModel


class Order(BaseModel):
    id: int
    customer: str
    amount: str  # "19.99" — peníze chodí jako string, ne float
    status: Literal["paid", "pending", "refunded"]


class OrdersPage(BaseModel):
    page: int
    per_page: int
    total: int
    total_pages: int
    data: list[Order]


# [0-9], ne \d: \d bere i ne-ASCII číslice. A fullmatch, ne match + "$": "$" pustí "12\n".
_AMOUNT = re.compile(r"(-?)([0-9]+)(?:\.([0-9]{1,2}))?")


def to_cents(amount: str) -> int:
    """Převede "19.99" → 1999, "5" → 500, "1.5" → 150, "-2.05" → -205. Nevalidní → ValueError."""
    m = _AMOUNT.fullmatch(amount)
    if m is None:
        raise ValueError(f"invalid amount: {amount!r}")
    sign, whole, frac = m.group(1), m.group(2), m.group(3) or ""
    # Znaménko až na konec: int("-2") * 100 + 5 by dalo -195 a "-0.50" by vyšlo kladně.
    cents = int(whole) * 100 + int(frac.ljust(2, "0"))  # "5" → "50", "" → "00"
    return -cents if sign else cents


# Varianta s Decimal. Je kratší na vysvětlení, ale má víc pastí:
#
#   def to_cents(amount: str) -> int:
#       try:
#           cents = Decimal(amount) * 100
#       except InvalidOperation as exc:              # ArithmeticError, NE ValueError
#           raise ValueError(f"invalid amount: {amount!r}") from exc
#       if not cents.is_finite() or cents != cents.to_integral_value():
#           raise ValueError(f"invalid amount: {amount!r}")   # "NaN", "Infinity", "1.234"
#       return int(cents)                            # int(Decimal("123.4")) by tiše dalo 123
#
# Decimal navíc vezme "1e3", "1_000" a " 5 ". Pro data z cizího API je regex přísnější.


async def total_by_customer(
    client: httpx2.AsyncClient,
    *,
    timeout_seconds: float = 5.0,
) -> dict[str, int]:
    """Součet `amount` zaplacených (`paid`) objednávek per zákazník, v centech."""
    totals: defaultdict[str, int] = defaultdict(int)
    page = 1
    while True:  # Python nemá do-while: tělo aspoň jednou, podmínka na konci
        response = await client.get(
            "/orders",
            params={"page": page},  # escapování nech na klientovi, URL nelep f-stringem
            timeout=timeout_seconds,
        )
        # Klient na 4xx/5xx sám nehází. Bez tohohle by 500 skončila až na chybějícím
        # klíči v JSONu, nebo hůř: tichým částečným součtem.
        response.raise_for_status()
        body = OrdersPage.model_validate(response.json())  # data zvenku validuj na hranici

        for order in body.data:
            if order.status == "paid":
                totals[order.customer] += to_cents(order.amount)

        if page >= body.total_pages:  # `>=`, ne `==`: total_pages 0 skončí po první stránce
            break
        page += 1
    return dict(totals)
