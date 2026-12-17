# Jména jsou reference na objekty: aliasing, `is` vs `==`, mutable default,
# `[[0] * 3] * 3`, copy vs deepcopy.
#   uv run python lessons/F1-py-basics/examples/01-names-and-mutability.py

import copy
import sys

# 1) Přiřazení NEKOPÍRUJE. Jen přiváže další jméno ke stejnému objektu.
#    (V Go by `b := a` u pole nebo structu udělalo kopii.)
a = [1, 2, 3]
b = a
b.append(4)
print("1) a po b.append(4):", a, "| a is b:", a is b)

b = b + [5]  # `+` vyrobí NOVÝ list a jméno b se převáže; a zůstává
print("   po b = b + [5]:  a =", a, " b =", b, "| a is b:", a is b)

c = d = [0]  # jedno přiřazení, JEDEN list, dvě jména (stejně tak `c = d = []`)
c.append(1)
print("   c = d = [0]; c.append(1) → d =", d)

# 2) `==` porovnává hodnotu, `is` identitu (stejný objekt v paměti).
x = [1, 2]
y = [1, 2]
print("2) x == y:", x == y, "| x is y:", x is y)

# 🧨 `is` na číslech a stringech „někdy funguje": CPython si malá čísla
#    (-5 až 256) a některé stringy drží v cache. Na to se nespoléhej.
n1, n2 = int("256"), int("256")
m1, m2 = int("257"), int("257")
print("   256 is 256:", n1 is n2, "| 257 is 257:", m1 is m2, "| 257 == 257:", m1 == m2)

s1 = "".join(["py", "thon"])  # string složený za běhu
s2 = "python"  # literál (internovaný)
print("   s1 == s2:", s1 == s2, "| s1 is s2:", s1 is s2, "| po sys.intern:", sys.intern(s1) is s2)


# 3) Argumenty: předává se reference na objekt (ne kopie, ne „ukazatel na proměnnou").
def mutate(xs: list[int]) -> None:
    xs.append(99)  # mění objekt volajícího


def rebind(xs: list[int]) -> None:
    xs = xs + [0]  # nový list; převáže se jen LOKÁLNÍ jméno, volající nic nepozná


nums = [1]
mutate(nums)
rebind(nums)
print("3) po mutate + rebind:", nums)


# 4) 🧨 Mutable default argument: default se vyhodnotí JEDNOU, při `def`.
def append_bad(item: int, bucket: list[int] = []) -> list[int]:  # noqa: B006  (ta past je pointa)
    bucket.append(item)
    return bucket


print("4) append_bad(1):", append_bad(1))
print("   append_bad(2):", append_bad(2), "← pamatuje si minulé volání")
print("   default žije na funkci:", append_bad.__defaults__)


def append_ok(item: int, bucket: list[int] | None = None) -> list[int]:
    if bucket is None:  # nový list při KAŽDÉM volání
        bucket = []
    bucket.append(item)
    return bucket


print("   append_ok(1):", append_ok(1), "| append_ok(2):", append_ok(2))

# 5) 🧨 `[[0] * 3] * 3` = třikrát TA SAMÁ řádka.
grid_bad = [[0] * 3] * 3
grid_bad[0][0] = 1
print("5) [[0] * 3] * 3:           ", grid_bad, "| řádky jsou jeden objekt:", grid_bad[0] is grid_bad[2])

grid_ok = [[0] * 3 for _ in range(3)]  # comprehension vyrobí řádku pokaždé znovu
grid_ok[0][0] = 1
print("   [[0] * 3 for _ in …]:    ", grid_ok)

# 6) Mělká vs hluboká kopie.
order = {"items": ["pen"], "tags": ["new"]}
shallow = order.copy()  # totéž co copy.copy(order), dict(order), {**order}
deep = copy.deepcopy(order)
order["tags"] = ["paid"]  # horní patro (převázání klíče): kopie to nevidí
order["items"].append("ink")  # vnořený list: mělká kopie ho SDÍLÍ
print("6) order:  ", order)
print("   shallow:", shallow)
print("   deep:   ", deep)

# 7) Immutable typy se „mění" jen převázáním jména na nový objekt.
s = "abc"
t = s
s += "d"  # nový string; t dál ukazuje na "abc"
print("7) s =", s, "| t =", t)

xs = [1]
ys = xs
xs += [2]  # 🧨 u listu je `+=` MUTACE na místě (list.__iadd__) → ys to vidí
print("   xs += [2] → ys =", ys)

# Výstup:
# 1) a po b.append(4): [1, 2, 3, 4] | a is b: True
#    po b = b + [5]:  a = [1, 2, 3, 4]  b = [1, 2, 3, 4, 5] | a is b: False
#    c = d = [0]; c.append(1) → d = [0, 1]
# 2) x == y: True | x is y: False
#    256 is 256: True | 257 is 257: False | 257 == 257: True
#    s1 == s2: True | s1 is s2: False | po sys.intern: True
# 3) po mutate + rebind: [1, 99]
# 4) append_bad(1): [1]
#    append_bad(2): [1, 2] ← pamatuje si minulé volání
#    default žije na funkci: ([1, 2],)
#    append_ok(1): [1] | append_ok(2): [2]
# 5) [[0] * 3] * 3:            [[1, 0, 0], [1, 0, 0], [1, 0, 0]] | řádky jsou jeden objekt: True
#    [[0] * 3 for _ in …]:     [[1, 0, 0], [0, 0, 0], [0, 0, 0]]
# 6) order:   {'items': ['pen', 'ink'], 'tags': ['paid']}
#    shallow: {'items': ['pen', 'ink'], 'tags': ['new']}
#    deep:    {'items': ['pen'], 'tags': ['new']}
# 7) s = abcd | t = abc
#    xs += [2] → ys = [1, 2]
