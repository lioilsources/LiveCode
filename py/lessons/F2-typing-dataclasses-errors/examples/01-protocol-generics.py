# Protocol (= Go interface), ABC, generika (PEP 695), narrowing, assert_never.
#   uv run python lessons/F2-typing-dataclasses-errors/examples/01-protocol-generics.py
#   uv run mypy lessons/F2-typing-dataclasses-errors/examples/01-protocol-generics.py
#
# Řádky označené ❌ jsou zakomentované: interpret by je (většinou) spustil,
# zastaví je až mypy. Hláška vedle je opsaná z mypy.

import io
from abc import ABC, abstractmethod
from collections.abc import Callable, Hashable, Iterable, Sequence
from dataclasses import dataclass
from typing import Protocol, TypedDict, TypeIs, assert_never, runtime_checkable


# 1) Protocol = Go interface: splnění je implicitní, podle tvaru -------------
class Notifier(Protocol):
    def send(self, to: str, text: str) -> bool: ...


class EmailNotifier:  # nikde nestojí „implements Notifier"
    def send(self, to: str, text: str) -> bool:
        print(f"  email → {to}: {text}")
        return True


class FakeNotifier:  # test double: stačí, že má metodu send se stejnou signaturou
    def __init__(self) -> None:
        self.sent: list[tuple[str, str]] = []

    def send(self, to: str, text: str) -> bool:
        self.sent.append((to, text))
        return to != "bob"


class BrokenNotifier:
    def send(self, to: str) -> bool:  # jiná signatura
        return False


def notify_all(n: Notifier, users: Iterable[str], text: str) -> int:
    """Vrací počet úspěšně odeslaných zpráv. Bere protokol, ne konkrétní třídu."""
    return sum(n.send(u, text) for u in users)


print("1) Protocol")
print("  EmailNotifier:", notify_all(EmailNotifier(), ["ann"], "hi"))
fake = FakeNotifier()
print("  FakeNotifier:", notify_all(fake, ["ann", "bob"], "hi"), fake.sent)
print("  dědí Fake z Notifier?", Notifier in FakeNotifier.__mro__)
# ❌ notify_all(BrokenNotifier(), ["ann"], "hi")
#    error: Argument 1 to "notify_all" has incompatible type "BrokenNotifier"; expected "Notifier"  [arg-type]
#    note: Following member(s) of "BrokenNotifier" have conflicts:
#    note:     Expected:  def send(self, to: str, text: str) -> bool
#    note:     Got:       def send(self, to: str) -> bool


# 2) @runtime_checkable: isinstance proti protokolu (Go: `c, ok := x.(io.Closer)`)
@runtime_checkable
class Closer(Protocol):
    def close(self) -> None: ...


class WrongSignature:
    def close(self, force: bool, code: int) -> str:  # úplně jiná metoda, stejné jméno
        return "?"


class NotEvenMethod:
    close = 42


print("2) runtime_checkable")
print("  StringIO:", isinstance(io.StringIO(), Closer), "| str:", isinstance("text", Closer))
print("  jiná signatura:", isinstance(WrongSignature(), Closer))
print("  close = 42:", isinstance(NotEvenMethod(), Closer), "← kontroluje se jen JMÉNO atributu")
try:
    isinstance(fake, Notifier)  # type: ignore[misc]  # Notifier nemá @runtime_checkable
except TypeError as e:
    print("  bez dekorátoru:", e)


# 3) ABC: nominální (musíš dědit) a hlídá se při vytváření instance ----------
class Storage(ABC):
    @abstractmethod
    def read(self, key: str) -> str | None: ...

    def read_or(self, key: str, default: str) -> str:  # sdílená implementace: důvod, proč sáhnout po ABC
        value = self.read(key)
        return default if value is None else value


class MemoryStorage(Storage):
    def __init__(self) -> None:
        self._data = {"lang": "cs", "empty": ""}

    def read(self, key: str) -> str | None:
        return self._data.get(key)


class HalfDone(Storage):  # zapomněl read()
    pass


print("3) ABC")
store = MemoryStorage()
print("  read_or:", [store.read_or(key, "en") for key in ("lang", "empty", "missing")])
try:
    HalfDone()  # type: ignore[abstract]  # mypy: Cannot instantiate abstract class "HalfDone" with abstract attribute "read"
except TypeError as e:
    print("  TypeError:", e)


# 4) Generické funkce a třída (PEP 695) --------------------------------------
def first[T](xs: Sequence[T]) -> T | None:
    return xs[0] if xs else None


def index_by[K: Hashable, V](items: Iterable[V], key: Callable[[V], K]) -> dict[K, V]:
    return {key(x): x for x in items}  # K: Hashable ≈ Go `K comparable`


class Stack[T]:
    def __init__(self) -> None:
        self._items: list[T] = []

    def push(self, x: T) -> None:
        self._items.append(x)

    def pop(self) -> T | None:
        return self._items.pop() if self._items else None

    def __len__(self) -> int:
        return len(self._items)


