"""Exercise F2 — statistiky nad objednávkami. Zadání: README.md."""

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
    raise NotImplementedError("TODO")


def status_counts(orders: Iterable[Order]) -> dict[Status, int]:
    raise NotImplementedError("TODO")
