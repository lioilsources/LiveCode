# F1 — Python pro Go vývojáře

> V Go je proměnná **krabice s hodnotou** a přiřazení ji kopíruje. V Pythonu je
> jméno **cedulka přivázaná k objektu** a přiřazení jen přiváže další cedulku.
> A typy v signaturách jsou **nápověda, kterou interpret nečte**. Když si tyhle
> dvě věci srovnáš první den, většina otázek „co to vypíše" přestane být chyták
> a bude ti jasné, proč FastAPI validuje vstup Pydantikem.

## 1. Model běhu: všechno je objekt, jména jsou reference

CPython zdroják přeloží do bytecode a hned ho interpretuje; bloky dělá **odsazení**
a `:`. Nic se nekontroluje předem: překlep v názvu atributu nebo špatný typ uvidíš
**až za běhu, na řádku, kam program dojde**. Odtud důraz na testy a mypy.

Všechno je objekt (číslo, funkce, třída i modul) s **identitou** `id(x)`, **typem**
`type(x)` a hodnotou. Proměnná není místo v paměti, ale **jméno přivázané k objektu**:

```python
a = [1, 2, 3]
b = a               # žádná kopie: druhé jméno pro TENTÝŽ list
b.append(4)
print(a, a is b)    # [1, 2, 3, 4] True
```

**Analogie:** Go proměnná je **krabice** (přiřazení = přesypat kopii do druhé
krabice). Python jméno je **cedulka na provázku** (přiřazení = přivázat druhou
cedulku k téže věci). Objekt zanikne, až na něj žádná cedulka neukazuje.

`==` se ptá na **hodnotu** (volá `__eq__`), `is` na **identitu**: je to tentýž
objekt? (`id(a) == id(b)`, v Go porovnání pointerů.)

```python
x, y = [1, 2], [1, 2]
x == y, x is y        # (True, False): stejná hodnota, dva různé listy
n1, n2 = int("256"), int("256")
m1, m2 = int("257"), int("257")
n1 is n2, m1 is m2    # (True, False) 🧨 CPython drží čísla -5 až 256 v cache
```

🧨 `is` na číslech a stringech „někdy funguje" (cache, interning), ale je to implementační
detail. **Pravidlo:** `is` jen pro `None` a sentinely, na všechno ostatní `==`.

> Věta na pohovor: **„Proměnná v Pythonu je jméno navázané na objekt. `==`
> porovnává hodnotu, `is` identitu; `is` používám jen na `None`."**

## 2. Mutabilita a aliasing

**Immutable** (nejde změnit na místě): `int`, `float`, `bool`, `str`, `bytes`,
`tuple`, `frozenset`. **Mutable:** `list`, `dict`, `set` a skoro každá tvoje třída.
U immutable typů je ti aliasing jedno: „změna" (`s += "x"`) vždy vyrobí nový
objekt a jméno se převáže. U mutable typů vidí změnu **všechna jména**.

| | Go | Python |
|---|---|---|
| `b := a` u structu / pole | **kopie** | nic takového neexistuje |
| `b := a` u slice / mapy | sdílí data | takhle se chová **všechno** |
| argument funkce | kopie hodnoty | reference na tentýž objekt |
| chci kopii | přiřazení, `slices.Clone` | **musím si o ni říct**: `xs.copy()`, `list(xs)`, `xs[:]` |

