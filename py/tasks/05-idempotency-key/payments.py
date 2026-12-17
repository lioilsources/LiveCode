"""Platební doména: modely, port na platební bránu a její in-memory implementace.

Hotové, neměň.
"""

from typing import Protocol
from uuid import uuid4

from pydantic import BaseModel, Field


class PaymentIn(BaseModel):
    amount: int = Field(gt=0)  # v haléřích
    currency: str = Field(pattern=r"^[A-Z]{3}$")


class Payment(BaseModel):
    id: str
    amount: int
    currency: str


class PaymentDeclined(Exception):
    """Brána platbu odmítla. Doménová chyba, o HTTP nic neví (main.py ji mapuje na 402)."""


class PaymentGateway(Protocol):
    """Port na platební bránu. Každé zavolání `charge` = skutečně stržené peníze."""

    async def charge(self, payment: PaymentIn) -> Payment: ...


class InMemoryGateway:
    """Výchozí „brána" pro běh bez testu. Testy si píšou vlastní fake."""

    def __init__(self) -> None:
        self.calls = 0

    async def charge(self, payment: PaymentIn) -> Payment:
        self.calls += 1
        return Payment(id=str(uuid4()), amount=payment.amount, currency=payment.currency)
