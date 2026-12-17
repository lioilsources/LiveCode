# Dataclasses (frozen / slots / order / kw_only), default_factory, __post_init__,
# replace, asdict, NamedTuple, Enum a StrEnum.
#   uv run python lessons/F2-typing-dataclasses-errors/examples/02-dataclasses-enums.py

import json
from dataclasses import FrozenInstanceError, asdict, dataclass, field, replace
from enum import Enum, StrEnum
from typing import NamedTuple
from uuid import uuid4


# 1) frozen + order + slots: hodnotový objekt (≈ Go struct, který se dá porovnat a dát do mapy)
@dataclass(frozen=True, order=True, slots=True)
class Version:
    major: int
    minor: int = 0
    patch: int = 0


print("1) frozen / order / slots")
v = Version(1, 2)
print("  repr a ==:", v, v == Version(1, 2), v is Version(1, 2))
print("  order (porovnává jako tuple polí):", sorted([Version(2), Version(1, 5), Version(1, 2, 3)])[0])
print("  hashable → klíč dictu, prvek setu:", len({Version(1, 2), Version(1, 2), Version(3)}))
try:
    v.minor = 9  # type: ignore[misc]  # mypy: Property "minor" defined in "Version" is read-only
except FrozenInstanceError as e:
    print("  FrozenInstanceError:", e)
print("  slots → žádný __dict__:", hasattr(v, "__dict__"))


@dataclass
class MutablePoint:  # bez frozen: eq ano, hash NE
    x: int


try:
    {MutablePoint(1)}
except TypeError as e:
    print("  nefrozen dataclass v setu → TypeError:", e)


# 2) default_factory: mutable default dataclass odmítne už při definici třídy
print("2) default_factory")
try:

    @dataclass
    class BadCart:
        items: list[str] = []  # v F1 past u funkcí; tady tě zastaví ValueError

except ValueError as e:
    print("  ValueError:", e)


class Status(StrEnum):
    OPEN = "open"
    PAID = "paid"
    CANCELLED = "cancelled"


@dataclass(kw_only=True)  # kw_only: pořadí polí přestane být součástí API
class Order:
    id: str = field(default_factory=lambda: uuid4().hex)  # nová hodnota pro KAŽDOU instanci
    customer: str
    items: list[str] = field(default_factory=list)
    status: Status = Status.OPEN


a, b = Order(customer="ann"), Order(customer="bob")
a.items.append("book")
print("  každá instance má vlastní list:", a.items, b.items, "| vlastní id:", a.id != b.id)


# 3) __post_init__: validace (dataclass sama typy NEKONTROLUJE)
@dataclass(frozen=True)
class Money:
    amount: int
    currency: str = "CZK"

    def __post_init__(self) -> None:
        if self.amount < 0:
            raise ValueError("amount must be >= 0")
        if len(self.currency) != 3:
            raise ValueError(f"invalid currency: {self.currency!r}")
        # normalizace ve frozen třídě: obyčejné přiřazení je zakázané, jde to jen takhle
        object.__setattr__(self, "currency", self.currency.upper())


print("3) __post_init__")
print("  špatný typ projde:", Version("1", minor=None))  # type: ignore[arg-type]  # hinty za běhu nikdo nevynucuje
print("  normalizace:", Money(100, "eur"))
for amount, currency in ((-1, "CZK"), (1, "KORUNA")):
    try:
        Money(amount, currency)
    except ValueError as e:
        print("  ValueError:", e)

# 4) replace / asdict
print("4) replace / asdict")
price = Money(100)
cheaper = replace(price, amount=80)  # nový objekt, původní zůstal
print("  replace:", price, "→", cheaper)
try:
    replace(price, amount=-5)  # replace volá __init__ → validace běží znovu
except ValueError as e:
    print("  replace validuje:", e)


@dataclass(frozen=True)
class Line:
    sku: str
    price: Money
    tags: tuple[str, ...] = ()


line = Line("book-1", Money(250), ("paper", "cs"))
print("  asdict (rekurzivně):", asdict(line))
print("  json:", json.dumps(asdict(line)))


@dataclass(frozen=True)
class Shallow:
    tags: list[str]