Argumenty se předávají jako reference na objekt („pass by object reference"):
`xs.append(1)` uvnitř funkce změní list volajícího, `xs = xs + [1]` jen převáže
lokální jméno. Tři pasti, které z toho plynou a na které se ptají:

```python
# 🧨 1) Mutable default argument: default se vyhodnotí JEDNOU, při `def`
def append_bad(item: int, bucket: list[int] = []) -> list[int]:
    bucket.append(item)
    return bucket

append_bad(1)                         # [1]
append_bad(2)                         # [1, 2]  ← pamatuje si minulé volání

def append_ok(item: int, bucket: list[int] | None = None) -> list[int]:
    if bucket is None:
        bucket = []                   # nový list při každém volání
    bucket.append(item)
    return bucket

# 🧨 2) Jeden objekt, víc jmen
a = b = []                            # a i b jsou TENTÝŽ list
grid = [[0] * 3] * 3                  # třikrát TA SAMÁ řádka
grid[0][0] = 1                        # [[1, 0, 0], [1, 0, 0], [1, 0, 0]]
grid = [[0] * 3 for _ in range(3)]    # ✅ řádka vzniká pokaždé znovu

# 🧨 3) Mělká kopie kopíruje jen horní patro
order = {"items": ["pen"]}
shallow = order.copy()                # nový dict, ale "items" je TENTÝŽ list
deep = copy.deepcopy(order)           # rekurzivní kopie
order["items"].append("ink")          # shallow["items"] == ['pen', 'ink'], deep["items"] == ['pen']
```

**Pravidlo pro vlastní kód:** vstup nemutuj, vrať nový objekt (`[*xs, item]`,
`{**d, "k": v}`, `sorted(xs)`). Spusť si `examples/01-names-and-mutability.py`.

> Věta na pohovor: **„Default argument se vyhodnotí jednou při definici funkce,
> takže mutable default sdílí stav mezi voláními. Píšu `= None` a list
> vytvářím uvnitř."**

## 3. Type hints: za běhu neplatí 🧨

Tohle je „typy za běhu neexistují" z Tracku D, jen o krok dál. V TS typy hlídá
aspoň kompilátor, bez kterého kód nespustíš. Python hinty **uloží do
`__annotations__` a dál je neřeší**: program běží, i když lžou.

```python
def double(x: int) -> int:
    return x * 2

double("ab")         # 'abab' — žádná chyba, str umí * 2
age: int = "forty"   # projde taky
```

| Kdo | Kdy | Co hlídá |
|---|---|---|
| interpret | za běhu | **nic**, hint je jen metadata |
| `mypy` / pyright | staticky, v editoru a v CI | kód proti hintům: `Argument 1 to "double" has incompatible type "str"; expected "int"` |
| Pydantic | za běhu, **na hranici** systému | data proti modelu; jinak `ValidationError`, ve FastAPI odpověď 422 (F4) |

Důsledky, které musíš umět vysvětlit:

1. **`@dataclass` nevaliduje.** `User(id="abc")` u pole `id: int` vytvoří objekt se stringem.
2. **Data zvenku jsou `Any`.** `json.loads(body)` vrací `Any`, na tom mlčí i mypy (≈ `JSON.parse(s) as User`).
3. **Validace je skutečný kód:** ručně `isinstance`, nebo Pydantic `BaseModel` na
   vstupu z HTTP, fronty a env. Uvnitř služby už věříš hintům a mypy.
4. Hinty přesto piš **vždycky**: jsou jediná pojistka před spuštěním. Track běží na `mypy --strict`.

Syntaxe: `x: int`, `list[str]`, `dict[str, int]`, `str | None`, `-> None`.
Ve starším kódu uvidíš `Optional[str]`, `List[str]`, `Union[A, B]` — totéž.
**Analogie:** hint je **komentář, který umí číst stroj**. Interpret komentáře
přeskakuje; čte je mypy a čte je Pydantic. Viz `examples/04-type-hints-at-runtime.py`.

> Věta na pohovor: **„Type hinty Python za běhu nevynucuje. Staticky je kontroluje
> mypy, za běhu validuju jen na hranici systému, ve FastAPI přes Pydantic modely."**

## 4. Pravdivost a `None`

`if x:` nechce bool. **Falsy** je `None`, `False`, `0`, `0.0`, `""` a každá
**prázdná kolekce** (`[]`, `{}`, `set()`, `()`). Všechno ostatní je truthy,
včetně `"0"`, `" "` a `[0]`. Idiomy: `if not items:` pro prázdný list (v Go
`len(items) == 0`) a `if user is None:` pro `None` (jediné „nic"; ne `==`, ne `not user`).

`and` / `or` vrací **jeden z operandů**, ne bool: `a or b` je `a`, když je
truthy, jinak `b`. Z toho je past, kterou znáš jako `||` v TS:

```python
limit or 20                        # ❌ 🧨 limit=0 → 20
20 if limit is None else limit     # ✅ default jen za None
```

Python **nemá `??` ani `?.`**. Píše se to rozepsaně:

| Chci | Zápis |
|---|---|
| ternár `cond ? a : b` | `a if cond else b` |
| default za `None` (`??`) | `default if x is None else x` |
| hodnota z dictu | `d.get("k")` → `None`, `d.get("k", 0)` (⚠️ default jen když klíč **chybí**) |
| přiřadit a rovnou testovat | `if (m := pattern.search(s)) is not None:` (walrus ≈ Go `if m := f(); m != nil`) |
| rozsah | `0 <= x < 10` (řetězené porovnání) |

> Věta na pohovor: **„`x or default` nahradí každou falsy hodnotu, i nulu a prázdný
> string. Kde je `0` nebo `""` platná hodnota, testuju `is None`."**

## 5. Stringy

`str` je **immutable posloupnost Unicode code pointů**, `bytes` je jiný typ.
V Go je string posloupnost bajtů a runy dostaneš až přes `range` nebo `[]rune(s)`.

```python
s = "žluťoučký"
len(s)                  # 9   znaky (Go len() vrátí 13 bajtů)
len(s.encode())         # 13  str → bytes (UTF-8); zpátky b"\xc5\xbe".decode() → 'ž'
s[0], s[-1], s[1:4]     # ('ž', 'ý', 'luť') — indexuje po znacích
s[0] = "z"              # ❌ TypeError: 'str' object does not support item assignment
"a" + 1                 # ❌ TypeError: žádná implicitní konverze; f"a{1}" nebo str(1)
```

**f-string** je `fmt.Sprintf` přímo v literálu:

```python
name, price, n = "Eva", 12.5, 7
f"{name} platí {price:.2f}"          # 'Eva platí 12.50'          format spec za dvojtečkou
f"{n:03d} | {n:>5} | {1234567:,}"    # '007 |     7 | 1,234,567'
f"{name!r}"                          # "'Eva'"   !r = repr (≈ %q), do logů a chybových hlášek
f"{name=}, {n=}"                     # "name='Eva', n=7"          ladicí výpis
```

Denní chleba: `s.strip()`, `"a,b".split(",")`, `", ".join(parts)` (join je metoda
**oddělovače**), `s.startswith("x")`, `"needle" in s`, `s.lower()`. Všechny vrací
**nový** string. Ve smyčce sbírej do listu a na konci `"".join(parts)` (≈ `strings.Builder`).

## 6. Kolekce na jedné stránce

| Typ | Literál | Mutable | Go obdoba | Pozor |
|---|---|---|---|---|
| `list` | `[1, 2]` | ✅ | slice | `xs[1:3]` je **kopie**, ne pohled do téhož pole |
| `tuple` | `(1, "a")` | ❌ | malý struct, víc návratových hodnot | jeden prvek: `(1,)` s čárkou |
| `dict` | `{"k": 1}` | ✅ | `map` | **drží pořadí vložení**; `d["x"]` bez klíče → `KeyError` |
| `set` | `{1, 2}` | ✅ | `map[T]struct{}` | prázdný je `set()`; `{}` je dict. Prvek setu i klíč dictu musí být **hashable** (`str`, `int`, `tuple`; ne `list`) |

```python
xs = [10, 20, 30, 40]
xs[-1], xs[1:3], xs[::-1]                # (40, [20, 30], [40, 30, 20, 10])
first, *rest = xs                        # unpacking: 10, [20, 30, 40]
a, b = b, a                              # swap jako v Go
for i, x in enumerate(xs): ...           # ≈ for i, x := range xs
for name, age in zip(names, ages): ...   # dvě kolekce naráz; končí s tou kratší
for key, value in d.items(): ...         # ≈ for k, v := range m
```

**Comprehension** je `for` + `append` na jeden řádek. Na pohovoru ji čekají:

```python
squares = [n * n for n in nums if n % 2 == 0]     # list
by_id   = {u.id: u for u in users}                # dict
domains = {e.split("@")[1] for e in emails}       # set
total   = sum(o.amount for o in orders)           # generator expression: líný, bez mezilistu
```

Čti zleva: **co**, **z čeho**, **za jaké podmínky**. Víc než jeden `for` a jeden `if` → piš smyčku.
Řazení: `sorted(xs)` vrátí **nový** list, `xs.sort()` řadí na místě a vrací `None`
(🧨 po `xs = xs.sort()` máš v `xs` hodnotu `None`). Klíč: `sorted(users, key=lambda u: u.age,
reverse=True)`. `Counter`, `defaultdict`, `heapq` a generátory jsou ve F2.

## 7. Funkce

```python
def connect(host: str, port: int = 5432, *, timeout: float = 3.0, **options: str) -> str: ...

connect("db", 6432, timeout=1.5)           # poziční + keyword; port má default (⚠️ sekce 2)
connect(port=1, host="db", sslmode="x")    # keyword v libovolném pořadí; neznámé → **options (dict)
connect("db", 6432, 1.5)                   # ❌ TypeError: za holou `*` je vše keyword-only

def total(*amounts: int) -> int: ...       # *args: zbylé poziční jako tuple (≈ nums ...int)
total(*[1, 2, 3])                          # při volání `*` a `**` naopak ROZBALUJÍ list / dict
```

Keyword-only dávej volitelným parametrům: `retry(fn, attempts=3)` se čte samo,
`retry(fn, 3, True)` ne (Go na to má options struct). Funkce jsou **hodnoty**
a closure funguje jako v Go, včetně pasti, kterou mělo Go před verzí 1.22:

```python
handlers = []
for i in range(3):
    handlers.append(lambda: i * 10)
[h() for h in handlers]                          # 🧨 [20, 20, 20]

handlers.append(lambda i=i: i * 10)              # ✅ default se vyhodnotí hned
handlers.append(functools.partial(mul10, i))     # ✅ nebo tovární funkce make_handler(i)
```

Closure si pamatuje **proměnnou, ne hodnotu** (late binding) a `for` nevytváří
novou proměnnou pro každou iteraci. `lambda` je jeden výraz bez `return`; delší věci piš `def`.

**Dekorátor** je funkce, která vezme funkci a vrátí jinou; `@logged` nad `def add`
je zkratka za `add = logged(add)`. Uvidíš ho všude: `@app.get("/users")`, `@pytest.fixture`.

```python
def logged[**P, R](fn: Callable[P, R]) -> Callable[P, R]:
    @functools.wraps(fn)                   # zachová __name__ a __doc__ originálu
    def wrapper(*args: P.args, **kwargs: P.kwargs) -> R:
        print(f"→ {fn.__name__}{args}")
        return fn(*args, **kwargs)
    return wrapper
```

`[**P, R]` říká mypy „stejné parametry a návratový typ jako originál" (F2). Bez
`wraps` se zabalená funkce jmenuje `wrapper`. Viz `examples/02-functions-closures.py`.

## 8. Třídy

```python
class Account:
    default_currency = "CZK"               # CLASS atribut: jeden pro všechny instance

    def __init__(self, owner: str, balance: int = 0) -> None:   # konstruktor
        self.owner = owner                 # INSTANCE atribut vzniká přiřazením do self
        self._balance = balance            # _x = „interní", jen konvence

    @property
    def balance(self) -> int:              # self je explicitní (≈ receiver v Go)
        return self._balance               # čte se jako pole: acc.balance

    @classmethod
    def empty(cls, owner: str) -> "Account":   # alternativní konstruktor (≈ NewAccount)
        return cls(owner)
```

`@staticmethod` je obyčejná funkce ve jmenném prostoru třídy (bez `self` i `cls`).
Jméno třídy uvnitř ní ještě neexistuje, proto typ v uvozovkách (`"Account"`) nebo `Self`.

🧨 **Sdílený mutable class atribut** (stejná nemoc jako mutable default):

```python
class Team:
    members: list[str] = []              # ❌ jeden list pro všechny týmy
    def add(self, name: str) -> None:
        self.members.append(name)
a, b = Team(), Team()
a.add("eva")                             # b.members == ['eva']
```

`self.members` hledá na instanci, pak na třídě: čtení a `.append` sáhnou na třídní list,
až **přiřazení** vytvoří atribut instance. Oprava: `self.members: list[str] = []` v `__init__`.

### Dunder metody: rozhraní k jazyku

V Go máš u structu `==` a `%v` zadarmo. Python třída bez dunderů porovnává
**identitu** a vypíše se jako `<__main__.Account object at 0x…>`.

| Metoda | Kdy se volá | Go obdoba |
|---|---|---|
| `__repr__` | `repr(x)`, `f"{x!r}"`, výpis v listu, hláška v testu | `String()`, `%#v` |
| `__eq__` | `==` | `==` u structu |
| `__hash__` | klíč dictu, prvek setu | comparable typ jako klíč mapy |
| `__len__`, `__iter__`, `__add__`, `__lt__` | `len(x)`, `for … in x`, `+`, `<` (a tím `sorted`) | — |

🧨 Definuješ-li `__eq__` bez `__hash__`, Python hash **vypne**
(`TypeError: unhashable type`). Obě metody musí vycházet ze stejných polí
a `__eq__` s cizím typem vrací `NotImplemented`, ne výjimku.

V praxi to ručně nepíšeš: **`@dataclass`** nad třídou s anotovanými poli
vygeneruje `__init__`, `__repr__` a `__eq__`, `@dataclass(frozen=True)` přidá
immutabilitu a `__hash__` (F2). Ručně to ale umět musíš, ptají se na to (drill 01).

### Dědičnost, privátnost, duck typing

- **Dědičnost:** `class SavingsAccount(Account):`. Rodičovský `__init__` se sám
  nezavolá; první řádek tvého je `super().__init__(owner)`.
- **Privátnost je konvence.** `_x` znamená „nesahat", jazyk nic nevynucuje (v Go rozhoduje
  velké písmeno). `__x` se přejmenuje na `_Account__x` (name mangling): brání kolizi v potomcích.
- **Duck typing:** nezajímá tě, čím objekt *je*, ale co *umí*. Typově to
  popisuje `Protocol`, implicitně splněný interface jako v Go (F2).
- **Injekce konstruktorem** místo hluboké dědičnosti. Tvar každé služby ve FastAPI:

```python
class Clock(Protocol):
    def now(self) -> datetime: ...

class SessionService:
    def __init__(self, clock: Clock) -> None:    # ≈ NewSessionService(clock Clock)
        self._clock = clock                      # test podstrčí FakeClock
```

> Věta na pohovor: **„Závislosti předávám konstruktorem a typuju je Protocolem.
> Třída o konkrétní implementaci neví a v testu ji nahradím fakem."**

## 9. `match`: type switch, který umí rozbalovat

```python
def render(n: Email | Sms | Push) -> str:
    match n:
        case Email(to=to, subject=subject):         # class pattern: isinstance + atributy
            return f"email to {to}: {subject}"
        case Sms(phone, text) if len(text) > 10:    # pozičně (u dataclass) + guard
            return f"sms to {phone}: {text[:10]}…"
        case Sms(phone, text):
            return f"sms to {phone}: {text}"
        case Push(silent=True):                     # literál = podmínka na hodnotu
            return "silent push"
        case Push(title=title):
            return f"push: {title}"
```

| Pattern | Příklad | Matchne |
|---|---|---|
| literál, OR | `case 200 \| 201:` | rovnost hodnoty |
| capture | `case x:` | **cokoli**, naváže do `x` |
| wildcard | `case _:` | cokoli, nic nenaváže (≈ `default`) |
| class | `case Circle(r=r):` | `isinstance` + atributy |
| mapping | `case {"type": "click", "x": int(x)}:` | dict s těmi klíči a typy; **klíče navíc nevadí** (JSON z webhooku) |

🧨 **Holé jméno je capture, ne porovnání s konstantou.** Porovnává se jen
literál a jméno **s tečkou** (`case HTTPStatus.NOT_FOUND:`, `case Color.RED:`):

```python
NOT_FOUND = 404
match status:
    case 200: ...
    case NOT_FOUND: ...    # ❌ chytí COKOLI (i 500) do nové proměnné NOT_FOUND
```

Úplnost hlídá jen mypy, za běhu funkce bez `case _` tiše vrátí `None`. Když
variantu zapomeneš, mypy ohlásí `Missing return statement`; s `case _:
assert_never(n)` řekne i kterou (F2). Viz `examples/03-classes-dunder-match.py`.

## 10. Chyby na jedné stránce

Python nemá `if err != nil`. Chyba je **výjimka**: letí nahoru zásobníkem, dokud ji
někdo nechytí. Mechanika jako `panic` / `recover`, jenže tady je to běžný řídicí tok.

```python
def parse_port(raw: str) -> int:
    try:
        port = int(raw)                                   # může hodit ValueError
    except ValueError as e:                               # chytej KONKRÉTNÍ typ
        raise ConfigError(f"bad port: {raw!r}") from e    # ≈ fmt.Errorf("…: %w", err)
    else:                                                 # jen když try prošel bez výjimky
        if not 0 < port < 65536:
            raise ConfigError(f"port out of range: {port}")
        return port
    finally:                                              # vždycky (≈ defer)
        print("parse_port done")
```

| Go | Python |
|---|---|
| `return fmt.Errorf(…)` | `raise ValueError("…")` |
| `if err != nil { return err }` | nic; výjimka propadne sama |
| `errors.Is` / `errors.As` | `except NotFoundError as e:` (podle třídy, včetně potomků) |
| `defer f.Close()` | `finally:` nebo `with open(…) as f:` |
| vlastní typ chyby | `class ConfigError(Exception): pass` |

⚠️ Nikdy holé `except:` (spolkne i Ctrl+C) a nikdy `except Exception: pass`. Hierarchie
výjimek, vlastní chyby a context managery jsou ve F2.
**EAFP vs LBYL:** Python dává přednost „zkus to a chyť chybu" (*easier to ask
forgiveness than permission*) před „nejdřív se zeptej" (*look before you leap*):

