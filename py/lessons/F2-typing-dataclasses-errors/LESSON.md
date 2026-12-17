# F2 — Typy, dataclasses, chyby a kolekce

> Včera jsi viděl, že hinty interpret ignoruje. Dnes z nich uděláš kompilátor:
> `mypy --strict` hlídá to, co v Go hlídá `go build`. K tomu čtyři věci, které
> napíšeš na každém live codingu: `Protocol` (tvůj Go interface), `@dataclass`
> (tvůj struct), výjimka s `raise … from` (tvoje `%w`) a `Counter` + `sorted`,
> na kterých stojí každá „rychlá" úloha.

## 1. Type hints pořádně

| Go | TS | Python | Starší kód / poznámka |
|---|---|---|---|
| `*int`, `(int, bool)` | `number \| undefined` | `int \| None` | `Optional[int]` |
| `[]string` | `string[]` | `list[str]` | `List[str]` z `typing` |
| `map[string]int` | `Record<string, number>` | `dict[str, int]` | `Dict[str, int]` |
| dvě návratové hodnoty | `[string, number]` | `tuple[str, int]` | `tuple[int, ...]` = libovolná délka |
| `func(int) string` | `(n: number) => string` | `Callable[[int], str]` | z `collections.abc` |
| typované konstanty | `'asc' \| 'desc'` | `Literal["asc", "desc"]` | za běhu obyčejný `str` |
| `const` | `const`, `readonly` | `MAX: Final = 3` | hlídá jen mypy, interpret přepis dovolí |
| `type ID = string` (alias) | `type ID = string` | `type UserId = str` | `UserId: TypeAlias = str` |
| `type ID string` (nový typ) | branded type | `UserId = NewType("UserId", str)` | za běhu obyčejný `str` |

```python
class Movie(TypedDict):                          # ≈ TS interface pro JSON; za běhu obyčejný dict
    title: str
    year: int

m: Movie = {"title": "Alien"}                    # ❌ Missing key "year" for TypedDict "Movie"
```

### `Any` vs `object` (TS `any` vs `unknown`)

`Any` kontrolu vypíná a šíří se dál (výsledek je zase `Any`). Do `object` taky
přiřadíš cokoli, ale než na něm něco zavoláš, musíš zúžit.

```python
def loud(x: Any) -> None:
    print(x.upper())            # mypy mlčí i se --strict; spadne až za běhu na AttributeError

def safe(x: object) -> None:
    # print(x.upper())          ❌ "object" has no attribute "upper"
    if isinstance(x, str):
        print(x.upper())        # ✅ zúženo na str
```

`json.loads()` vrací `Any` a ten se tiše rozleze celým programem. `cast(User, data)`
je TS `data as User`: za běhu **nedělá nic**, checker ti jen uvěří. Go `x.(T)` aspoň
zpanikaří, `cast` nikdy. Na hranici proto validuj (Pydantic, F4) nebo zužuj.

### Narrowing, `TypeIs`, úplnost

```python
def label(v: int | str | None) -> str:
    if v is None:               # None vždy přes `is`; `if not v` spolkne i 0 a ""
        return "-"
    if isinstance(v, int):      # ≈ Go type switch, TS typeof / instanceof
        return f"#{v}"
    return v.upper()            # zbyl str

def is_movie(x: object) -> TypeIs[Movie]:       # 3.13; ≈ TS `x is Movie`
    return isinstance(x, dict) and isinstance(x.get("title"), str) and isinstance(x.get("year"), int)
```

`TypeIs` zúží obě větve (`if` i `else`), starší `TypeGuard` jen `if`. ⚠️ Guard je
slib, který mypy nekontroluje (`return True` projde), takže ho testuj. ⚠️ `str`
se na `Literal` porovnáním nezúží (`if raw in ("asc", "desc")` nestačí); pro vstup
zvenku použij `StrEnum`: `Direction(raw)` validuje za běhu.

```python
type Event = Paid | Refunded | Failed           # frozen dataclasses z F1

def describe(e: Event) -> str:
    match e:
        case Paid(amount=a):
            return f"paid {a}"
        case Refunded(amount=a, reason=r):
            return f"refunded {a} ({r})"
        case _:
            assert_never(e)     # ❌ Argument 1 to "assert_never" has incompatible type "Failed"; expected "Never"
```

