"""Task 07 — stránkované REST API + agregace. Zadání: README.md."""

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


def to_cents(amount: str) -> int:
    """Převede "19.99" → 1999, "5" → 500, "1.5" → 150, "-2.05" → -205. Nevalidní → ValueError."""
    raise NotImplementedError("TODO")


async def total_by_customer(
    client: httpx2.AsyncClient,
    *,
    timeout_seconds: float = 5.0,
) -> dict[str, int]:
    """Součet `amount` zaplacených (`paid`) objednávek per zákazník, v centech."""
    raise NotImplementedError("TODO")
