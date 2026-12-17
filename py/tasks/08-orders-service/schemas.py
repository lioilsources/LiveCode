"""Task 08 — HTTP schémata (Pydantic). Zadání: README.md.

Tvar a typy hlídá tahle vrstva, doménová pravidla service.
"""

from datetime import datetime
from typing import Literal

from pydantic import BaseModel, ConfigDict


# TODO: validace vstupu
#  - sku neprázdný string
#  - qty celé číslo ≥ 1, striktně: "2" ani true neprojde
#  - items neprázdný seznam
#  - neznámé pole (i ve vnořené položce) → 422
class OrderItemIn(BaseModel):
    sku: str
    qty: int


class CreateOrderIn(BaseModel):
    items: list[OrderItemIn]


# Výstup je hotový.
class OrderItemOut(BaseModel):
    model_config = ConfigDict(from_attributes=True)

    sku: str
    qty: int


class OrderOut(BaseModel):
    """`OrderOut.model_validate(order)` vezme rovnou doménový dataclass `Order`."""

    model_config = ConfigDict(from_attributes=True)

    id: str
    items: list[OrderItemOut]
    total_cents: int
    status: Literal["reserved", "cancelled"]
    created_at: datetime
