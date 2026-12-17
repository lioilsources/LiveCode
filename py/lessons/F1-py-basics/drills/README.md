# Drills F1 — Python syntaxe do prstů

> Nejsou na pochopení, ale na **psaní**. Každý `drill.py` je prázdný (jen zadání
> v komentáři), píše se z prázdné stránky a má test. Cíl: napsat třídu s dundery,
> comprehension, `match` a službu s injektovanou závislostí **bez přemýšlení nad
> syntaxí**, aby ti na live codingu zbyla hlava na problém, ne na to, kam patří
> dvojtečka a `self`.

## Jak drilovat

1. Otevři `drill.py` — je **prázdný**. Napiš řešení **bez koukání** do LESSON.md
   a bez kopírování z předchozího drillu.
2. Spusť test. Dokud v souboru nic není, pytest hlásí
   `ImportError: cannot import name …` — to je záměr, obdoba hlášky kompilátoru v Go.
3. Zelená → další drill.
4. Po všech šesti **smaž obsah a jeď znovu**. Cíl: každý do 3–5 minut, třetí kolo naslepo.

```bash
uv run pytest lessons/F1-py-basics/drills/01-class-dunder   # jeden drill
uv run pytest lessons/F1-py-basics/drills                   # všechny
uv run mypy lessons/F1-py-basics/drills/01-class-dunder     # typy (testy se nekontrolují)
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | class-dunder | `__init__`, `__repr__`, `__eq__` + `NotImplemented`, `__hash__`, `__add__` | struct: `==` a `%v` zadarmo, tady ručně |
| 02 | comprehensions | `[… for … if …]`, `{k: v for k, v in d.items()}`, `{… for …}` | `for` + `append` / `m[k] = v` |
| 03 | mutable-default | `x: list[str] \| None = None`, `if x is None`, kopie `[*xs, item]` | nemá obdobu: defaulty ani sdílené class atributy Go nezná |
| 04 | match-shape | `case Circle(r=r):`, `case {"type": "click", "x": int(x)}:`, `case _:` | type switch + `default` |
| 05 | none-defaults | `default if x is None else x`, `d.get(key)`, `*args` | `if p == nil { … }` u `*int` (Track D: `??` vs `\|\|`) |
| 06 | class-di | `class Clock(Protocol)`, `def __init__(self, clock: Clock)`, fake v testu | interface + `NewService(clock)` |

## 6 tvarů, které chceš mít v prstech

Přečti jednou, pak zavři a piš.

```python
# 1) Třída s dundery
class Money:
    def __init__(self, amount_cents: int, currency: str) -> None:
        self.amount_cents = amount_cents
        self.currency = currency

    def __repr__(self) -> str:
        return f"Money({self.amount_cents}, {self.currency!r})"

    def __eq__(self, other: object) -> bool:
        if not isinstance(other, Money):
            return NotImplemented
        return (self.amount_cents, self.currency) == (other.amount_cents, other.currency)

    def __hash__(self) -> int:
        return hash((self.amount_cents, self.currency))

# 2) Comprehensions
evens = [n * n for n in nums if n % 2 == 0]
present = {k: v for k, v in params.items() if v is not None}
domains = {e.split("@")[1].lower() for e in emails}

# 3) Žádný mutable default; vstup nemutuj
def add_tag(tag: str, tags: list[str] | None = None) -> list[str]:
    if tags is None:
        tags = []
    return [*tags, tag]

# 4) match = type switch
match shape:
    case Circle(r=r):
        return math.pi * r**2
    case Rect(w=w, h=h):
        return w * h
    case _:
        raise TypeError(f"unknown shape: {shape!r}")

# 5) Default jen za None
limit = 20 if limit is None else min(limit, 100)   # ne `limit or 20`

# 6) Služba s injektovanou závislostí
class Clock(Protocol):
    def now(self) -> datetime: ...

class SessionService:
    def __init__(self, clock: Clock, ttl: timedelta) -> None:
        self._clock = clock
        self._ttl = ttl
        self._expires_at: dict[str, datetime] = {}
```
