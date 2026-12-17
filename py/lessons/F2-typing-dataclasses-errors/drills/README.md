# Drills F2 — typy, dataclass, chyby a kolekce do prstů

> Stejná metodika jako F1: prázdný `drill.py`, zadání v komentáři, test. Piš
> **bez koukání**, pak smaž a znovu. Tyhle tvary napíšeš na každém live codingu:
> `def f[T](…)`, `class X(Protocol)`, `@dataclass(frozen=True)`,
> `raise X(…) from e`, `try / yield / finally`, `Counter` + `sorted` s tuple klíčem.

## Jak drilovat

1. Otevři `drill.py` (prázdný) a napiš řešení z hlavy.
2. Spusť test. Dokud v souboru nic není, pytest hlásí
   `ImportError: cannot import name …`. To je záměr, obdoba hlášky kompilátoru v Go.
3. Zelená → pusť na drill ještě `mypy`. Testy typy nekontrolují; mypy ano.
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 3–5 minut, třetí kolo naslepo.

```bash
uv run pytest lessons/F2-typing-dataclasses-errors/drills/01-generic-fn   # jeden drill
uv run pytest lessons/F2-typing-dataclasses-errors/drills                 # všechny
uv run mypy lessons/F2-typing-dataclasses-errors/drills/01-generic-fn     # typy
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | generic-fn | `def first[T](…)`, bound `[K: Hashable]`, `Iterable[T]`, `Callable[[T], K]`, `setdefault` | `func First[T any]`, `[K comparable]` |
| 02 | protocol | `class HasId(Protocol)` s `@property`, bound `[T: HasId]`, `@runtime_checkable` + `isinstance` | implicitní interface, `c, ok := x.(io.Closer)` |
| 03 | dataclass-dto | `@dataclass(frozen=True)`, `field(default_factory=…)`, `__post_init__`, `replace` | struct + `NewX()` s validací, kopie hodnotou |
| 04 | custom-error | `class X(Exception)` + `super().__init__(msg)`, `raise … from e`, `__cause__` | `fmt.Errorf("…: %w", err)`, `errors.As` |
| 05 | context-manager | `@contextmanager`, `try: yield / except BaseException: …; raise / else / finally` | `defer tx.Rollback()` + `tx.Commit()` |
| 06 | collections | `Counter`, `sorted(…, key=lambda kv: (-kv[1], kv[0]))`, `defaultdict(list)` → `dict(…)` | `map[string]int` + `sort.Slice`, `m[k] = append(m[k], v)` |

## 6 tvarů, které chceš mít v prstech

Přečti jednou, pak zavři a piš.

```python
# 1) Generická funkce s boundem
def group_by[T, K: Hashable](items: Iterable[T], key: Callable[[T], K]) -> dict[K, list[T]]:
    out: dict[K, list[T]] = {}
    for item in items:
        out.setdefault(key(item), []).append(item)
    return out

# 2) Protocol (i jako bound) + kontrola za běhu
class HasId(Protocol):
    @property
    def id(self) -> str: ...

def index_by_id[T: HasId](items: Iterable[T]) -> dict[str, T]:
    return {item.id: item for item in items}

@runtime_checkable
class Closer(Protocol):
    def close(self) -> None: ...

if isinstance(resource, Closer):
    resource.close()

# 3) Frozen dataclass s validací
@dataclass(frozen=True)
class Product:
    sku: str
    price_cents: int
    tags: tuple[str, ...] = ()
    id: str = field(default_factory=lambda: uuid4().hex)

    def __post_init__(self) -> None:
        if self.price_cents < 0:
            raise ValueError("price_cents must be >= 0")

cheaper = replace(product, price_cents=19900)

# 4) Vlastní chyba + zabalení příčiny
class ConfigError(AppError):
    def __init__(self, key: str, reason: str) -> None:
        super().__init__(f"config {key}: {reason}")
        self.key = key
        self.reason = reason

try:
    port = int(env[key])
except KeyError as e:
    raise ConfigError(key, "missing") from e
except ValueError as e:
    raise ConfigError(key, "not an integer") from e

# 5) Context manager: commit / rollback / close
@contextmanager
def transaction(conn: Connection) -> Iterator[Connection]:
    conn.begin()
    try:
        yield conn
    except BaseException:
        conn.rollback()
        raise
    else:
        conn.commit()
    finally:
        conn.close()

# 6) Frekvence + top-K, řazení podle dvou klíčů, grouping
top = sorted(Counter(words).items(), key=lambda kv: (-kv[1], kv[0]))[:k]
ranked = sorted(scores, key=lambda s: (-s[1], s[0]))        # nový list, vstup beze změny
groups: defaultdict[str, list[str]] = defaultdict(list)
for order_id, status in orders:
    groups[status].append(order_id)
return dict(groups)
```
