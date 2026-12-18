// DRILL 04 — properties: required/init, private set, počítaná, validující setter
//            (≈ Go struct s neexportovaným polem + konstruktor NewOrder + metody)
//
// Napiš:
//
//   public enum OrderStatus { New, Paid, Cancelled }
//   public record OrderLine(string Sku, int Quantity, long UnitPrice);
//
//   public class Order
//   {
//       public required string Id { get; init; }             // nastaví se jen při vytvoření
//       public required string Customer { get; init; }
//       public IReadOnlyList<OrderLine> Lines { get; init; } = [];
//       public OrderStatus Status { get; private set; }      // začíná New, zvenku jen čtení
//       public int DiscountPercent { get; set; }             // mimo 0..100 → ArgumentOutOfRangeException
//                                                            //   a hodnota se nezmění
//       public long Total => …                               // počítaná: Σ Quantity·UnitPrice,
//                                                            //   pak sleva celočíselně: sum * (100 - d) / 100
//       public void Pay()      New → Paid, jinak InvalidOperationException
//       public void Cancel()   New → Cancelled, jinak InvalidOperationException
//   }
//
//   Použití: new Order { Id = "o-1", Customer = "c-1", Lines = [new("pen", 2, 1500)] }
//
// Sval: `required … { get; init; }`, `{ get; private set; }`, `=> výraz`,
//       `set => field = value is >= 0 and <= 100 ? value : throw …` (C# 14 `field`)
//       nebo klasicky s privátním polem `_discountPercent`.
//
//   dotnet test lessons/G1-cs-basics/drills/04-properties-init
