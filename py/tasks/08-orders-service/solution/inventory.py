"""Port na sklad a jeho in-memory implementace. Hotové, neměň."""

from collections.abc import Mapping
from typing import Protocol

from errors import OutOfStock, UnknownSku


class InventoryPort(Protocol):
    """Co `OrdersService` od skladu potřebuje.

    V produkci za tím stojí databáze nebo jiná služba, proto jsou metody `async`.
    `Protocol` je strukturální jako Go interface: implementace ho nedědí.
    """

    async def price_cents(self, sku: str) -> int:
        """Jednotková cena v centech. Neznámé SKU → UnknownSku."""
        ...

    async def reserve(self, sku: str, qty: int) -> None:
        """Atomicky odečte `qty` kusů.

        Neznámé SKU → UnknownSku. Málo kusů → OutOfStock a neodečte se nic.
        """
        ...

    async def release(self, sku: str, qty: int) -> None:
        """Vrátí `qty` kusů na sklad."""
        ...


class InMemoryInventory:
    def __init__(self, stock: Mapping[str, int], prices: Mapping[str, int]) -> None:
        self.stock = dict(stock)
        self.prices = dict(prices)

    async def price_cents(self, sku: str) -> int:
        if sku not in self.prices:
            raise UnknownSku(sku)
        return self.prices[sku]

    async def reserve(self, sku: str, qty: int) -> None:
        available = self._available(sku)
        if qty > available:
            raise OutOfStock(sku, requested=qty, available=available)
        # Mezi kontrolou a zápisem není `await`, takže to nikdo nepřeruší.
        # SQL obdoba: UPDATE stock SET qty = qty - $1 WHERE sku = $2 AND qty >= $1.
        self.stock[sku] = available - qty

    async def release(self, sku: str, qty: int) -> None:
        self.stock[sku] = self._available(sku) + qty

    def _available(self, sku: str) -> int:
        if sku not in self.stock:
            raise UnknownSku(sku)
        return self.stock[sku]
