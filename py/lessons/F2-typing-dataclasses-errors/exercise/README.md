# Exercise F2 — generický in-memory repozitář + statistiky

**Časový limit: 30 minut.** Tohle je vrstva, kterou na FastAPI live codingu
napíšeš pod službu, když „databázi nepotřebujeme, stačí paměť". Je to Python verze
exercise D2 z Tracku D: místo `T extends { id: string }` máš bound na **`Protocol`**,
místo kopií na výstupu **frozen dataclass** (neměnnou entitu není proč kopírovat)
a místo `Partial<T>` patch přes `dataclasses.replace` u volajícího.

Typy jsou hotové (`HasId`, `Comparable`, `Page`, `Order`, `Status`,
`CustomerRevenue`), ty píšeš těla. Kostra se naimportuje a hází
`NotImplementedError("TODO")`.

## 1) `repository.py`

`class InMemoryRepository[T: HasId]`: uvnitř `dict[str, T]`, který drží pořadí vložení.

| Metoda | Chování |
|---|---|
| `add(entity) -> T` | uloží a vrátí entitu; id už existuje → `DuplicateIdError(id)`, původní zůstává |
| `find(id) -> T \| None` | `None`, když tam není |
| `get(id) -> T` | není → `NotFoundError(id)` |
| `update(entity) -> T` | nahradí entitu se stejným id (pozice v pořadí se nemění); není → `NotFoundError(id)`. **Není to upsert.** |
| `delete(id) -> bool` | `True`, když něco smazal |
| `find_by(pred) -> list[T]` | všechny entity, pro které `pred(entity)` platí, v pořadí vložení |
| `page(*, sort_key=None, reverse=False, offset=0, limit=20) -> Page[T]` | viz níž |

`page`:

- bez `sort_key` pořadí vložení (`reverse=True` ho otočí), jinak řazení jako
  `sorted(…, key=sort_key, reverse=reverse)`: stabilní, shody zůstávají v pořadí vložení;
- potom `offset` a `limit`; `total` je počet **před** stránkováním;
- záporný `offset` nebo `limit` → `ValueError`; `limit=0` je platný (prázdná stránka);
- uložené pořadí se řazením nemění a vrácený list není vnitřní stav repozitáře.

Chyby dědí z `RepositoryError`, nesou `.id` a mají zprávu:

| Třída | `str(e)` |
|---|---|
| `NotFoundError(id)` | `entity <id> not found` |
| `DuplicateIdError(id)` | `entity <id> already exists` |

⚠️ Entita může být **falsy** (v testu je prázdný košík s `__len__`). „Nenalezeno"
proto poznávej přes `is None` / `in`, ne přes `if not entity`.

## 2) `stats.py`

- `top_customers(orders, k) -> list[CustomerRevenue]`: sečti `total` objednávek se
  stavem `PAID` podle `customer_id` a vrať `k` nejlepších, seřazených podle
  `revenue` sestupně, při shodě podle `customer_id` vzestupně. Zákazník bez
  zaplacené objednávky ve výsledku není. `orders` je `Iterable`, klidně generátor:
  projdi ho **jednou**.
- `status_counts(orders) -> dict[Status, int]`: počet objednávek pro **každý**
  stav, i když je nula, v pořadí definice enumu.

## Co interviewer sleduje

- Bound `[T: HasId]` místo `Any`, a umíš říct, proč je `HasId.id` `@property`:
  frozen dataclass má pole jen pro čtení, protokol s `id: str` by chtěl i zápis.
- `is None` a `in` místo pravdivosti; `update`, který tiše nevkládá.
- `sorted` (nový list, stabilní) + slice, a ošetřený záporný index dřív, než ho
  slice vezme „od konce".
- Vlastní chyby s polem a kořenem hierarchie; volající chytá `RepositoryError`,
  ne `KeyError` z tvého dictu.
- Jeden průchod vstupem, `defaultdict(int)` / `Counter`, řazení podle
  `(-revenue, customer_id)`.
- Věta navíc: „Entity jsou frozen, takže repozitář nemusí nic kopírovat. Změna je
  `repo.update(replace(entity, price=…))`."

```bash
uv run pytest lessons/F2-typing-dataclasses-errors/exercise             # tvoje řešení
uv run bin/typecheck lessons/F2-typing-dataclasses-errors/exercise      # mypy --strict
uv run pytest lessons/F2-typing-dataclasses-errors/exercise/solution    # vzorové řešení
```
