# Task 05 — Idempotency-Key pro `POST /payments`

**Časový limit: 25 minut** · FastAPI · vzor: dependency na hlavičku + store, handler řídí stavy · protějšek TS úlohy 05

Klient pošle platbu, spojení spadne dřív, než dostane odpověď, a pošle ji
znovu. Bez idempotence zaplatí dvakrát. Řešení à la Stripe: klient posílá
hlavičku `Idempotency-Key`, server si první odpověď zapamatuje a opakování
ji jen přehraje.

## Kam s tím ve FastAPI

V Nestu to byl interceptor: obalí handler **před i po** a má v ruce jeho
výsledek. FastAPI interceptor nemá, tak kam?

| Kandidát | Proč ne / proč ano |
|---|---|
| middleware | ❌ běží před routingem a validací: tělo by četl syrové ze streamu a odpověď chytal po kouskách, jen aby ji uložil |
| dependency | ✅ na hlavičku (chybí → 400). ❌ na zbytek: request odmítnout umí, ale odpověď handleru nahradit neumí |
| **handler + `IdempotencyStore`** | ✅ má zvalidované tělo, volá bránu a rozhoduje, co vrátí |

Proto: `require_idempotency_key` jako dependency, stavový automat v handleru,
data v `IdempotencyStore`. Až to budou chtít tři endpointy, vytáhneš automat do
funkce `run_idempotent(store, key, fp, execute)` nebo do vlastní `APIRoute`
třídy. To je nejbližší obdoba interceptoru.

## Zadání

Doplň v `main.py`:

```python
def require_idempotency_key(...) -> str          # dependency: hlavička Idempotency-Key

async def create_payment(body, key, store, gateway) -> Payment | JSONResponse
```

Připraveno (neměň): `payments.py` (`PaymentIn`, `Payment`, port `PaymentGateway`,
`PaymentDeclined`), `idempotency.py` (`IdempotencyStore` s `get` / `set` /
`delete`, záznamy `InProgress` a `Done`, `fingerprint(body)`), v `main.py`
`create_app(gateway)`, `get_store`, `get_gateway` a handler `PaymentDeclined` → 402.

| Situace | Výsledek |
|---|---|
| chybí nebo je prázdná `Idempotency-Key` | **400**, brána se nezavolá |
| nový klíč | `gateway.charge(body)` proběhne, uloží se status + tělo, **201** |
| stejný klíč + stejné tělo, hotovo | **stejná odpověď** (201, stejné `id`), hlavička `Idempotent-Replayed: true`, brána **ne** |
| stejný klíč + stejné tělo, první request ještě běží | **409** hned, nečeká se |
| stejný klíč + **jiné** tělo | **422** |
| platba selhala (`PaymentDeclined` → 402) | nic se neukládá, klíč jde použít znovu |
| request někdo zrušil uprostřed platby (timeout, shutdown) | klíč se uvolní |

„Stejné tělo" = stejný `fingerprint(body)`. Počítá se ze zvalidovaného modelu,
takže na pořadí klíčů v JSONu nezáleží. Stav žije v instanci aplikace
(`app.state`), dvě `create_app()` o sobě nevědí.

```bash
uv run pytest tasks/05-idempotency-key
uv run pytest tasks/05-idempotency-key/solution
```

Testy jedou dvojím způsobem: `TestClient` posílá requesty jeden po druhém,
souběh testuje `httpx2.AsyncClient` nad `ASGITransport` (aplikace běží přímo
v event loopu testu) a fake brána drží první platbu otevřenou přes `asyncio.Event`.

## Co interviewer sleduje

- Proč handler a ne middleware (tabulka výš). A že víš, kde co v pipeline běží:
  nevalidní tělo vrátí 422 **dřív**, než se handler spustí, takže klíč nespálí.
- 🧨 Povinný `Header()` vrátí při chybějící hlavičce **422**, ne 400. Chceš-li
  vlastní kód, hlavička musí být volitelná (`str | None = None`) a 400 vyhodíš sám.
- Replay = `return JSONResponse(...)` přímo z handleru: obejde `response_model`,
  nic se nepřepočítává.
- Stav `InProgress` + race: `store.get` a `store.set` bez `await` mezi nimi jsou
  v `async def` atomické. S Redisem nebo víc instancemi potřebuješ `SET key NX PX`,
  v SQL `UNIQUE(key)` + `INSERT … ON CONFLICT DO NOTHING`.
- ⚠️ Stejný handler jako `def` (bez `async`) běží v threadpoolu. Tam už to
  atomické není a chce to `threading.Lock`.
- 🧨 `CancelledError` není `Exception`. Úklid v `except Exception:` se při zrušení
  requestu nespustí a klíč zůstane navěky „in progress". Patří tam
  `except BaseException:` + holé `raise`.
- 409, nebo počkat a přehrát? Tady 409 (jako Stripe): jednoduché, klient to
  zkusí znovu. Čekání = `Future` na klíč, tedy singleflight z úlohy 06.
- Co se ukládá: status + tělo (v produkci i vybrané hlavičky), TTL (24 h),
  scope klíče per zákazník + endpoint. A hash těla, ne tělo samo.
- Proč se chyby necachují (nebo které ano: deterministické 4xx by šlo, 5xx nikdy).
- Stav v `app.state` a `create_app()` místo globálu modulu: každý test má čistou
  aplikaci, žádné `dict.clear()` mezi testy.
- Vztah k at-least-once doručování a dedup na straně consumeru (stejný princip).

> Věta na pohovor: **„První request si klíč atomicky zamkne jako in-progress, po úspěchu uložím status a tělo, opakování se stejným tělem přehraju, s jiným vrátím 422 a neúspěch necachuju."**

<details>
<summary>Hint 1 — dependency na hlavičku</summary>

```python
def require_idempotency_key(
    idempotency_key: Annotated[str | None, Header()] = None,
) -> str:
    if not idempotency_key:
        raise HTTPException(status_code=400, detail="Idempotency-Key header is required")
    return idempotency_key
```

`Header()` si z `idempotency_key` udělá `Idempotency-Key` sám.
</details>

<details>
<summary>Hint 2 — pořadí kontrol</summary>

```python
fp = fingerprint(body)
existing = store.get(key)
if existing is not None:
    if existing.fingerprint != fp:
        raise HTTPException(status_code=422, detail="…")
    if isinstance(existing, InProgress):
        raise HTTPException(status_code=409, detail="…")
    return JSONResponse(
        content=existing.body,
        status_code=existing.status_code,
        headers={"Idempotent-Replayed": "true"},
    )
store.set(key, InProgress(fp))  # žádný await mezi get a set
```

Po `isinstance(existing, InProgress)` už type checker ví, že zbývá `Done`.
</details>

<details>
<summary>Hint 3 — úspěch, neúspěch, zrušení</summary>

```python
try:
    payment = await gateway.charge(body)
except BaseException:
    store.delete(key)
    raise
store.set(key, Done(fp, 201, payment.model_dump(mode="json")))
return payment
```

`PaymentDeclined` nechytáš: probublá a na 402 ji přeloží exception handler
v `create_app`.
</details>
