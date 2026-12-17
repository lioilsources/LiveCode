# Task 08 — Orders + Inventory (atomická rezervace, doménové chyby)

**Časový limit: 35 minut** · FastAPI + asyncio · vzor: service se závislostí, doménové chyby → exception handler, unit + API testy

Druhé nejpravděpodobnější zadání: „objednávka, která sahá na sklad". Testuje,
jestli oddělíš doménu od HTTP, jestli myslíš na atomicitu a jestli umíš
napsat unit test s fake závislostí.

Proti TS verzi je sklad **`async` port** (v produkci databáze nebo jiná služba).
Tím se mění řešení: „nejdřív všechno zkontroluj, pak odečti" přestává být
atomické, protože mezi kontrolou a zápisem je `await`. Atomická je jen jedna
`reserve`, celek držíš **kompenzací**.

## Zadání

Připraveno (neměň): doménové chyby v `errors.py`; `inventory.py` s portem
`InventoryPort` (`price_cents(sku)`, `reserve(sku, qty)`, `release(sku, qty)`)
a implementací `InMemoryInventory`; v `service.py` dataclassy `OrderItem`,
`Order` a konstruktor; v `schemas.py` výstupní `OrderOut`; v `main.py`
`create_app(service)` a `get_service`.

Napiš:

1. **`schemas.py`** — vstup `{"items": [{"sku": "A", "qty": 3}]}`: `items`
   neprázdný seznam, `sku` neprázdný string, `qty` celé číslo ≥ 1 **striktně**
   (`"2"` ani `true` neprojde), neznámá pole → 422.
2. **`OrdersService`**

   ```python
   async def place_order(self, items: Sequence[OrderItem]) -> Order
   def get_order(self, order_id: str) -> Order
   async def cancel_order(self, order_id: str) -> Order
   ```

   - `place_order` nejdřív validuje: žádné položky, `qty < 1` nebo stejné SKU
     dvakrát → `InvalidOrder`, na sklad se nesáhne.
   - **Všechno, nebo nic**: když kterákoli rezervace selže, už hotové rezervace
     se vrátí (`release`) a chyba letí dál beze změny. Platí pro `OutOfStock`,
     `UnknownSku` i pro spadlé spojení.
   - `total_cents` = Σ cena × `qty`, cena z `inventory.price_cents`. `id`
     z `new_id()`, `created_at` z `clock()`, status `reserved`.
   - `get_order` → `OrderNotFound`.
   - `cancel_order` vrátí zásoby, status `cancelled`. **Idempotentní**: druhé
     zrušení vrátí zrušenou objednávku a na sklad nic nepřičte. Ani když obě
     zrušení běží souběžně.
3. **Path operations** — `POST /orders` (**201**), `GET /orders/{order_id}`,
   `POST /orders/{order_id}/cancel` (**200**). Všechny vrací `OrderOut`.
4. **Exception handler** — jeden tvar pro všechny doménové chyby:

   ```json
   { "error": { "code": "out_of_stock", "message": "not enough 'B': requested 6, available 5" } }
   ```

   | Chyba | Status |
   |---|---|
   | `OrderNotFound` | 404 |
   | `OutOfStock` | 409 |
   | `InvalidOrder`, `UnknownSku` | 422 |

   `code` je `exc.code`, `message` je `str(exc)`. Validační 422 od FastAPI,
   neznámá routa a nedoménové výjimky (→ 500) zůstávají, jak jsou.

```bash
uv run pytest tasks/08-orders-service        # unit + API
uv run pytest tasks/08-orders-service/solution
```

## Co interviewer sleduje

- Service nehází `HTTPException`. Doménové chyby a jejich mapování na jednom
  místě (service je znovupoužitelná z fronty nebo CLI). Umíš obhájit i opak (jednodušší).
- Atomicita přes `await`: každý `await` je místo, kde běží jiný request. Proto
  atomická `reserve` na jedno SKU + kompenzace (saga v malém). **Co s DB**:
  transakce, `SELECT … FOR UPDATE`, nebo `UPDATE … WHERE qty >= $1` + affected rows.
- Rollback při **jakékoli** chybě (`except BaseException: … raise`), ne jen při
  `OutOfStock`. A vrací se jen to, co se opravdu zarezervovalo.
- 🧨 Race v jednom vlákně: kontrola stavu → `await release` → přepnutí stavu
  pustí druhé zrušení dovnitř. Stav přepni **před** prvním `await` (nebo `asyncio.Lock`).
- Dvě vrstvy validace. Pydantic hlídá tvar a typy, service doménová pravidla.
  Dataclass nevaliduje nic, takže service nemůže spoléhat na HTTP vrstvu.
- ⚠️ Pydantic je defaultně „lax": z `"2"` udělá `2`, z `true` udělá `1`. Proto
  `Field(ge=1, strict=True)`. Neznámá pole tiše zahodí, proto `extra="forbid"`.
- Vnořené modely se validují samy. V Nestu jsi potřeboval `@ValidateNested` + `@Type`.
- `status_code=201` na vytvoření: FastAPI dává 200 všemu, Nest dával POSTu 201.
  U `cancel` tedy nepíšeš nic.
- Handler registrovaný na `DomainError` chytí i podtřídy. Ne na `Exception`:
  bug má zůstat 500, ne 4xx s hezkou hláškou.
- Unit test s ručně psaným fake: `Protocol` je strukturální, fake nic nedědí
  a žádnou mock knihovnu nepotřebuješ. Ověřuješ **koncový stav skladu**, ne seznam volání.
- `create_app(service)` = ruční DI jako v Go `main()`. Čas a id jdou dovnitř
  jako funkce, test je má pevné.
- Cena z katalogu, nikdy z requestu. Peníze v centech jako `int`.
- Produkce: rezervace s expirací, outbox event `OrderPlaced`, saga při platbě.
  A co když `release` při rušení spadne v půlce (retry, outbox).

> Věta na pohovor: **„Service hází doménové chyby a o HTTP neví; rezervuju řádek po řádku, při chybě vrátím, co už jsem vzal, a status kódy přiřadím v jednom exception handleru."**

<details>
<summary>Hint 1 — place_order</summary>

```python
reserved: list[OrderItem] = []
total_cents = 0
try:
    for item in items:
        price = await self._inventory.price_cents(item.sku)
        await self._inventory.reserve(item.sku, item.qty)
        reserved.append(item)  # až po úspěchu
        total_cents += price * item.qty
except BaseException:
    for item in reversed(reserved):
        await self._inventory.release(item.sku, item.qty)
    raise
```
</details>

<details>
<summary>Hint 2 — cancel_order</summary>

```python
order = self.get_order(order_id)
if order.status == "cancelled":
    return order
cancelled = dataclasses.replace(order, status="cancelled")  # Order je frozen
self._orders[order_id] = cancelled  # dřív než první await
```

Až potom `await self._inventory.release(...)` pro každou položku.
</details>

<details>
<summary>Hint 3 — handler a path operations</summary>

```python
@app.exception_handler(DomainError)
async def domain_error(request: Request, exc: DomainError) -> JSONResponse:
    return JSONResponse(
        status_code=status_for(exc),
        content={"error": {"code": exc.code, "message": str(exc)}},
    )
```

`status_for` je `match exc:` s `case OrderNotFound(): return 404` atd.
Dekorátor, ne `app.add_exception_handler(DomainError, fn)`: ten podle mypy chce
handler s parametrem typu `Exception`.

V path operation převeď vstup na doménu a výstup zpátky:
`[OrderItem(i.sku, i.qty) for i in body.items]` a `OrderOut.model_validate(order)`.
</details>
