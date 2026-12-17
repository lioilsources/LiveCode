"""Doménové chyby. Hotové, neměň.

O HTTP nevědí nic. Na status kódy je mapuje až `main.py`, takže service jde
použít i z CLI, fronty nebo cronu.
"""

from typing import ClassVar


class DomainError(Exception):
    """Společný předek. `code` je strojově čitelný kód do těla odpovědi."""

    code: ClassVar[str] = "domain_error"


class InvalidOrder(DomainError):
    """Objednávka nedává smysl: žádné položky, qty < 1, stejné SKU dvakrát."""

    code = "invalid_order"


class UnknownSku(DomainError):
    code = "unknown_sku"

    def __init__(self, sku: str) -> None:
        super().__init__(f"unknown SKU {sku!r}")
        self.sku = sku


class OutOfStock(DomainError):
    code = "out_of_stock"

    def __init__(self, sku: str, requested: int, available: int) -> None:
        super().__init__(f"not enough {sku!r}: requested {requested}, available {available}")
        self.sku = sku
        self.requested = requested
        self.available = available


class OrderNotFound(DomainError):
    code = "order_not_found"

    def __init__(self, order_id: str) -> None:
        super().__init__(f"order {order_id!r} not found")
        self.order_id = order_id