s = Shallow(["a"])
s.tags.append("b")  # frozen hlídá jen přiřazení do pole, ne obsah
print("  frozen je mělký:", s)
try:
    hash(s)
except TypeError as e:
    print("  a hash spadne:", e, "→ do frozen tříd tuple / frozenset")


# 5) NamedTuple: tuple se jmény (vrátit dvě hodnoty z funkce jako v Go)
class Bounds(NamedTuple):
    lo: int
    hi: int


def bounds(xs: list[int]) -> Bounds:
    return Bounds(min(xs), max(xs))


print("5) NamedTuple")
lo, hi = bounds([3, 1, 4])
r = bounds([3, 1, 4])
print("  rozbalení:", lo, hi, "| jména:", r.lo, r.hi, "| je to tuple:", r == (1, 4), r[0])

# 6) Enum vs StrEnum
print("6) Enum / StrEnum")


class Color(Enum):
    RED = "red"
    GREEN = "green"


status, color = Status("paid"), Color("red")  # z hodnoty: takhle se parsuje vstup
print("  z hodnoty:", status is Status.PAID, "| ze jména:", Status["PAID"].value)
print("  výčet za běhu:", [s.value for s in Status])
print('  Status == "paid":', status == "paid", "← StrEnum je str")
print('  Color == "red":', color == "red", "← 🧨 obyčejný Enum se hodnotě nerovná")  # type: ignore[comparison-overlap]
# mypy --strict tu past chytí: Non-overlapping equality check (left operand type: "Color", right operand type: "Literal['red']")
print("  f-string:", f"{Status.PAID} / {Color.RED}", "| repr:", repr(Status.PAID))
print("  json:", json.dumps({"status": Status.PAID}))
try:
    json.dumps({"color": Color.RED})
except TypeError as e:
    print("  json s Enum → TypeError:", e)
try:
    Status("shipped")
except ValueError as e:
    print("  neznámá hodnota → ValueError:", e)
print("  StrEnum je str:", isinstance(Status.PAID, str), Status.PAID.upper())
print("  člen je singleton:", Color("red") is Color.RED)

# Výstup:
# 1) frozen / order / slots
#   repr a ==: Version(major=1, minor=2, patch=0) True False
#   order (porovnává jako tuple polí): Version(major=1, minor=2, patch=3)
#   hashable → klíč dictu, prvek setu: 2
#   FrozenInstanceError: cannot assign to field 'minor'
#   slots → žádný __dict__: False
#   nefrozen dataclass v setu → TypeError: unhashable type: 'MutablePoint'
# 2) default_factory
#   ValueError: mutable default <class 'list'> for field items is not allowed: use default_factory
#   každá instance má vlastní list: ['book'] [] | vlastní id: True
# 3) __post_init__
#   špatný typ projde: Version(major='1', minor=None, patch=0)
#   normalizace: Money(amount=100, currency='EUR')
#   ValueError: amount must be >= 0
#   ValueError: invalid currency: 'KORUNA'
# 4) replace / asdict
#   replace: Money(amount=100, currency='CZK') → Money(amount=80, currency='CZK')
#   replace validuje: amount must be >= 0
#   asdict (rekurzivně): {'sku': 'book-1', 'price': {'amount': 250, 'currency': 'CZK'}, 'tags': ('paper', 'cs')}
#   json: {"sku": "book-1", "price": {"amount": 250, "currency": "CZK"}, "tags": ["paper", "cs"]}
#   frozen je mělký: Shallow(tags=['a', 'b'])
#   a hash spadne: unhashable type: 'list' → do frozen tříd tuple / frozenset
# 5) NamedTuple
#   rozbalení: 1 4 | jména: 1 4 | je to tuple: True 1
# 6) Enum / StrEnum
#   z hodnoty: True | ze jména: paid
#   výčet za běhu: ['open', 'paid', 'cancelled']
#   Status == "paid": True ← StrEnum je str
#   Color == "red": False ← 🧨 obyčejný Enum se hodnotě nerovná
#   f-string: paid / Color.RED | repr: <Status.PAID: 'paid'>
#   json: {"status": "paid"}
#   json s Enum → TypeError: Object of type Color is not JSON serializable
#   neznámá hodnota → ValueError: 'shipped' is not a valid Status
#   StrEnum je str: True PAID
#   člen je singleton: True