`assert_never` je TS `never`: přidáš variantu, zapomeneš větev a mypy ukáže přesně
kam. Go tohle neumí (type switch úplnost nehlídá). Funguje i pro `Enum` a `Literal`.

### Co přidá `mypy --strict`

| Bez `--strict` projde | Se `--strict` |
|---|---|
| funkce bez anotací; její tělo se **vůbec nekontroluje** | `Function is missing a type annotation` |
| `def f(xs: list) -> dict` | `Missing type arguments for generic type "list"` |
| `return json.loads(s)` z funkce `-> int` | `Returning Any from function declared to return "int"` |
| `# type: ignore`, které už nic neskrývá | `Unused "type: ignore" comment` |

> Věta na pohovor: **„Hinty jsou pro checker, ne pro interpret: `mypy --strict`
> v CI je můj kompilátor. `Any` kontrolu vypíná a `cast` je lež checkeru, takže
> na hranici beru `object` a zužuju, nebo validuju Pydantikem."**

## 2. `Protocol` vs `ABC`

```python
class Notifier(Protocol):                       # Go: type Notifier interface { Send(to, text string) bool }
    def send(self, to: str, text: str) -> bool: ...

class EmailNotifier:                            # žádné dědění, žádné „implements"
    def send(self, to: str, text: str) -> bool:
        return True

def notify_all(n: Notifier, users: Iterable[str], text: str) -> int:
    return sum(n.send(u, text) for u in users)

class Storage(ABC):                             # Java / C#: abstract class
    @abstractmethod
    def read(self, key: str) -> str | None: ...

    def read_or(self, key: str, default: str) -> str:      # sdílená implementace
        value = self.read(key)
        return default if value is None else value
```

| | `Protocol` | `ABC` + `@abstractmethod` |
|---|---|---|
| Typování | structural: stačí tvar | nominální: musíš dědit |
| Obdoba | Go interface, TS `interface` | Java abstract class; v Nestu `abstract class` jako DI token |
| Kdo ho definuje | **konzument** (malý, 1–2 metody) | autor hierarchie |
| Chybějící metodu ohlásí | mypy u volání; za běhu až `AttributeError` při zavolání | mypy + při vytvoření instance **`TypeError: Can't instantiate abstract class …`** |
| Sdílený kód | spíš ne | ✅ template method |
| Cizí třída (stdlib, knihovna, fake v testu) | ✅ splní bez úprav | ❌ musela by dědit |

**Kdy co:** závislost, kterou chceš v testu vyměnit za fake (hodiny, repozitář,
HTTP klient) → `Protocol`. Rodina tříd se společným kódem, kde má neúplná
implementace spadnout hned při startu (pluginy) → `ABC`. Jako v Go platí „accept
interfaces, return structs": parametr typuj protokolem, vracej konkrétní třídu.
Místo `var _ Notifier = (*EmailNotifier)(nil)` smíš z protokolu explicitně dědit.

```python
class HasId(Protocol):
    @property
    def id(self) -> str: ...        # „stačí mi číst"
```

⚠️ `id: str` v protokolu znamená čtení **i zápis**. Frozen dataclass ani
`NamedTuple` zápis neumí a mypy je odmítne (`expected settable variable, got
read-only attribute`). Pro data jen ke čtení piš do protokolu `@property`.

`@runtime_checkable` povolí `isinstance(x, Closer)` (Go `c, ok := x.(io.Closer)`).
⚠️ Kontroluje jen **jména** atributů: jiná signatura i `close = 42` projdou.
Bez dekorátoru hodí `isinstance` `TypeError`. → `examples/01-protocol-generics.py`

> Věta na pohovor: **„`Protocol` je Go interface: structural, implicitní,
> definuje ho konzument. `ABC` je nominální a neúplnou třídu odmítne už při
> vytvoření instance. Závislosti typuju protokolem, v testu podstrčím fake bez dědění."**

## 3. Generika

