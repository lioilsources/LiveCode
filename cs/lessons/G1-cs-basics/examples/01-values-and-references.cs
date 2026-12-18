// Value vs reference typy: struct se kopíruje, class sdílí, record porovnává hodnotou.
// Plus boxing a capture v closures (for vs foreach).
//   dotnet run lessons/G1-cs-basics/examples/01-values-and-references.cs

// 1) struct = hodnota (jako Go struct): přiřazení i předání do metody dělá KOPII.
var p1 = new PointStruct(1, 2);
var p2 = p1;                 // kopie celé hodnoty
p2.X = 99;
Console.WriteLine($"1) struct: p1={p1}, p2={p2}");

// 2) class = reference (jako Go *T): přiřazení zkopíruje jen odkaz, objekt je jeden.
var c1 = new PointClass { X = 1, Y = 2 };
var c2 = c1;                 // druhý odkaz na TENTÝŽ objekt
c2.X = 99;
Console.WriteLine($"2) class:  c1.X={c1.X}, c2.X={c2.X}, ReferenceEquals={ReferenceEquals(c1, c2)}");

// 3) == u class porovnává REFERENCE, u record HODNOTU.
var a = new PointClass { X = 1, Y = 2 };
var b = new PointClass { X = 1, Y = 2 };
var r1 = new PointRecord(1, 2);
var r2 = new PointRecord(1, 2);
Console.WriteLine($"3) class a == b: {a == b} | record r1 == r2: {r1 == r2} | ReferenceEquals(r1, r2): {ReferenceEquals(r1, r2)}");
Console.WriteLine($"   record ToString zadarmo: {r1}");
Console.WriteLine($"   class ToString: {a}");

// 4) `with` = kopie recordu se změnou (nedestruktivní mutace). Originál zůstává.
var moved = r1 with { X = 10 };
Console.WriteLine($"4) with: r1={r1}, moved={moved}");

// 5) Metoda dostane kopii structu, ale odkaz na class.
void Bump(PointStruct s, PointClass c) { s.X++; c.X++; }
var s = new PointStruct(0, 0);
var c = new PointClass();
Bump(s, c);
Console.WriteLine($"5) po Bump: struct.X={s.X} (kopie), class.X={c.X} (sdílený objekt)");

// `ref` předá struct odkazem (≈ Go *T u hodnoty).
void BumpRef(ref PointStruct s) => s.X++;
BumpRef(ref s);
Console.WriteLine($"   po BumpRef(ref s): struct.X={s.X}");

// 6) Hash: record (i record struct) jde rovnou do HashSet / jako klíč Dictionary.
var seen = new HashSet<PointRecord> { new(1, 2), new(1, 2), new(3, 4) };
var seenClasses = new HashSet<PointClass> { new() { X = 1 }, new() { X = 1 } };
Console.WriteLine($"6) HashSet<record>.Count={seen.Count}, HashSet<class>.Count={seenClasses.Count}");

// 7) Boxing: value type převedený na object/interface = kopie na haldě.
int n = 42;
object boxed = n;            // box: nový objekt na haldě s KOPIÍ hodnoty
n = 7;
Console.WriteLine($"7) boxing: n={n}, boxed={boxed}, (int)boxed={(int)boxed}");
object o1 = 5, o2 = 5;
Console.WriteLine($"   object o1=5, o2=5: o1 == o2 → {o1 == o2} (reference!), o1.Equals(o2) → {o1.Equals(o2)}");

// 8) Closure si drží PROMĚNNOU. `foreach` má novou proměnnou v každé iteraci, `for` ne.
var fromFor = new List<Func<int>>();
for (var i = 0; i < 3; i++)
    fromFor.Add(() => i);                     // všechny lambdy sdílí jedno `i`
var fromForeach = new List<Func<int>>();
foreach (var x in new[] { 0, 1, 2 })
    fromForeach.Add(() => x);                 // každá iterace má vlastní `x` (od C# 5)
var fixedFor = new List<Func<int>>();
for (var i = 0; i < 3; i++)
{
    var copy = i;                             // ✅ lokální kopie uvnitř těla
    fixedFor.Add(() => copy);
}
Console.WriteLine($"8) for: [{string.Join(", ", fromFor.Select(f => f()))}] | foreach: [{string.Join(", ", fromForeach.Select(f => f()))}] | for + kopie: [{string.Join(", ", fixedFor.Select(f => f()))}]");

// 9) record struct = hodnota S hodnotovou rovností a ToString; readonly = immutable.
var m1 = new Money(1250, "CZK");
var m2 = m1 with { Amount = 500 };
Console.WriteLine($"9) record struct: {m1}, {m2}, m1 == new Money(1250, \"CZK\") → {m1 == new Money(1250, "CZK")}");

struct PointStruct(int x, int y)
{
    public int X { get; set; } = x;
    public int Y { get; set; } = y;
    public override string ToString() => $"({X}, {Y})";
}

class PointClass
{
    public int X { get; set; }
    public int Y { get; set; }
}

record PointRecord(int X, int Y);

readonly record struct Money(long Amount, string Currency);

// Výstup:
// 1) struct: p1=(1, 2), p2=(99, 2)
// 2) class:  c1.X=99, c2.X=99, ReferenceEquals=True
// 3) class a == b: False | record r1 == r2: True | ReferenceEquals(r1, r2): False
//    record ToString zadarmo: PointRecord { X = 1, Y = 2 }
//    class ToString: PointClass
// 4) with: r1=PointRecord { X = 1, Y = 2 }, moved=PointRecord { X = 10, Y = 2 }
// 5) po Bump: struct.X=0 (kopie), class.X=1 (sdílený objekt)
//    po BumpRef(ref s): struct.X=1
// 6) HashSet<record>.Count=2, HashSet<class>.Count=2
// 7) boxing: n=7, boxed=42, (int)boxed=42
//    object o1=5, o2=5: o1 == o2 → False (reference!), o1.Equals(o2) → True
// 8) for: [3, 3, 3] | foreach: [0, 1, 2] | for + kopie: [0, 1, 2]
// 9) record struct: Money { Amount = 1250, Currency = CZK }, Money { Amount = 500, Currency = CZK }, m1 == new Money(1250, "CZK") → True
