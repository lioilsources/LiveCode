# Task 08 — Orders + Inventory (rezervace s kompenzací, doménové chyby)

**Časový limit: 35 minut** · ASP.NET Core + async · vzor: service se závislostí, doménové výjimky → `IExceptionHandler`, unit + API testy

Druhé nejpravděpodobnější zadání: „objednávka, která sahá na sklad". Testuje,
jestli oddělíš doménu od HTTP, jestli myslíš na atomicitu a souběh a jestli
umíš napsat unit test s ručně psaným fake.

Sklad je **async port** (v produkci databáze nebo jiná služba). „Nejdřív všechno
zkontroluj, pak odečti" proto atomické není — mezi kontrolou a zápisem je `await`
a na víc vláknech běží další requesty. Atomická je jen jedna `ReserveAsync`,
celek držíš **kompenzací**.

## Zadání

Připraveno (neměň): doménové výjimky v `Errors.cs` (`DomainException` s `Code`);
`Inventory.cs` s portem `IInventory` (`PriceCentsAsync`, `ReserveAsync`,
`ReleaseAsync`) a `InMemoryInventory`; v `Orders.cs` recordy `OrderItem`, `Order`,
enum `OrderStatus` a konstruktor `OrdersService(IInventory, TimeProvider)`;
v `App.cs` registrace služeb.

Napiš:

1. **`Contracts.cs`** — vstup `{"items": [{"sku": "A", "qty": 3}]}`: `Items`
   povinné a neprázdné, `Sku` povinné, `Qty` celé číslo ≥ 1 **striktně**
   (`"2"`, `true` ani `1.5` neprojde). Chyby → 400 ProblemDetails (`errors["Items[0].Qty"]`).
2. **`OrdersService`**

   ```csharp
   Task<Order> PlaceOrderAsync(IReadOnlyList<OrderItem> items, CancellationToken ct = default)
   Order GetOrder(Guid id)
   Task<Order> CancelOrderAsync(Guid id, CancellationToken ct = default)
   ```

   - `PlaceOrderAsync` nejdřív validuje: žádné položky, `Qty < 1`, prázdné SKU nebo
     stejné SKU dvakrát → `InvalidOrderException`, na sklad se nesáhne.
   - **Všechno, nebo nic**: když kterákoli rezervace selže, už hotové rezervace
     se vrátí (`ReleaseAsync`) a výjimka letí dál **beze změny**. Platí pro
     `OutOfStockException`, `UnknownSkuException`, spadlé spojení **i zrušení
     `ct`** uprostřed objednávky.
   - `TotalCents` = Σ cena × `Qty`, cena z `PriceCentsAsync`. `Id` nový `Guid`,
     `CreatedAt` z `TimeProvider`, status `Reserved`. Objednávka si drží vlastní
     kopii položek. Pořadí rezervací je na tobě.
   - `GetOrder` → `OrderNotFoundException`.
   - `CancelOrderAsync` vrátí zásoby, status `Cancelled`. **Idempotentní**: druhé
     zrušení vrátí zrušenou objednávku a na sklad nic nepřičte. Ani když obě
     zrušení běží souběžně.
3. **Endpointy** — `POST /orders` (**201** + `Location`), `GET /orders/{id}`,
   `POST /orders/{id}/cancel` (**200**). Všechny vrací `Order` jako JSON se
   `status: "reserved"` / `"cancelled"` (string, ne číslo).
4. **`IExceptionHandler`** — jeden tvar pro všechny doménové chyby:

   ```json
   { "error": { "code": "out_of_stock", "message": "not enough 'B': requested 6, available 5" } }
   ```

   | Výjimka | Status |
   |---|---|
   | `OrderNotFoundException` | 404 |
   | `OutOfStockException` | 409 |
   | `InvalidOrderException`, `UnknownSkuException` | 422 |

   `code` je `exception.Code`, `message` je `exception.Message`. Validační 400,
   neznámá routa (404) a nedoménové výjimky (→ 500 ProblemDetails) zůstávají, jak jsou.

```bash
dotnet test tasks/08-orders-service        # unit (OrdersServiceTests) + API (OrdersApiTests)
dotnet test tasks/08-orders-service/solution
dotnet test tasks/08-orders-service -- --filter "FullyQualifiedName~OrdersServiceTests"   # jen service
```

## Co interviewer sleduje

- Service nehází HTTP výsledky ani nezná status kódy. Doménové výjimky a jejich
  mapování na jednom místě (`IExceptionHandler` + `app.UseExceptionHandler()`;
  ≈ Nest exception filter, FastAPI `exception_handler`). Service je znovupoužitelná
  z fronty nebo CLI. Umíš obhájit i opak: `Result<T>` / `OneOf` místo výjimek
  (výjimky v .NET nejsou zadarmo a skrývají tok).
- Handler jen na `DomainException`: bug má zůstat 500, ne 4xx s hezkou hláškou.
  `return false` = „tohle neřeším", pošle to dál k výchozím ProblemDetails.
