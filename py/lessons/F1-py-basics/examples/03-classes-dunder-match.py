# Třídy: dunder metody, past se sdíleným class atributem, @property,
# a `match` nad dataclassami a dicty (včetně pasti s holým jménem).
#   uv run python lessons/F1-py-basics/examples/03-classes-dunder-match.py

from collections.abc import Iterator
from dataclasses import dataclass
from http import HTTPStatus


# 1) Dunder metody = protokol, kterým se třída zapojí do jazyka.
#    (V Go: String() pro fmt, == zadarmo pro structy. Tady si obojí píšeš sám.)
class Vec:
    def __init__(self, x: int, y: int) -> None:
        self.x = x
        self.y = y

    def __repr__(self) -> str:  # print(), f"{v!r}", debugger, hlášky v testech
        return f"Vec({self.x}, {self.y})"

    def __eq__(self, other: object) -> bool:  # ==
        if not isinstance(other, Vec):
            return NotImplemented  # „já to neumím" → Python zkusí druhou stranu, pak False
        return (self.x, self.y) == (other.x, other.y)

    def __hash__(self) -> int:  # dict klíč, set; MUSÍ ladit s __eq__
        return hash((self.x, self.y))

    def __add__(self, other: "Vec") -> "Vec":  # +
        return Vec(self.x + other.x, self.y + other.y)

    def __iter__(self) -> Iterator[int]:  # for, unpacking, list(v)
        yield self.x
        yield self.y

    def __len__(self) -> int:  # len(v), a taky pravdivost: len 0 → falsy
        return 2


v = Vec(1, 2)
x, y = v  # unpacking díky __iter__
print("1)", v, "| ==:", v == Vec(1, 2), "| is:", v is Vec(1, 2), "| +:", v + Vec(10, 10))
print("   set:", {Vec(1, 2), Vec(1, 2), Vec(3, 4)}, "| dict klíč:", {Vec(0, 0): "origin"}[Vec(0, 0)])
print("   unpack:", x, y, "| len:", len(v), "| == 'jiný typ':", v == "Vec(1, 2)")


class Plain:  # žádné dundery: == porovnává identitu
    def __init__(self, n: int) -> None:
        self.n = n


class OnlyEq:  # 🧨 __eq__ bez __hash__ → Python hash VYPNE
    def __init__(self, n: int) -> None:
        self.n = n

    def __eq__(self, other: object) -> bool:
        return isinstance(other, OnlyEq) and self.n == other.n


print("   Plain(1) == Plain(1):", Plain(1) == Plain(1), "| OnlyEq(1) == OnlyEq(1):", OnlyEq(1) == OnlyEq(1))
try:
    print({OnlyEq(1)})
except TypeError as e:
    print("   {OnlyEq(1)} → TypeError:", e)


# 2) 🧨 Class atribut je JEDEN pro třídu. Mutable hodnota = sdílený stav všech instancí.
class TeamBad:
    members: list[str] = []  # vyhodnotí se jednou, při definici třídy

    def add(self, name: str) -> None:
        self.members.append(name)  # self.members nenajde atribut instance → vezme ten třídní


class TeamOk:
    def __init__(self) -> None:
        self.members: list[str] = []  # nový list pro každou instanci

    def add(self, name: str) -> None:
        self.members.append(name)


bad_a, bad_b = TeamBad(), TeamBad()
bad_a.add("eva")
ok_a, ok_b = TeamOk(), TeamOk()
ok_a.add("eva")
print("2) TeamBad b.members:", bad_b.members, "| TeamOk b.members:", ok_b.members)
print("   kde to žije: bad_a.__dict__ =", bad_a.__dict__, "| ok_a.__dict__ =", ok_a.__dict__)


# 3) @property: vypadá jako pole, je to metoda. Getter bez setteru = read-only.
class Account:
    def __init__(self, owner: str, balance_cents: int = 0) -> None:
        self.owner = owner
        self._balance_cents = balance_cents  # podtržítko = „nesahat", jen konvence

    @property
    def balance(self) -> str:
        return f"{self._balance_cents // 100}.{self._balance_cents % 100:02d}"

    @classmethod
    def empty(cls, owner: str) -> "Account":  # alternativní konstruktor (≈ NewAccount v Go)
        return cls(owner)


acc = Account("eva", 1250)
print("3) balance:", acc.balance, "| empty:", Account.empty("adam").balance)
print("   _balance_cents jde přečíst i zvenku:", acc._balance_cents)
try:
    acc.balance = "999.00"  # type: ignore[misc]  # mypy říká: Property "balance" defined in "Account" is read-only
