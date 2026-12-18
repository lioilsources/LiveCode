// LINQ: deferred execution, vícenásobný výčet, ToList, First/Single, GroupBy, ToDictionary,
// OrderBy/ThenBy (stabilní), Aggregate, Chunk, DistinctBy, CountBy/AggregateBy (.NET 9),
// iterátory přes `yield return` a past s validací argumentů.
//   dotnet run lessons/G2-types-generics-errors/examples/04-linq-deferred-execution.cs

Order[] orders =
[
    new("o1", "bob", "paid", 100),
    new("o2", "ann", "paid", 50),
    new("o3", "ann", "open", 70),
    new("o4", "cyril", "cancelled", 1000),
    new("o5", "ann", "paid", 50),
    new("o6", "dan", "paid", 100),
];

// 1) Deferred execution: dotaz je recept, ne výsledek --------------------------------
Console.WriteLine("1) deferred execution");
var calls = 0;
var expensive = orders.Where(o => { calls++; return o.Total > 60; });
Console.WriteLine($"   po Where: calls = {calls}");                  // nic se nespustilo
Console.WriteLine($"   Count() = {expensive.Count()}, calls = {calls}");
Console.WriteLine($"   Any()   = {expensive.Any()}, calls = {calls}  ← 🧨 každý výčet běží znovu");
var materialized = expensive.ToList();                              // jednou spočítat, pak číst
Console.WriteLine($"   ToList: {materialized.Count} prvky, calls = {calls}; Count/Any z listu už predikát nevolají");

var source = new List<int> { 1, 2, 3 };
var doubled = source.Select(x => x * 2);
source.Add(4);                                                      // 🧨 dotaz vidí stav při výčtu
Console.WriteLine($"   source.Add(4) po definici dotazu → [{string.Join(", ", doubled)}]");

// 2) First / FirstOrDefault / Single --------------------------------------------------
Console.WriteLine("2) First / Single");
Console.WriteLine($"   First(ann) = {orders.First(o => o.Customer == "ann").Id}");
Console.WriteLine($"   FirstOrDefault(zed) = {orders.FirstOrDefault(o => o.Customer == "zed")?.Id ?? "null"}");
Console.WriteLine($"   Single(bob) = {orders.Single(o => o.Customer == "bob").Id}");
Try("First(zed)", () => orders.First(o => o.Customer == "zed"));
Try("Single(ann)", () => orders.Single(o => o.Customer == "ann"));
Try("SingleOrDefault(ann)", () => orders.SingleOrDefault(o => o.Customer == "ann"));
Try("Max(prázdné)", () => Array.Empty<int>().Max());
Console.WriteLine($"   FirstOrDefault(prázdné int[]) = {Array.Empty<int>().FirstOrDefault()}  ← 🧨 0, ne null");

// 3) GroupBy / ToDictionary / ToLookup -------------------------------------------------
Console.WriteLine("3) GroupBy / ToDictionary");
var revenue = orders
    .Where(o => o.Status == "paid")
    .GroupBy(o => o.Customer)                                       // pořadí skupin = první výskyt klíče
    .ToDictionary(g => g.Key, g => g.Sum(o => o.Total));
Console.WriteLine($"   revenue: {string.Join(", ", revenue.Select(kv => $"{kv.Key}={kv.Value}"))}");
Try("ToDictionary(o => o.Customer)", () => orders.ToDictionary(o => o.Customer));
var byCustomer = orders.ToLookup(o => o.Customer);                  // klíč → víc hodnot, chybějící klíč = prázdno
Console.WriteLine($"   ToLookup[\"ann\"] = {byCustomer["ann"].Count()} objednávky, [\"zed\"] = {byCustomer["zed"].Count()}");

// 4) Řazení: OrderBy + ThenBy, stabilní ------------------------------------------------
Console.WriteLine("4) OrderBy / ThenBy");
var ranked = revenue
    .OrderByDescending(kv => kv.Value)
    .ThenBy(kv => kv.Key)
    .Select(kv => $"{kv.Key}:{kv.Value}");
Console.WriteLine($"   revenue ↓, jméno ↑: {string.Join(" ", ranked)}");
var byTotal = orders.OrderByDescending(o => o.Total).Select(o => o.Id);
Console.WriteLine($"   OrderByDescending(Total): {string.Join(" ", byTotal)}  (shody o1/o6 a o2/o5 v pořadí vstupu)");
var wrong = orders.OrderBy(o => o.Total).Reverse().Select(o => o.Id);
Console.WriteLine($"   OrderBy().Reverse():      {string.Join(" ", wrong)}  ← 🧨 otočí i shody");
var twice = orders.OrderBy(o => o.Customer).OrderBy(o => o.Total).Select(o => o.Id);
Console.WriteLine($"   🧨 OrderBy(Customer).OrderBy(Total): primární je až POSLEDNÍ klíč: {string.Join(" ", twice)}");