```python
try:                         # EAFP: idiomatické, jedno hledání
    value = cache[key]
except KeyError:             # LBYL by bylo `if key in cache:` před čtením (zvyk z Go)
    value = load(key)
```

## 11. Scope a moduly

Jména se hledají v pořadí **LEGB**: **L**ocal → **E**nclosing (obalující funkce)
→ **G**lobal (modul) → **B**uiltins. Scope dělá jen **funkce, třída a modul**;
`if`, `for`, `while`, `with` ani `try` ne. A přiřazení kdekoli ve funkci dělá ze
jména **lokální proměnnou pro celou funkci**:

```python
for i in range(3):
    last = i * 2
print(i, last)        # 2 4 — obě proměnné žijí dál (v Go by neexistovaly)

counter = 0
def bump() -> None:
    counter += 1      # 🧨 UnboundLocalError: cannot access local variable 'counter' …
```

Opraví to `global counter` (proměnná modulu) nebo `nonlocal count` (proměnná
obalující funkce, viz čítač v `examples/02`); číst vnější proměnnou smíš i bez nich.

**Modul je soubor**, balíček adresář. Import modul **spustí** (jednou, pak leží
v `sys.modules`), takže kód na úrovni modulu běží už při importu:

```python
import json                                  # json.loads(…)
from datetime import datetime, timedelta     # konkrétní jména

if __name__ == "__main__":    # True jen při `python main.py`, ne při importu
    main()                    # ≈ func main() v package main
```

