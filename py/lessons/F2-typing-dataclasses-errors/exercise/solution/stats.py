"""Exercise F2 — statistiky nad objednávkami (vzorové řešení)."""

from collections import Counter, defaultdict
from collections.abc import Iterable
from dataclasses import dataclass
from enum import StrEnum
from typing import NamedTuple


class Status(StrEnum):
    OPEN = "open"
    PAID = "paid"
    CANCELLED = "cancelled"


@dataclass(frozen=True)
class Order:
    id: str
    customer_id: str
    total: int  # v haléřích
    status: Status = Status.OPEN


class CustomerRevenue(NamedTuple):
    customer_id: str
    revenue: int


def top_customers(orders: Iterable[Order], k: int) -> list[CustomerRevenue]:
    revenue: defaultdict[str, int] = defaultdict(int)
    for order in orders:  # jediný průchod: vstup může být generátor
        if order.status is Status.PAID:
            revenue[order.customer_id] += order.total
    ranked = sorted(revenue.items(), key=lambda kv: (-kv[1], kv[0]))
    return [CustomerRevenue(customer_id, total) for customer_id, total in ranked[:k]]


def status_counts(orders: Iterable[Order]) -> dict[Status, int]:
    counts = Counter(order.status for order in orders)
    return {status: counts[status] for status in Status}  # Counter vrací 0 pro chybějící klíč