- Atomicita přes `await`: každý `await` je místo, kde běží jiný request — a tady
  i **paralelně na jiném vlákně**. Proto atomická `ReserveAsync` na jedno SKU
  + kompenzace (saga v malém). **Co s DB**: transakce, `SELECT … FOR UPDATE`,
  nebo `UPDATE … SET stock = stock - @qty WHERE sku = @sku AND stock >= @qty`
  + počet ovlivněných řádků.
- Kompenzace v `catch` **bez typu** + `throw;` a vrací se jen to, co se opravdu
  zarezervovalo. 🧨 `ReleaseAsync(..., CancellationToken.None)`: když objednávku
  shodilo zrušení `ct`, ten samý token by shodil i úklid a zásoby by zmizely.
- 🧨 Souběžné zrušení: kontrola stavu → `await ReleaseAsync` → přepnutí stavu
  pustí druhé zrušení dovnitř. Stav přepni **atomicky a před prvním `await`**:
  `ConcurrentDictionary.TryUpdate(id, cancelled, original)` (compare-and-swap),
  nebo `lock` kolem kontroly a zápisu. `Order` je immutable record → `order with { Status = … }`.
- Dvě vrstvy validace: DataAnnotations hlídají tvar a typy, service doménová
  pravidla (duplicitní SKU). Record `OrderItem` nevaliduje nic, takže service
  na HTTP vrstvu spoléhat nesmí.
- 🧨 Minimal API používá **web defaulty** System.Text.Json: `camelCase`,
  case-insensitive a `NumberHandling.AllowReadingFromString` — `"qty": "2"` projde
  jako 2 (jako Pydantic lax mód). Striktně:
  `ConfigureHttpJsonOptions(o => o.SerializerOptions.NumberHandling = JsonNumberHandling.Strict)`.
  🧨 Enum jde ven jako číslo, dokud nepřidáš `JsonStringEnumConverter(JsonNamingPolicy.CamelCase)`.
- Vnořené recordy a kolekce validuje `AddValidation` sám (`Items[0].Qty`) —
  v Nestu jsi potřeboval `@ValidateNested` + `@Type`. DTO musí být **public**.
- DTO ≠ doména: `PlaceOrderRequest` → `List<OrderItem>` v handleru. Service
  nezná JSON, HTTP vrstva nezná rezervace.
- Unit test s ručně psaným fake: `IInventory` má tři metody, fake je malá třída,
  žádný Moq. Ověřuješ **koncový stav skladu**, ne seznam volání (test pak nepadá
  na refaktoringu pořadí). V produkci se mocky dělají Moq/NSubstitute — umíš říct,
  kdy fake a kdy mock.
- `[.. items]` — kopie vstupu; volající může svůj `List` dál měnit.
- DI: `OrdersService` singleton (drží stav), závislosti konstruktorem; čas jako
  `TimeProvider`, test ho má pevný. S EF Core by service byla scoped
  (`DbContext` je scoped) a stav by žil v DB.
- Cena z katalogu, nikdy z requestu. Peníze v centech jako `long`.
- Produkce: rezervace s expirací, outbox event `OrderPlaced`, saga při platbě.
  A co když `ReleaseAsync` při rušení spadne v půlce (retry, outbox).

> Věta na pohovor: **„Service hází doménové výjimky a o HTTP neví; rezervuju řádek po řádku, při jakékoli chybě vrátím, co už jsem vzal, s `CancellationToken.None`, zrušení přepínám přes compare-and-swap a status kódy přiřadím v jednom `IExceptionHandler`."**

<details>
<summary>Hint 1 — PlaceOrderAsync</summary>

```csharp
var reserved = new List<OrderItem>();
long total = 0;
try
{
    foreach (var item in items)
    {
        var price = await inventory.PriceCentsAsync(item.Sku, ct);
        await inventory.ReserveAsync(item.Sku, item.Qty, ct);
        reserved.Add(item); // až po úspěchu
        total += price * item.Qty;
    }
}
catch
{
    foreach (var item in reserved)
        await inventory.ReleaseAsync(item.Sku, item.Qty, CancellationToken.None);
    throw;
}
```
</details>

<details>
<summary>Hint 2 — CancelOrderAsync</summary>

```csharp
var order = GetOrder(id);
if (order.Status == OrderStatus.Cancelled) return order;
var cancelled = order with { Status = OrderStatus.Cancelled };
if (!_orders.TryUpdate(id, cancelled, order)) return GetOrder(id); // někdo byl rychlejší
// až teď await ReleaseAsync pro každou položku
```
</details>

<details>
<summary>Hint 3 — handler a JSON</summary>

```csharp
sealed class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException domain) return false;
        http.Response.StatusCode = domain switch
        {
            OrderNotFoundException => 404,
            OutOfStockException => 409,
            _ => 422,
        };
        await http.Response.WriteAsJsonAsync(new { error = new { code = domain.Code, message = domain.Message } }, ct);
        return true;
    }
}
```

Registrace: `builder.Services.AddExceptionHandler<DomainExceptionHandler>()` +
`app.UseExceptionHandler()`. Výjimky, které handler nevezme, zapíše jako 500
ProblemDetails díky `AddProblemDetails()`, které už v `App.cs` je.
</details>
