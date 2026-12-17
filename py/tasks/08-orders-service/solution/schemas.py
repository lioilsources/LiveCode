"""Task 08 — HTTP schémata (Pydantic). Vzorové řešení.

Tvar a typy hlídá tahle vrstva, doménová pravidla service.
"""

from datetime import datetime
from typing import Literal

from pydantic import BaseModel, ConfigDict, Field


class OrderItemIn(BaseModel):
    model_config = ConfigDict(extra="forbid")  # neznámé pole → 422 (default je tiše ho zahodit)

    sku: str = Field(min_length=1)
    # strict: Pydantic je jinak „lax" a z "2" udělá 2, z true 1 a z 2.0 taky 2.
    qty: int = Field(ge=1, strict=True)


class CreateOrderIn(BaseModel):
    model_config = ConfigDict(extra="forbid")

    # Vnořené modely se validují samy. Žádná obdoba @ValidateNested + @Type z Nestu.
    items: list[OrderItemIn] = Field(min_length=1)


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
