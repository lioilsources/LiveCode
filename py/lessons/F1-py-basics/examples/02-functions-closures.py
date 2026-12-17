# Funkce: poziční a keyword argumenty, *args / **kwargs, keyword-only,
# closures, late binding ve smyčce a tři opravy, dekorátor.
#   uv run python lessons/F1-py-basics/examples/02-functions-closures.py

import functools
from collections.abc import Callable


# 1) Jedna signatura, všechny druhy parametrů.
#    Všechno za holou `*` jde předat JEN jménem (keyword-only).
def connect(host: str, port: int = 5432, *, timeout: float = 3.0, **options: str) -> str:
    extra = ", ".join(f"{k}={v}" for k, v in options.items())
    return f"{host}:{port} timeout={timeout} [{extra}]"


print("1)", connect("db"))
print("  ", connect("db", 6432, timeout=1.5))
print("  ", connect(port=1, host="db", sslmode="require", app="api"))  # keyword = libovolné pořadí
try:
    connect("db", 6432, 1.5)  # type: ignore[call-arg]  # mypy říká: Too many positional arguments for "connect"
except TypeError as e:
    print("   TypeError:", e)


# 2) *args sbírá poziční argumenty do tuple, **kwargs keyword argumenty do dictu.
def total(*amounts: int, label: str = "sum") -> str:
    return f"{label}={sum(amounts)} (args je {type(amounts).__name__})"


print("2)", total(1, 2, 3))
values = [10, 20]
config = {"label": "total"}
print("  ", total(*values, **config))  # hvězdička při volání naopak rozbaluje


# 3) Funkce je hodnota (first-class) a closure si pamatuje proměnné okolí.
def make_counter() -> Callable[[], int]:
    count = 0

    def increment() -> int:
        nonlocal count  # bez toho by `count += 1` vyrobilo lokální proměnnou → UnboundLocalError
        count += 1
        return count

    return increment


counter = make_counter()
print("3)", counter(), counter(), counter(), "| nový čítač:", make_counter()())

# 4) 🧨 Late binding: closure si pamatuje PROMĚNNOU, ne její hodnotu.
#    Všechny tři lambdy sdílejí jedno `i` a čtou ho, až když je zavoláš.
late: list[Callable[[], int]] = []
for i in range(3):
    late.append(lambda: i * 10)  # noqa: B023  (ta past je pointa)
print("4) late binding:      ", [f() for f in late])

# Oprava A: default argument se vyhodnotí hned, při vytvoření funkce.
#    Krátce se to píše `lambda i=i: i * 10`.
fixed_default: list[Callable[[], int]] = []
for i in range(3):

    def bound(i: int = i) -> int:
        return i * 10

    fixed_default.append(bound)
print("   oprava default arg:", [f() for f in fixed_default])


# Oprava B: tovární funkce, každé její volání má vlastní scope s vlastním `n`.
def times_ten(n: int) -> Callable[[], int]:
    return lambda: n * 10


fixed_factory = [times_ten(i) for i in range(3)]
print("   oprava factory:    ", [f() for f in fixed_factory])


# Oprava C: functools.partial přibalí argument k funkci hned.
def mul10(n: int) -> int:
    return n * 10


fixed_partial = [functools.partial(mul10, i) for i in range(3)]
print("   oprava partial:    ", [f() for f in fixed_partial])


# 5) Dekorátor = funkce, která vezme funkci a vrátí jinou. `@logged` nad `def`
#    je jen zkratka za `add = logged(add)`.
#    `[**P, R]` říká mypy „stejné parametry a návratový typ jako originál" (víc ve F2).
def logged[**P, R](fn: Callable[P, R]) -> Callable[P, R]:
    @functools.wraps(fn)  # zkopíruje __name__ a __doc__ z fn na wrapper
    def wrapper(*args: P.args, **kwargs: P.kwargs) -> R:
        print(f"   → {fn.__name__}{args}")
        result = fn(*args, **kwargs)
        print(f"   ← {result!r}")
        return result

    return wrapper


@logged
def add(a: int, b: int) -> int:
    """Sečte dvě čísla."""
    return a + b


print("5)")
add(2, 3)
print("   díky wraps:", add.__name__, "|", add.__doc__)

# 6) lambda = jeden výraz bez `return`; typicky jako `key=`.
users = [("eva", 31), ("adam", 25), ("iva", 31)]
print("6)", sorted(users, key=lambda u: (-u[1], u[0])))

# Výstup:
# 1) db:5432 timeout=3.0 []
#    db:6432 timeout=1.5 []
#    db:1 timeout=3.0 [sslmode=require, app=api]
#    TypeError: connect() takes from 1 to 2 positional arguments but 3 were given
# 2) sum=6 (args je tuple)
#    total=30 (args je tuple)
# 3) 1 2 3 | nový čítač: 1
# 4) late binding:       [20, 20, 20]
#    oprava default arg: [0, 10, 20]
#    oprava factory:     [0, 10, 20]
#    oprava partial:     [0, 10, 20]
# 5)
#    → add(2, 3)
#    ← 5
#    díky wraps: add | Sečte dvě čísla.
# 6) [('eva', 31), ('iva', 31), ('adam', 25)]
