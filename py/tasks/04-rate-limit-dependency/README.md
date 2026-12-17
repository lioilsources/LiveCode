# Task 04 — Rate limit dependency (token bucket)

**Časový limit: 20 minut** · FastAPI · vzor: dependency se stavem + injektované hodiny

Obdoba Nest guardu z TS tasku 04. FastAPI guardy nemá — „smí request dál?"
rozhoduje **dependency**, která buď doběhne, nebo vyhodí `HTTPException`.

## Zadání

Doplň `RateLimiter.__call__` (`ratelimit.py`). Aplikace (`main.py`), `Clock`
(`clock.py`) a `RateLimitOptions` jsou připravené: `create_app(options)` vytvoří
jednu instanci `RateLimiter` a pověsí ji jako dependency na router s `/ping`.

```python
class RateLimiter:
    def __init__(self, options: RateLimitOptions) -> None: ...

    async def __call__(self) -> None: ...   # parametry (= závislosti) doplníš ty
```

- Klíč klienta je hlavička `X-API-Key`. Chybí → **401**. (Ne adresa klienta: za
  proxy nebo NATem má půlka světa stejnou.)
- Každý klíč má vlastní **token bucket**: `capacity` tokenů (burst), doplňuje
  se rychlostí `refill_per_sec` (spojitě — klidně půl tokenu), nikdy nad `capacity`.
  Nový klíč začíná s plným kbelíkem.
- Request spotřebuje 1 token. Když není celý token → **429** a hlavička
  `Retry-After` = za kolik **celých sekund (zaokrouhleno nahoru)** bude 1 token.
- Odmítnutý request token nespotřebuje.
- Čas ber **jen** z dependency `get_clock` (test ji přepíše přes
  `app.dependency_overrides`). `Clock.now()` vrací sekundy jako `float`.
- Kbelíky patří instanci `RateLimiter`, ne modulu: dvě aplikace se neovlivňují.

```bash
uv run pytest tasks/04-rate-limit-dependency            # tvoje řešení
uv run pytest tasks/04-rate-limit-dependency/solution   # referenční
```

## Co interviewer sleduje

- Víš, kde v pipeline dependency je (po middleware, před handlerem) a že
  `dependencies=[Depends(...)]` na routeru platí pro všechny jeho routes
  (≈ `@UseGuards` na controlleru).
- Dependency nemusí být funkce: instance s `__call__` nese konfiguraci i stav
  (≈ injectable guard jako singleton).
- Líný refill (dopočet z času) místo timeru na každý klíč.
- Testovatelnost: čas jako dependency. `dependency_overrides[get_clock]` je
  obdoba `overrideProvider(Clock)` — klíčem je funkce, ne typ.
- `time.monotonic()`, ne `time.time()` (v Go to `time.Since` řeší za tebe).
- `async def` vs `def` dependency: `async def` běží na event loopu a bez `await`
  uprostřed je úprava kbelíku atomická. `def` běží v threadpoolu → zámek.
- Produkce: `uvicorn --workers 4` jsou čtyři procesy = čtyři nezávislé mapy,
  o víc instancích nemluvě → Redis (`INCR` + `EXPIRE` nebo Lua skript pro
  atomicitu), úklid neaktivních klíčů, `slowapi` jako hotové řešení.
  Fixed window vs sliding window vs token bucket.

<details>
<summary>Hint 1 — signatura</summary>

```python
async def __call__(
    self,
    clock: Annotated[Clock, Depends(get_clock)],
    x_api_key: Annotated[str | None, Header()] = None,
) -> None:
```

`Header()` si z názvu `x_api_key` udělá hlavičku `x-api-key`. Default `None` je
nutný: bez něj by chybějící hlavička skončila jako 422 z validace, ne tvoje 401.
</details>

<details>
<summary>Hint 2 — výpočet</summary>

```
tokens = min(capacity, tokens + (now - updated_at) * refill_per_sec)
retry_after = ceil((1 - tokens) / refill_per_sec)
```

Kbelík je malý `@dataclass` (`tokens`, `updated_at`) ve slovníku podle klíče.
</details>

<details>
<summary>Hint 3 — 429 s hlavičkou</summary>

```python
raise HTTPException(
    status.HTTP_429_TOO_MANY_REQUESTS,
    "Too Many Requests",
    headers={"Retry-After": str(retry_after)},
)
```

Hodnota hlavičky musí být `str`. Hlavičku na **úspěšnou** odpověď
(`X-RateLimit-Remaining`) přidáš přes parametr `response: Response`.
</details>