| Go | Python 3.12+ (PEP 695) | Starší kód |
|---|---|---|
| `func First[T any](xs []T) (T, bool)` | `def first[T](xs: Sequence[T]) -> T \| None` | `T = TypeVar("T")` nad funkcí |
| `[K comparable]` | `[K: Hashable]` | `TypeVar("K", bound=Hashable)` |
| `[T interface{ GetID() string }]` | `[T: HasId]` (Protocol jako bound) | `TypeVar("T", bound=HasId)` |
| `[T ~int \| ~string]` | `[T: (int, str)]` (výčet povolených typů) | `TypeVar("T", int, str)` |
| `type Stack[T any] struct{…}` | `class Stack[T]:` | `class Stack(Generic[T]):` |
| `var zero T` | ❌ typ za běhu neexistuje → vrať `None` | |
| metoda s vlastním type parametrem ❌ | ✅ `def map[U](self, f: Callable[[T], U]) -> Stack[U]` | |

```python
def first[T](xs: Sequence[T]) -> T | None:
    return xs[0] if xs else None

def by_id[T: HasId](items: Iterable[T], id: str) -> T | None:
    return next((x for x in items if x.id == id), None)

class Repo[T: HasId]:
    def __init__(self) -> None:
        self._items: dict[str, T] = {}

repo = Repo[User]()                 # typ explicitně; u funkcí ho mypy odvodí z argumentů
```

Proč `by_id[T: HasId]` a ne `def by_id(items: Iterable[HasId], …) -> HasId | None`?
Generická verze **vrátí původní typ** (`User | None`), negenerická jen ořezaný
`HasId`. Stejný důvod jako u TS `<T extends { id: string }>`. Starý zápis přes
`TypeVar` uvidíš všude; ruff na něj upozorní (`UP046`, `UP047`).

**Variance jedním odstavcem.** `list[Dog]` není `list[Animal]`, stejně jako v Go
`[]Dog` není `[]Animal`: funkce by do něj mohla přidat kočku. `list` je proto
**invariantní**. `Sequence[Dog]` ale `Sequence[Animal]` je, protože se z ní jen
čte (**kovariantní**); tohle Go nemá. Praktické pravidlo: **parametry typuj
`Sequence[T]` / `Iterable[T]` / `Mapping[K, V]`, vracej `list[T]` / `dict[K, V]`**.
mypy ti to napoví sám: `"list" is invariant … Consider using "Sequence" instead`.
A jako v Go: generika, když se mění **typ**, protokol, když se mění **chování**.

## 4. Modelování dat: `@dataclass`, `NamedTuple`, `TypedDict`, Pydantic, `Enum`

```python
@dataclass(frozen=True, slots=True)
class Money:
    amount: int
    currency: str = "CZK"

    def __post_init__(self) -> None:             # běží po vygenerovaném __init__
        if self.amount < 0:
            raise ValueError("amount must be >= 0")

@dataclass(kw_only=True)
class Order:
    id: str = field(default_factory=lambda: uuid4().hex)    # nová hodnota pro každou instanci
    customer: str
    items: list[str] = field(default_factory=list)
    status: Status = Status.OPEN

price = Money(100)
cheaper = replace(price, amount=80)              # nový objekt; __post_init__ běží znovu
asdict(Order(customer="ann"))                    # rekurzivně na dict (pro JSON)
```

| Volba | Co dělá |
|---|---|
| (výchozí) | `__init__`, `__repr__`, `__eq__` podle polí: to, co má Go struct zadarmo |
| `frozen=True` | přiřazení → `FrozenInstanceError`; přidá `__hash__` → jde do `set` a jako klíč `dict` (bez `frozen` je `unhashable`) |
| `order=True` | `<`, `>`: porovnává pole jako tuple, v pořadí deklarace |
| `slots=True` | bez `__dict__`: méně paměti, překlep v atributu → `AttributeError` |
| `kw_only=True` | jen pojmenované argumenty; pole bez defaultu smí stát za polem s defaultem |

