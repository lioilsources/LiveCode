# Exercise G2 — generický in-memory repozitář + statistiky

**Časový limit: 30 minut.** Tohle je vrstva, kterou na ASP.NET live codingu
napíšeš pod službu, když „databázi nepotřebujeme, stačí paměť". Je to C# verze
exercise F2 (Python) a D2 (TS): místo `Protocol` máš constraint
**`where T : class, IHasId`**, místo frozen dataclass **record** (neměnnou entitu
není proč kopírovat) a změnu dělá volající přes `with`.

Typy jsou hotové (`IHasId`, `RepositoryException`, `Page<T>`, `Order`, `Status`,
`CustomerRevenue`), ty píšeš těla. Kostra se zkompiluje a hází
`NotImplementedException("TODO")`.

## 1) `Repository.cs`

`InMemoryRepository<T> where T : class, IHasId`. Pořadí vložení se drží **i po
smazání**: smažeš `p1`, přidáš `p4` → pořadí `p2, p3, p4`.

| Metoda | Chování |
|---|---|
| `Add(entity) → T` | uloží a vrátí entitu; Id už existuje → `DuplicateIdException(id)`, původní zůstává |
| `Find(id) → T?` | `null`, když tam není |
| `Get(id) → T` | není → `NotFoundException(id)` |
| `Update(entity) → T` | nahradí entitu se stejným Id (pozice v pořadí se nemění); není → `NotFoundException(id)`. **Není to upsert.** |
| `Delete(id) → bool` | `true`, když něco smazal |
| `FindBy(predicate) → List<T>` | všechny entity, pro které predikát platí, v pořadí vložení |
| `GetPage(descending, offset, limit)` | bez řazení: pořadí vložení (`descending` ho otočí) |
| `GetPage(sortKey, descending, offset, limit)` | seřazeno podle klíče, viz níž |

`GetPage`:

- řazení podle klíče je **stabilní** i sestupně: shody zůstávají v pořadí vložení;
- potom `offset` a `limit` (výchozí `0` a `20`); `Total` je počet **před** stránkováním;
- záporný `offset` nebo `limit` → `ArgumentOutOfRangeException`; `limit: 0` je platný (prázdná stránka);
- uložené pořadí se řazením nemění a `Items` je **hotový seznam**: pozdější `Add` /
  `Delete` ho nezmění. Stejně `FindBy` vrací nový `List<T>`, ne vnitřní stav.

Chyby dědí z `RepositoryException`, nesou `Id` a mají zprávu:

| Třída | `Message` |
|---|---|
| `NotFoundException(id)` | `entity <id> not found` |
| `DuplicateIdException(id)` | `entity <id> already exists` |

⚠️ `Dictionary<TKey, TValue>` pořadí **nezaručuje**: po `Remove` + `Add` obsadí nový
prvek uvolněný slot a vypíše se na místě smazaného. Vyber kolekci, která pořadí drží.

## 2) `Stats.cs`

- `TopCustomers(orders, k) → List<CustomerRevenue>`: sečti `Total` objednávek se
  stavem `Paid` podle `CustomerId` a vrať `k` nejlepších, seřazených podle
  `Revenue` sestupně, při shodě podle `CustomerId` vzestupně (ordinálně).
  Zákazník bez zaplacené objednávky ve výsledku není. `orders` může být stream:
  projdi ho **jednou**. `k < 0` → `ArgumentOutOfRangeException`.
- `StatusCounts(orders) → Dictionary<Status, int>`: počet objednávek pro **každý**
  stav, i když je nula, klíče v pořadí definice enumu. Objednávka s nedefinovaným
  stavem (`(Status)42` z databáze) → `ArgumentOutOfRangeException`. Taky jeden průchod.

## Co interviewer sleduje

- Constraint `where T : class, IHasId` místo `object` a castů; `T?` z `Find` dává
  smysl právě díky `class`.
- `TryAdd` / `TryGetValue` místo indexeru: `_items[id] = x` je upsert a `_items[id]`
  na chybějícím klíči hodí `KeyNotFoundException`, která nemá utéct ven.
- Vlastní výjimky s polem a jedním kořenem; volající chytá `RepositoryException`.
- Stabilní `OrderBy` / `OrderByDescending` (ne `OrderBy().Reverse()`), validace
  `offset` / `limit` dřív, než je `Skip` / `Take` tiše spolknou, a `ToList()` na konci,
  aby `Page` nebyl líný dotaz nad vnitřním stavem.
- Jeden průchod vstupem: `GroupBy` → `Select` → `OrderByDescending` → `ThenBy` → `Take` → `ToList`.
- `Enum.GetValues<Status>()` pro všechny stavy a `Enum.IsDefined` proti „libovolnému intu".
- Věta navíc: „Entity jsou recordy, takže repozitář nic nekopíruje. Změna je
  `repo.Update(product with { Price = 390 })`."

```bash
dotnet test lessons/G2-types-generics-errors/exercise             # tvoje řešení
dotnet test lessons/G2-types-generics-errors/exercise/solution    # vzorové řešení
```
