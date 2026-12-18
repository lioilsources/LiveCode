// DRILL 05 — LINQ: GroupBy, ToDictionary, OrderBy/ThenBy, SingleOrDefault, jeden průchod
//            (≈ Go smyčka s map[string][]T + sort.Slice)
//
// `Order(string Id, string Customer, string Status, decimal Total)` je hotový v DrillTests.cs.
//
// Napiš:
//
//   public static class Reports
//   {
//       public static Dictionary<string, decimal> RevenueByCustomer(IEnumerable<Order> orders)
//       public static List<(string Customer, decimal Revenue)> TopCustomers(IEnumerable<Order> orders, int k)
//       public static Dictionary<string, List<string>> IdsByStatus(IEnumerable<Order> orders)
//       public static Order? FindById(IEnumerable<Order> orders, string id)
//   }
//
//  - RevenueByCustomer: součet Total jen pro Status "paid"; zákazník bez "paid" ve výsledku není
//  - TopCustomers: jako výše, seřazeno Revenue sestupně, při shodě Customer vzestupně
//    (string.CompareOrdinal), prvních k; vstup projdi JEDNOU (může to být stream);
//    k < 0 → ArgumentOutOfRangeException
//  - IdsByStatus: status → Id objednávek v pořadí vstupu
//  - FindById: objednávka s daným Id, null když není; dvě se stejným Id = poškozená data
//    → InvalidOperationException (First by to tiše schoval)
//
// Sval: `.Where().GroupBy().ToDictionary(g => g.Key, g => g.Sum(...))`,
// `.OrderByDescending().ThenBy(..., StringComparer.Ordinal).Take(k).ToList()`, `SingleOrDefault`.
//
//   dotnet test lessons/G2-types-generics-errors/drills/05-linq-groupby