- 🧨 `items: list[str] = []` dataclass odmítne už při definici třídy: `ValueError:
  mutable default <class 'list'> for field items is not allowed: use default_factory`.
  U funkcí tě v F1 nezastavil nikdo. Stejná past jinak: `id: str = uuid4().hex`
  se vyhodnotí **jednou** a všechny instance sdílí jedno id.
- ⚠️ Dataclass **typy nevaliduje**: `Order(customer=42)` projde. Co má platit, napiš
  do `__post_init__`. Ve frozen třídě tam normalizuješ jen přes
  `object.__setattr__(self, "currency", self.currency.upper())`.
- 🧨 `frozen` je **mělký**: `frozen` třída s polem `list` jde dál měnit přes
  `.append` a `hash()` na ní spadne. Do frozen tříd dávej `tuple[str, ...]` / `frozenset`.

| | Validuje za běhu | Za běhu je to | Kdy |
|---|---|---|---|
| `@dataclass` | ❌ (jen tvůj `__post_init__`) | třída | doménové entity, hodnotové objekty, interní DTO |
| `NamedTuple` | ❌ | `tuple` (rozbalení, index) | malý záznam z funkce: `lo, hi = bounds(xs)` |
| `TypedDict` | ❌ | `dict` | tvar JSON, který nechceš převádět na objekty |
| Pydantic `BaseModel` | ✅ parsuje a převádí (`"123"` → `123`) | třída | **hranice systému**: tělo requestu, config, cizí JSON (F4) |

Pravidlo: **Pydantic na hranici, dataclass uvnitř.** V Nestu to byly DTO
s `class-validator` proti obyčejným doménovým třídám.

```python
class Status(StrEnum):
    OPEN = "open"
    PAID = "paid"

status = Status("paid")             # z hodnoty; neznámá → ValueError: 'x' is not a valid Status
status is Status.PAID               # True: člen je singleton, porovnávej přes `is`
status == "paid"                    # True: StrEnum JE str (JSON, f-string, klíč dictu)
[s.value for s in Status]           # výčet za běhu: ['open', 'paid']
```

🧨 Obyčejný `Enum` se hodnotě nerovná (`Color.RED == "red"` je `False`; mypy
`--strict` hlásí `Non-overlapping equality check`) a `json.dumps` na něm spadne.
`Literal["open", "paid"]` je jen typ pro checker (TS union literálů); `Enum`
existuje i za běhu a umí výčet a převod z hodnoty. → `examples/02-dataclasses-enums.py`

## 5. Výjimky

```
BaseException
├── KeyboardInterrupt, SystemExit, GeneratorExit
├── asyncio.CancelledError        ← zrušení tasku (F3)
└── Exception                     ← všechno, co chytáš ty
    ├── ValueError, TypeError, AttributeError, KeyError, IndexError, …
    ├── OSError → FileNotFoundError, ConnectionError, TimeoutError
    └── AppError → NotFoundError, …   (tvoje hierarchie)
```

- ❌ Holé `except:` chytí i Ctrl+C, `sys.exit()` a zrušení tasku: program nejde
  zastavit a timeouty v asyncio přestanou fungovat.
- `except Exception` tyhle tři pustí dál, ale chytí každý bug (`TypeError`, …).
  Patří jen na **hranici** (handler, smyčka workeru) a s logem. Jinde nejužší typ.

```python
class AppError(Exception):
    """Kořen: `except AppError` chytí všechny naše chyby a žádný bug."""

class NotFoundError(AppError):
    def __init__(self, entity: str, id: str) -> None:
        super().__init__(f"{entity} {id} not found")    # bez toho je str(e) "('order', 'o1')"
        self.entity = entity
        self.id = id

def load_total(order_id: str) -> int:
    try:
        return DB[order_id]
    except KeyError as e:
        raise NotFoundError("order", order_id) from e   # ≈ fmt.Errorf("…: %w", err)
```

| Go | Python |
|---|---|
| sentinel `ErrNotFound`, typ `*NotFoundError` | třída `NotFoundError(AppError)` |
| `fmt.Errorf("ctx: %w", err)` | `raise AppError("ctx") from e` |
| `errors.As(err, &nf)` | `except NotFoundError as nf:` a pak `nf.id` |
| `errors.Is(err, ErrNotFound)` | `except NotFoundError:` / `isinstance(e, NotFoundError)` |
| `if err != nil { return err }` | nic: výjimka letí sama |
| zalogovat a `return err` | `except X: log(…); raise` (holé `raise` = stejná výjimka, původní traceback) |

