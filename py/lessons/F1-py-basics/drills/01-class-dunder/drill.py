# DRILL 01 — třída s dunder metodami, ručně (≈ struct, který má v Go `==` a `%v` zadarmo)
#
# Napiš (bez @dataclass, ten přijde ve F2):
#
#   class Money:
#       def __init__(self, amount_cents: int, currency: str) -> None
#           → atributy amount_cents, currency
#       __repr__  → "Money(1250, 'CZK')"
#       __eq__    → rovnost podle (amount_cents, currency);
#                   cizí typ → `return NotImplemented` (Money(1, "CZK") == 1 je pak False, ne výjimka)
#       __hash__  → hash((amount_cents, currency)), ať jde Money do setu a jako klíč dictu
#       __add__   → NOVÝ Money se součtem; jiná měna → raise ValueError; operandy neměň
#
# Sval: `def __eq__(self, other: object) -> bool:`, `isinstance`, `NotImplemented`,
#       `hash((a, b))`, `f"{x!r}"`.
#
#   uv run pytest lessons/F1-py-basics/drills/01-class-dunder
