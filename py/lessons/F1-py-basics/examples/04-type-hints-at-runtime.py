# Type hinty interpret ignoruje: co projde za běhu, co na to mypy (v komentářích),
# kde se validuje doopravdy. Plus pravdivost a past s `or`.
#   uv run python lessons/F1-py-basics/examples/04-type-hints-at-runtime.py
#   uv run mypy lessons/F1-py-basics/examples/04-type-hints-at-runtime.py   # projde jen díky `type: ignore`

import json
import re
from dataclasses import dataclass

from pydantic import BaseModel, ValidationError


# 1) Hint je poznámka pro čtenáře a pro mypy. Interpret ji uloží a dál ji neřeší.
def double(x: int) -> int:
    return x * 2


# mypy říká: Argument 1 to "double" has incompatible type "str"; expected "int"  [arg-type]
print("1) double('ab') =", double("ab"))  # type: ignore[arg-type]
print("   hinty jsou jen metadata:", double.__annotations__)

# mypy říká: Incompatible types in assignment (expression has type "str", variable has type "int")  [assignment]
age: int = "forty"  # type: ignore[assignment]
print("   age: int =", repr(age), "→ za běhu", type(age).__name__)


# 2) Dataclass z hintů vygeneruje __init__, ale NEVALIDUJE.
@dataclass
class User:
    id: int
    name: str


# Data zvenku mají typ Any → tady mlčí i mypy. Python obdoba `JSON.parse(s) as User`.
payload = json.loads('{"id": "abc", "name": 42}')
user = User(**payload)
print("2) dataclass:", user, "| id je", type(user.id).__name__)


# 3) Validace za běhu = skutečný kód. Na hranici systému to dělá Pydantic (F4).
class UserIn(BaseModel):
    id: int
    name: str


print("3) pydantic ok:", repr(UserIn.model_validate({"id": "42", "name": "Eva"})), "← '42' převedl na int")
try:
    UserIn.model_validate(payload)
except ValidationError as e:
    print(f"   pydantic: {e.error_count()} chyby")
    for err in e.errors():
        print("    ", err["loc"], err["msg"])


# Bez knihovny: isinstance je jediná kontrola, která za běhu opravdu běží.
def parse_port(raw: object) -> int:
    if isinstance(raw, bool) or not isinstance(raw, int):  # bool je podtřída int!
        raise TypeError(f"port must be int, got {type(raw).__name__}")
    return raw  # tady už mypy ví, že raw je int (narrowing)


for candidate in (8080, "8080", True):
    try:
        print("   parse_port:", parse_port(candidate))
    except TypeError as e:
        print("   parse_port:", e)

# 4) Pravdivost: co se v `if x:` počítá jako False.
falsy: list[object] = [None, False, 0, 0.0, "", [], {}, set(), ()]
truthy: list[object] = ["0", " ", [0], {"k": None}, -1]
print("4) falsy:", [bool(v) for v in falsy])
print("   truthy:", [bool(v) for v in truthy])


# 5) 🧨 `x or default` vezme default pro KAŽDOU falsy hodnotu, nejen pro None.
def page_size_bad(limit: int | None = None) -> int:
    return limit or 20


def page_size(limit: int | None = None) -> int:
    return 20 if limit is None else limit


print("5) limit=None:", page_size_bad(None), page_size(None))
print("   limit=0:   ", page_size_bad(0), page_size(0), "← `or` spolkl nulu")
print("   '' or 'anon' =", repr("" or "anon"), "| [] or [1] =", [] or [1], "| 0 and 5 =", 0 and 5)

# `or` vrací jeden z OPERANDŮ, ne bool. Stejně tak `and`.
print("   'a' or 'b' =", "a" or "b", "| 'a' and 'b' =", "a" and "b")

# 6) Walrus `:=` přiřadí a rovnou vrátí hodnotu (≈ `if m := re.Find(...); m != nil` v Go).
if (m := re.search(r"\d+", "order 42 shipped")) is not None:
    print("6) walrus:", m.group())

limit_raw: str | None = None
size = 20 if limit_raw is None else int(limit_raw)  # podmíněný výraz = ternár
print("   ternár:", size)

# Výstup:
# 1) double('ab') = abab
#    hinty jsou jen metadata: {'x': <class 'int'>, 'return': <class 'int'>}
#    age: int = 'forty' → za běhu str
# 2) dataclass: User(id='abc', name=42) | id je str
# 3) pydantic ok: UserIn(id=42, name='Eva') ← '42' převedl na int
#    pydantic: 2 chyby
#      ('id',) Input should be a valid integer, unable to parse string as an integer
#      ('name',) Input should be a valid string
#    parse_port: 8080
#    parse_port: port must be int, got str
#    parse_port: port must be int, got bool
# 4) falsy: [False, False, False, False, False, False, False, False, False]
#    truthy: [True, True, True, True, True]
# 5) limit=None: 20 20
#    limit=0:    20 0 ← `or` spolkl nulu
#    '' or 'anon' = 'anon' | [] or [1] = [1] | 0 and 5 = 0
#    'a' or 'b' = a | 'a' and 'b' = b
# 6) walrus: 42
#    ternár: 20