🧨 **Rozdíl proti Go:** `errors.Is/As` prochází celý řetěz, `except` se dívá jen
na **vrchní** typ. Zabalíš-li `NotFoundError` do `StorageError`, `except
NotFoundError` už nezabere. Bal proto tam, kde měníš úroveň abstrakce (`KeyError`
→ `NotFoundError`); doménové chyby, které má volající chytat, nech letět.

- `raise X from e` nastaví `__cause__`; traceback řekne *„The above exception was
  the direct cause of the following exception"*. Příčina je v `e.__cause__` (`errors.Unwrap`).
- `raise X` uvnitř `except` bez `from` nastaví jen `__context__`; traceback řekne
  *„During handling of the above exception, another exception occurred"* a vypadá
  to jako bug v obsluze. ruff to hlídá (`B904`). `from None` řetěz skryje.

```python
try:
    row = parse(line)           # do try jen to, co smí selhat
except ValueError as e:
    log.warning("skip: %s", e)
else:
    save(row)                   # jen když try nehodilo; chyby ze save tenhle except NEchytá
finally:
    f.close()                   # vždy: po chybě i po return; 🧨 `return` tady by výjimku zahodil
```

**`ExceptionGroup`** nese víc chyb najednou, typicky z úloh běžících souběžně:
`asyncio.TaskGroup` (F3) ji vyhodí, když selže jeden nebo víc tasků. Chytá se přes
`except* ValueError as eg:` (chyby jsou v `eg.exceptions`) a na rozdíl od `except`
může proběhnout **víc** větví `except*` za sebou.

**EAFP vs LBYL.** Go je „look before you leap" (`if v, ok := m[k]; ok`). Python
radši zkusí a chytí: `try: return cache[key]` + `except KeyError: return load(key)`.
EAFP vyhrává, kde je kontrola a akce závod (`os.path.exists` + `open`) nebo kde
by kontrola dělala práci dvakrát (`int(s)`). Levný test nech jako test (`if x is None`).

**Result styl** má smysl dál: „nenalezeno" jako `T | None` (`find` vedle `get`,
`dict.get`), validace sbírající víc chyb najednou, dávka, kde selhání položky
nesmí zastavit zbytek. Ve službě pod FastAPI ale házej doménové výjimky a na HTTP
je mapuj exception handlerem (F5). → `examples/03-exceptions-context-managers.py`

> Věta na pohovor: **„Chyby jsou třídy pod jedním kořenem, data nesou v atributech.
> Nízkoúrovňovou chybu balím přes `raise … from e`, to je `%w`. Chytám nejužší
> typ; `except Exception` jen na hranici s logem, holé `except:` nikdy, protože
> spolkne i `CancelledError`."**

## 6. Context managery — `with` je Pythoní `defer`

```python
with open(path) as f:           # Go: f, err := os.Open(path); defer f.Close()
    data = f.read()
with lock:                      # Go: mu.Lock(); defer mu.Unlock()
    counter += 1
```

Proti `defer`: úklid proběhne na konci **bloku**, ne funkce; co je úklid,
rozhoduje objekt, ne volající; a objekt se dozví, jestli tělo skončilo výjimkou.
Protokol jsou dvě metody: `__enter__` (vrací hodnotu za `as`) a
`__exit__(exc_type, exc, tb)` (běží vždy; `return True` by výjimku spolklo).
V praxi ho napíšeš jako generátor:

```python
@contextmanager
def transaction(conn: Connection) -> Iterator[Connection]:
    conn.begin()                # ≈ __enter__
    try:
        yield conn              # tělo `with` běží tady
    except BaseException:       # i zrušený task musí udělat rollback
        conn.rollback()
        raise                   # 🧨 bez raise chybu spolkneš
    else:
        conn.commit()
    finally:
        conn.close()            # ≈ __exit__
```