class HasId(Protocol):
    @property
    def id(self) -> str: ...  # property = „stačí mi číst" → projde i frozen dataclass


@dataclass(frozen=True)
class User:
    id: str
    name: str


def by_id[T: HasId](items: Iterable[T], id: str) -> T | None:
    return next((x for x in items if x.id == id), None)  # vrací celé T, ne jen HasId


print("4) generika")
print("  first:", first([10, 20]), first([]), first("abc"))
users = [User("u1", "Ann"), User("u2", "Bob")]
print("  index_by:", list(index_by(users, lambda u: u.id)))
stack = Stack[int]()
stack.push(1)
stack.push(2)
print("  Stack:", stack.pop(), len(stack))
found = by_id(users, "u2")  # mypy: User | None
print("  by_id:", found.name if found is not None else None)
print("  __type_params__:", by_id.__type_params__, "| za běhu typ nikdo nehlídá:", first([1, "dva", None]))
# ❌ name: str = first(["a"])
#    error: Incompatible types in assignment (expression has type "str | None", variable has type "str")  [assignment]
# ❌ stack.push("x")
#    error: Argument 1 to "push" of "Stack" has incompatible type "str"; expected "int"  [arg-type]
# ❌ index_by([1, 2], lambda n: [n])
#    error: Value of type variable "K" of "index_by" cannot be "list[int]"  [type-var]
# ❌ by_id([1, 2], "u1")
#    error: Value of type variable "T" of "by_id" cannot be "int"  [type-var]


# 5) Narrowing: object místo Any, isinstance, is None, TypeIs ---------------
def size(x: object) -> int:
    # x.upper()  ❌ error: "object" has no attribute "upper"  [attr-defined]
    if x is None:
        return 0
    if isinstance(x, (str, list, dict)):
        return len(x)  # zúženo na str | list[Any] | dict[Any, Any]
    if isinstance(x, int):
        return x
    raise TypeError(f"unsupported type: {type(x).__name__}")


class UserJson(TypedDict):
    id: str
    age: int


def is_user_json(x: object) -> TypeIs[UserJson]:  # ≈ TS `x is UserJson`; slib, který mypy nekontroluje
    return isinstance(x, dict) and isinstance(x.get("id"), str) and isinstance(x.get("age"), int)


print("5) narrowing")
print("  size:", size("abc"), size([1, 2]), size(None), size(7))
for raw in ({"id": "u1", "age": 30}, {"id": "u1", "age": "30"}, "nope"):
    payload: object = raw
    if is_user_json(payload):
        print("  user:", payload["id"], payload["age"] + 1)  # tady je payload: UserJson
    else:
        print("  není UserJson:", payload)


# 6) Úplnost: union + match + assert_never (≈ TS `never`, Go to neumí) -------
@dataclass(frozen=True)
class Paid:
    amount: int


@dataclass(frozen=True)
class Refunded:
    amount: int
    reason: str


@dataclass(frozen=True)
class Failed:
    error: str


type PaymentEvent = Paid | Refunded | Failed


def describe(e: PaymentEvent) -> str:
    match e:
        case Paid(amount=amount):
            return f"paid {amount}"
        case Refunded(amount=amount, reason=reason):
            return f"refunded {amount} ({reason})"
        case Failed(error=error):
            return f"failed: {error}"
        case _:
            assert_never(e)
            # Smaž větev `case Failed` a mypy tady ohlásí:
            # error: Argument 1 to "assert_never" has incompatible type "Failed"; expected "Never"  [arg-type]


print("6) assert_never")
for event in (Paid(100), Refunded(40, "damaged"), Failed("card declined")):
    print("  " + describe(event))

# Výstup:
# 1) Protocol
#   email → ann: hi
#   EmailNotifier: 1
#   FakeNotifier: 1 [('ann', 'hi'), ('bob', 'hi')]
#   dědí Fake z Notifier? False
# 2) runtime_checkable
#   StringIO: True | str: False
#   jiná signatura: True
#   close = 42: True ← kontroluje se jen JMÉNO atributu
#   bez dekorátoru: Instance and class checks can only be used with @runtime_checkable protocols
# 3) ABC
#   read_or: ['cs', '', 'en']
#   TypeError: Can't instantiate abstract class HalfDone without an implementation for abstract method 'read'
# 4) generika
#   first: 10 None a
#   index_by: ['u1', 'u2']
#   Stack: 2 1
#   by_id: Bob
#   __type_params__: (T,) | za běhu typ nikdo nehlídá: 1
# 5) narrowing
#   size: 3 2 0 7
#   user: u1 31
#   není UserJson: {'id': 'u1', 'age': '30'}
#   není UserJson: nope
# 6) assert_never
#   paid 100
#   refunded 40 (damaged)
#   failed: card declined