except AttributeError as e:
    print("   AttributeError:", e)


# 4) match nad dataclassami = type switch, který rovnou rozbalí pole.
@dataclass(frozen=True)
class Email:
    to: str
    subject: str


@dataclass(frozen=True)
class Sms:
    phone: str
    text: str


@dataclass(frozen=True)
class Push:
    device_id: str
    title: str
    silent: bool = False


type Notification = Email | Sms | Push


def render(n: Notification) -> str:
    match n:
        case Email(to=to, subject=subject):  # class pattern: isinstance + vytažení atributů
            return f"email to {to}: {subject}"
        case Sms(phone, text) if len(text) > 10:  # pozičně (dataclass dodá __match_args__) + guard
            return f"sms to {phone}: {text[:10]}…"
        case Sms(phone, text):
            return f"sms to {phone}: {text}"
        case Push(silent=True):  # literál uvnitř patternu = podmínka na hodnotu
            return "silent push"
        case Push(title=title):
            return f"push: {title}"
    # žádné `case _`: mypy vidí, že jsou pokryté všechny varianty unionu (víc ve F2)


print("4)", render(Email("a@example.com", "Hi")))
print("  ", render(Sms("+420 111", "short")), "|", render(Sms("+420 111", "a very long text")))
print("  ", render(Push("d1", "Sale", silent=True)), "|", render(Push("d1", "Sale")))


# 5) match nad dictem (JSON z webhooku): mapping pattern kontroluje jen vyjmenované klíče.
def handle(event: dict[str, object]) -> str:
    match event:
        case {"type": "user.created", "user": {"name": str(name)}}:  # vnořené + kontrola typu
            return f"welcome {name}"
        case {"type": "order.paid", "amount": int(amount)} if amount > 0:
            return f"paid {amount}"
        case {"type": str(kind)}:
            return f"ignored {kind}"
        case _:  # default
            return "malformed"


print("5)", handle({"type": "user.created", "user": {"name": "Eva", "age": 30}, "trace": "x"}))
print("  ", handle({"type": "order.paid", "amount": 1250}))
print("  ", handle({"type": "order.paid", "amount": "1250"}), "← str neprošel přes int(amount)")
print("  ", handle({"kind": "nope"}))

# 6) 🧨 Holé jméno v `case` není porovnání s konstantou. Je to CAPTURE: chytí cokoli.
NOT_FOUND = 404


def classify_bad(status: int) -> str:
    match status:
        case 200:
            return "ok"
        case NOT_FOUND:  # noqa: F841  (ruff past pozná: „assigned to but never used")
            return "not found"  # NOT_FOUND je tu nová LOKÁLNÍ proměnná = status; globální 404 se nečte


def classify(status: int) -> str:
    match status:
        case 200 | 201:  # OR pattern
            return "ok"
        case HTTPStatus.NOT_FOUND:  # jméno s tečkou (enum, modul.KONST) se POROVNÁVÁ
            return "not found"
        case s if 500 <= s < 600:  # capture + guard
            return "server error"
        case _:
            return "other"


print("6) classify_bad(500):", classify_bad(500), "← 🧨")
print("   classify:", classify(500), "| 404:", classify(404), "| 201:", classify(201))

# Výstup:
# 1) Vec(1, 2) | ==: True | is: False | +: Vec(11, 12)
#    set: {Vec(1, 2), Vec(3, 4)} | dict klíč: origin
#    unpack: 1 2 | len: 2 | == 'jiný typ': False
#    Plain(1) == Plain(1): False | OnlyEq(1) == OnlyEq(1): True
#    {OnlyEq(1)} → TypeError: unhashable type: 'OnlyEq'
# 2) TeamBad b.members: ['eva'] | TeamOk b.members: []
#    kde to žije: bad_a.__dict__ = {} | ok_a.__dict__ = {'members': ['eva']}
# 3) balance: 12.50 | empty: 0.00
#    _balance_cents jde přečíst i zvenku: 1250
#    AttributeError: property 'balance' of 'Account' object has no setter
# 4) email to a@example.com: Hi
#    sms to +420 111: short | sms to +420 111: a very lon…
#    silent push | push: Sale
# 5) welcome Eva
#    paid 1250
#    ignored order.paid ← str neprošel přes int(amount)
#    malformed
# 6) classify_bad(500): not found ← 🧨
#    classify: server error | 404: not found | 201: ok