Ještě `contextlib.suppress(FileNotFoundError)` místo `try / except / pass` a
`ExitStack` pro počet zdrojů známý až za běhu (`enter_context(cm)`, `callback(fn)`;
uklízí pozpátku jako řada `defer`). Stejný tvar: `async with` (F3), lifespan (F5).

## 7. Kolekce a iterace

### `dict`

| Go | Python | Pozor |
|---|---|---|
| `v := m[k]` (zero value) | `d[k]` | 🧨 chybějící klíč → `KeyError` |
| `v, ok := m[k]` | `d.get(k)` → `None`; `k in d` | `d.get(k) or default` zahodí i uloženou `0` / `""` |
| `m[k] = append(m[k], v)` | `d.setdefault(k, []).append(v)` | nebo `defaultdict(list)` |
| `delete(m, k)` | `d.pop(k, None)` | `del d[k]` na chybějícím → `KeyError` |
| `for k, v := range m` (náhodné pořadí) | `for k, v in d.items()` | pořadí **vložení** je garantované |
| `maps.Copy(dst, src)` | `merged = a \| b` (pravý vyhrává) | mělká kopie |

### `collections` a `heapq`

| Typ | K čemu | Tvar |
|---|---|---|
| `Counter` | frekvence, top-K | `Counter(words).most_common(3)` (⚠️ shody v pořadí prvního výskytu); chybějící klíč vrací `0` a nezaloží se |
| `defaultdict(list)` | grouping | `groups[k].append(v)`; 🧨 i **čtení** chybějícího klíče ho založí → ven vracej `dict(groups)` |
| `deque` | fronta, BFS, posuvné okno | `append` / `popleft` v O(1) (🐢 `list.pop(0)` je O(n)); `deque(maxlen=n)` |
| `heapq` | priority queue, top-K ze streamu | **min**-halda nad listem: `heappush`, `heappop`, `nlargest(k, xs)`; max = záporný klíč; shody rozhodne `(prio, seq, item)` |
| `OrderedDict` | LRU cache | `move_to_end(k)` + `popitem(last=False)` |

### Řazení

```python
nums = [10, 9, 1, 100]
sorted(nums)                    # [1, 9, 10, 100]: NOVÝ list, číselně (žádná JS past)
nums = nums.sort()              # 🧨 .sort() řadí na místě a vrací None → nums je None
                                #    mypy: Incompatible types in assignment (expression has type "None", …)
sorted(users, key=lambda u: (-u.score, u.name))                                   # score ↓, name ↑
sorted(sorted(users, key=lambda u: u.name), key=lambda u: u.team, reverse=True)   # team ↓, name ↑
```

- Žádný komparátor jako `sort.Slice` nebo TS `(a, b) => …`, jen `key`: funkce,
  která z prvku udělá porovnatelnou hodnotu. Tuple se porovnávají po složkách.
- Řazení je **stabilní**, i s `reverse=True`. Smíšené směry u stringů (nejde `-`)
  proto řeš dvěma průchody: nejdřív méně významný klíč, pak významnější.
- 🧨 `reverse=True` otočí **všechny** složky tuple klíče.
- 🧨 `sorted([3, "a"])` → `TypeError`; `sorted(["bob", "Zed"])` dá `Zed` první → `key=str.lower`.

### Iterable vs iterator, generátory

| | Iterable | Iterator |
|---|---|---|
| Umí | `iter(x)` vydá nový iterátor | `next(it)`; **jeden průchod** |
| Příklady | `list`, `tuple`, `dict`, `str`, `set`, `range` | generátor, `map`, `filter`, `zip`, `enumerate`, soubor |
| Druhý průchod | ✅ | 🧨 prázdný, bez chyby |
| Hint | `Iterable[T]` (parametr), `Sequence[T]` (chci `len` / index) | `Iterator[T]` (návrat generátoru) |

```python
def read_ids(path: str) -> Iterator[int]:       # funkce s `yield` = generátor
    with open(path) as f:
        for line in f:                          # líně: v paměti je vždy jeden řádek
            yield int(line)

ids = read_ids("ids.txt")       # nic se nespustilo, ani open()
total = sum(ids)                # první průchod
biggest = max(ids)              # 🧨 ValueError: max() iterable argument is empty
```

