# DRILL 03 — frozen dataclass jako DTO / hodnotový objekt
#
# Napiš:
#
#   @dataclass(frozen=True)
#   class Product:
#       sku: str
#       name: str
#       price_cents: int
#       tags: tuple[str, ...] = ()
#       id: str = …            ← když ho volající nedá, KAŽDÁ instance dostane vlastní uuid4().hex
#
#  - __post_init__: prázdné sku        → ValueError("sku must not be empty")
#                   price_cents < 0    → ValueError("price_cents must be >= 0")
#
#   def reprice(product: Product, price_cents: int) -> Product
#
#  - vrátí NOVÝ Product s jinou cenou; všechno ostatní (i id) zůstává, původní se nemění
#  - neplatná cena → ValueError (validaci nepiš podruhé)
#
# Sval: `@dataclass(frozen=True)`, `field(default_factory=...)`, `__post_init__`,
# `dataclasses.replace` (volá __init__, takže validace běží znovu).
#
#   uv run pytest lessons/F2-typing-dataclasses-errors/drills/03-dataclass-dto
#   uv run mypy lessons/F2-typing-dataclasses-errors/drills/03-dataclass-dto