// 5) Aggregate, Chunk, DistinctBy, CountBy, AggregateBy -----------------------------
Console.WriteLine("5) další operátory");
Console.WriteLine($"   Aggregate (max total): {orders.Aggregate((best, o) => o.Total > best.Total ? o : best).Id}");
Console.WriteLine($"   Aggregate se seedem: {orders.Aggregate("ids:", (acc, o) => acc + " " + o.Id)}");
Console.WriteLine($"   Chunk(4): {string.Join(" | ", orders.Chunk(4).Select(c => string.Join(",", c.Select(o => o.Id))))}");
Console.WriteLine($"   DistinctBy(Customer): {string.Join(",", orders.DistinctBy(o => o.Customer).Select(o => o.Id))}");
Console.WriteLine($"   CountBy(Status): {string.Join(", ", orders.CountBy(o => o.Status).Select(kv => $"{kv.Key}={kv.Value}"))}");
var sums = orders.AggregateBy(o => o.Customer, seed: 0m, (acc, o) => acc + o.Total);
Console.WriteLine($"   AggregateBy(Customer, Sum): {string.Join(", ", sums.Select(kv => $"{kv.Key}={kv.Value}"))}");
Console.WriteLine($"   Index(): {string.Join(", ", orders.Take(2).Index().Select(p => $"{p.Index}:{p.Item.Id}"))}");

// 6) yield return: líný iterátor (Go iter.Seq, Python generátor) --------------------
Console.WriteLine("6) yield return");
var ids = Ids("a", 3);
Console.WriteLine("   Ids(\"a\", 3) zavoláno");
foreach (var id in ids.Take(2)) Console.WriteLine($"   dostal {id}");

var bad = Ids("a", -1);                                             // 🧨 ještě nehází
Console.WriteLine("   Ids(\"a\", -1) zavoláno, zatím žádná chyba");
Try("výčet Ids(\"a\", -1)", () => bad.ToList());
Try("IdsEager(\"a\", -1)", () => IdsEager("a", -1));

// --- pomocné ---------------------------------------------------------------------------
static void Try(string label, Func<object?> f)
{
    try { f(); Console.WriteLine($"   {label}: ok"); }
    catch (Exception e) { Console.WriteLine($"   {label} → {e.GetType().Name}: {e.Message.Split('\n')[0].Split(" (Parameter")[0]}"); }
}

static IEnumerable<string> Ids(string prefix, int count)
{
    if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));   // běží až při prvním MoveNext
    for (var i = 1; i <= count; i++)
    {
        Console.WriteLine($"   yield {prefix}{i}");
        yield return $"{prefix}{i}";
    }
}

// ✅ validace hned: obyčejná metoda zkontroluje argumenty a vrátí lokální iterátor
static IEnumerable<string> IdsEager(string prefix, int count)
{
    ArgumentOutOfRangeException.ThrowIfNegative(count);
    return Iterate();

    IEnumerable<string> Iterate()
    {
        for (var i = 1; i <= count; i++) yield return $"{prefix}{i}";
    }
}

record Order(string Id, string Customer, string Status, decimal Total);

// Výstup:
// 1) deferred execution
//    po Where: calls = 0
//    Count() = 4, calls = 6
//    Any()   = True, calls = 7  ← 🧨 každý výčet běží znovu
//    ToList: 4 prvky, calls = 13; Count/Any z listu už predikát nevolají
//    source.Add(4) po definici dotazu → [2, 4, 6, 8]
// 2) First / Single
//    First(ann) = o2
//    FirstOrDefault(zed) = null
//    Single(bob) = o1
//    First(zed) → InvalidOperationException: Sequence contains no matching element
//    Single(ann) → InvalidOperationException: Sequence contains more than one matching element
//    SingleOrDefault(ann) → InvalidOperationException: Sequence contains more than one matching element
//    Max(prázdné) → InvalidOperationException: Sequence contains no elements
//    FirstOrDefault(prázdné int[]) = 0  ← 🧨 0, ne null
// 3) GroupBy / ToDictionary
//    revenue: bob=100, ann=100, dan=100
//    ToDictionary(o => o.Customer) → ArgumentException: An item with the same key has already been added. Key: ann
//    ToLookup["ann"] = 3 objednávky, ["zed"] = 0
// 4) OrderBy / ThenBy
//    revenue ↓, jméno ↑: ann:100 bob:100 dan:100
//    OrderByDescending(Total): o4 o1 o6 o3 o2 o5  (shody o1/o6 a o2/o5 v pořadí vstupu)
//    OrderBy().Reverse():      o4 o6 o1 o3 o5 o2  ← 🧨 otočí i shody
//    🧨 OrderBy(Customer).OrderBy(Total): primární je až POSLEDNÍ klíč: o2 o5 o3 o1 o6 o4
// 5) další operátory
//    Aggregate (max total): o4
//    Aggregate se seedem: ids: o1 o2 o3 o4 o5 o6
//    Chunk(4): o1,o2,o3,o4 | o5,o6
//    DistinctBy(Customer): o1,o2,o4,o6
//    CountBy(Status): paid=4, open=1, cancelled=1
//    AggregateBy(Customer, Sum): bob=100, ann=170, cyril=1000, dan=100
//    Index(): 0:o1, 1:o2
// 6) yield return
//    Ids("a", 3) zavoláno
//    yield a1
//    dostal a1
//    yield a2
//    dostal a2
//    Ids("a", -1) zavoláno, zatím žádná chyba
//    výčet Ids("a", -1) → ArgumentOutOfRangeException: Specified argument was out of the range of valid values.
//    IdsEager("a", -1) → ArgumentOutOfRangeException: count ('-1') must be a non-negative value.