Žádný `export` ani velké písmeno: importovat jde všechno, `_name` je konvence „interní".
⚠️ Soubor `json.py` nebo `random.py` v projektu **zastíní** modul ze stdlib. Závislosti jsou
v `pyproject.toml` (≈ `go.mod`), izolované prostředí ve `.venv/`, obojí řídí `uv`:

```bash
uv sync             # vytvoří .venv a nainstaluje přesně podle uv.lock (≈ go mod download)
uv add fastapi      # přidá závislost (≈ go get); ve starších projektech pip + requirements.txt
uv run pytest       # spustí příkaz uvnitř .venv, bez `source .venv/bin/activate`
```

## 12. Shrnutí — pravidla do kapsy

| Past | Správně |
|---|---|
| `b = a` u listu / dictu „kopíruje" | je to alias; kopie `a.copy()`, hluboká `copy.deepcopy(a)` |
| `def f(x, acc=[])` | `acc: list[int] \| None = None` + `if acc is None: acc = []` |
| `[[0] * 3] * 3` | `[[0] * 3 for _ in range(3)]` |
| class atribut `items = []` | `self.items = []` v `__init__` |
| `x == None`, `is` na číslech a stringech | `x is None`; jinak `==` |
| `x or default` u čísel a stringů | `default if x is None else x` |
| věřit hintům na vstupu | mypy staticky, Pydantic na hranici |
| `lambda: i` ve smyčce | `lambda i=i: i`, `partial`, tovární funkce |
| `case CONST:` | `case Module.CONST:` nebo literál |
| `__eq__` bez `__hash__` | obojí ze stejných polí, nebo `@dataclass(frozen=True)` |
| `7 / 2` a `-7 // 2` jako v Go | `/` je vždy float (`3.5`); `//` zaokrouhluje **dolů** (`-4`, Go dá `-3`) |
| `counter += 1` vnější proměnné | `nonlocal` / `global`, lépe objekt |

## Kontrolní otázky

1. Co vypíše tenhle kód a proč? Jak funkci opravíš? A kde jinde v Pythonu narazíš
   na stejný mechanismus (jeden objekt vytvořený při definici, sdílený všemi)?

   ```python
   def add(item, bucket=[]):
       bucket.append(item)
       return bucket
   a, b, c = add(1), add(2), add(3, [])
   print(a, b, c, a is b)
   ```
2. Kolega tvrdí, že `def create_user(data: UserIn) -> User` díky hintu nikdy
   nedostane `age` jako string. V čem se plete? Kdo hint hlídá staticky, kdo za
   běhu, a proč na vstup z HTTP nestačí `@dataclass`?
3. Handler má `limit: int | None = None` a začíná `limit = limit or 20`. Jaký
   vstup ten bug odhalí a jak to napíšeš správně? Proč je `x is None` v pořádku,
   ale `x is 1000` nebo `is` mezi dvěma stringy chyba?