Generátor je Go `iter.Seq[T]` (range-over-func) nebo TS `function*`: volající si
tahá hodnoty po jedné. Potřebuješ dva průchody → `ids = list(read_ids(…))` (za
cenu paměti). `(n * n for n in xs)` je generátor, `[n * n for n in xs]` hotový
list; `sum(n * n for n in xs)` nic nematerializuje. 🧨 I `x in gen` ho spotřebuje.

### `itertools` a vestavěné funkce

| Funkce | Co dělá | Pozor |
|---|---|---|
| `chain(a, b)` | spojí iterables bez kopie | |
| `islice(it, n)` | prvních `n`, i z nekonečného zdroje | generátor nejde `[:n]` |
| `batched(xs, n)` | dávky po `n` jako tuple (3.12+) | poslední může být kratší |
| `groupby(xs, key)` | seskupí **sousední** prvky se stejným klíčem | 🧨 bez `sorted(xs, key=key)` vrátí tutéž skupinu víckrát; na pohovoru radši `defaultdict(list)` |
| `any(…)` / `all(…)` | zkratové vyhodnocení, ideálně nad generátorem | `all([])` je `True` |
| `min(xs, default=None)` | minimum i z prázdného vstupu | bez `default` → `ValueError` |

### 🧨 Mutace při iteraci

```python
for n in nums:
    if n % 2 == 0:
        nums.remove(n)          # [1, 2, 2, 3, 4, 4, 5] → [1, 2, 3, 4, 5]: tiše přeskakuje prvky
for k in cache:
    del cache[k]                # RuntimeError: dictionary changed size during iteration
nums = [n for n in nums if n % 2 != 0]          # ✅ nový list
for k in list(cache): ...                       # ✅ iteruj přes kopii klíčů
```

→ `examples/04-collections-pitfalls.py`

## 8. Shrnutí — pravidla do kapsy

| Past | Správně |
|---|---|
| `Any` na hranici, `cast` po `json.loads` | `object` + narrowing, `TypeIs`, Pydantic |
| `id: str` v protokolu + frozen dataclass | `@property def id(self) -> str` |
| `items: list[str] = []` v dataclass | `field(default_factory=list)` |
| `except:` / `except Exception: pass` | nejužší typ; na hranici log + `raise` |
| `raise X(…)` v `except` bez `from` | `raise X(…) from e` |
| `except NotFoundError` po zabalení do jiné chyby | `except` vidí jen vrchní typ → doménové chyby nebal |
| `xs = xs.sort()` | `sorted(xs)`, nebo `xs.sort()` bez přiřazení |
| `reverse=True` s tuple klíčem | `key=lambda u: (-u.score, u.name)` |
| `most_common(k)`, když záleží na pořadí shod | `sorted(c.items(), key=lambda kv: (-kv[1], kv[0]))[:k]` |
| dva průchody generátorem | `list(gen)`, nebo jeden průchod |
| `groupby` bez `sorted`; vrácený `defaultdict` | `defaultdict(list)` + `return dict(groups)` |
| mazání z listu / dictu při iteraci | nový list / `for k in list(d)` |

## Kontrolní otázky

1. Jaký je rozdíl mezi `Protocol` a `ABC`? U kterého se o chybějící metodě dozvíš
   kdy a od koho (mypy, vytvoření instance, volání)? Proč má protokol `HasId`
   deklarovat `id` jako `@property`, když ho má splnit frozen dataclass?
2. Napiš z hlavy Python obdobu Go `fmt.Errorf("load order: %w", err)` a
   `errors.As`. Čím se liší `__cause__` od `__context__`, co `except Exception`
   nechytí a proč `except NotFoundError` nezabere, když někdo `NotFoundError`
   zabalil do jiné výjimky?
3. Co vypíše `xs = [3, 1, 2]; xs = xs.sort(); print(xs)` a co
   `g = (n * n for n in range(3)); print(sum(g), sum(g))`? Napiš řazení `users`
   podle `score` sestupně a při shodě podle `name` vzestupně, bez změny vstupu.
