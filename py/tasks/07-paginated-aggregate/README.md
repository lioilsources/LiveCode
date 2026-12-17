# Task 07 — Stránkované REST API + agregace (`httpx2`)

**Časový limit: 15 minut** · `httpx2.AsyncClient` · vzor: HackerRank „REST API" otázka, TS úloha 07

## Zadání

API vrací objednávky všech zákazníků stránkovaně:

```
GET /orders?page={page}
```

```json
{
  "page": 1, "per_page": 3, "total": 11, "total_pages": 4,
  "data": [ { "id": 1, "customer": "Acme Corp", "amount": "10.10", "status": "paid" } ]
}
```

```python
def to_cents(amount: str) -> int

async def total_by_customer(
    client: httpx2.AsyncClient,          # base_url už má nastavenou
    *,
    timeout_seconds: float = 5.0,
) -> dict[str, int]                      # zákazník → součet v centech
```

- Projdi **všechny** stránky (`page=1` … `total_pages`), popořadě, každou jednou.
- Sečti `amount` objednávek se `status == "paid"` **po zákaznících**. Zákazník
  bez zaplacené objednávky ve výsledku není.
- Výsledek v **centech** jako `int`. `amount` je string: `"10.10"`, `"5"`, `"1.5"`,
  `"-2.05"`. **Žádný float.** Nevalidní částka (`"abc"`, `"1.234"`, `""`) → `ValueError`.
- `total_pages: 0` → `{}` po **jednom** requestu.
- Non-2xx odpověď → `httpx2.HTTPStatusError`, ne částečný součet. Další
  stránky se už nestahují. Síťová chyba projde volajícímu beze změny.
- Každý request nese `timeout_seconds`.

Modely `Order` a `OrdersPage` jsou v kostře připravené.

```bash
uv run pytest tasks/07-paginated-aggregate
uv run pytest tasks/07-paginated-aggregate/solution
```

## Co interviewer sleduje

- **Klient na 4xx/5xx nehází**, stejně jako `fetch` a Go `http.Client`. Bez
  `response.raise_for_status()` ti 500 spadne až na chybějícím klíči v těle, nebo
  vrátíš tichý částečný součet. Nejčastější chyba.
- Peníze ne jako float: `int(float("19.99") * 100) == 1998`. Centy v `int`
  (v Pythonu libovolně velký, nepřeteče) nebo `Decimal`.
- 🧨 `Decimal("abc")` hází `decimal.InvalidOperation`, a to **není** `ValueError`.
  `Decimal` navíc vezme `"1e3"`, `"NaN"` i `"1_000"` a `int(Decimal("123.4"))`
  tiše usekne.
- Ukončení smyčky při `total_pages: 0`. Python nemá `do … while`:
  `while True:` + `if page >= total_pages: break`. S `==` máš nekonečnou smyčku.
- Timeout na každém requestu. `httpx2` má default 5 s, ale `requests` a Go
  `http.Client{}` nemají žádný, tak ho řekni nahlas a napiš explicitně.
  Deadline na celou operaci je jiná věc: `async with asyncio.timeout(30):`
  (≈ `context.WithTimeout`).
- `params={"page": page}` místo lepení URL f-stringem (escapování).
- Data zvenku validuješ na hranici (`OrdersPage.model_validate(response.json())`),
  ne `body["data"][0]["amount"]` s nadějí.
- Klienta dostáváš zvenku: jeden `AsyncClient` na aplikaci (connection pool
  ≈ sdílený `http.Client`), v testu `MockTransport` místo sítě (≈ `httptest.Server`).
- Bonus: po první stránce znáš `total_pages` → zbytek souběžně, ale
  s limitem (úloha 02), ne `gather` na 1000 stránek.

> Věta na pohovor: **„Stránkuju do `total_pages`, na každé odpovědi volám `raise_for_status`, každý request má timeout a peníze sčítám v centech jako int."**

<details>
<summary>Hint 1 — kostra smyčky</summary>

```python
totals: defaultdict[str, int] = defaultdict(int)
page = 1
while True:
    response = await client.get("/orders", params={"page": page}, timeout=timeout_seconds)
    response.raise_for_status()
    body = OrdersPage.model_validate(response.json())
    # …
    if page >= body.total_pages:
        break
    page += 1
return dict(totals)
```
</details>

<details>
<summary>Hint 2 — to_cents bez floatu</summary>

Regex `(-?)([0-9]+)(?:\.([0-9]{1,2}))?` přes `re.fullmatch`, pak
`int(whole) * 100 + int(frac.ljust(2, "0"))` a znaménko **až nakonec**:
`int("-2") * 100 + 5` je `-195` a `int("-0")` znaménko zahodí úplně.

Nebo `Decimal(amount) * 100`: ohlídej `InvalidOperation` a to, že výsledek je
celé číslo (`cents == cents.to_integral_value()`).
</details>
