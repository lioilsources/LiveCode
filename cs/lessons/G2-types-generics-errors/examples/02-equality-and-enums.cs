// Rovnost: reference vs hodnota, Equals/GetHashCode/IEquatable<T>, record, `==` vs Equals,
// mutable klíč v Dictionary. Enumy: libovolný int je platný enum, IsDefined, TryParse, [Flags].
//   dotnet run lessons/G2-types-generics-errors/examples/02-equality-and-enums.cs

// 1) class = reference, record / struct = hodnota ----------------------------------
Console.WriteLine("1) reference vs hodnota");
var c1 = new PointClass(1, 2);
var c2 = new PointClass(1, 2);
var r1 = new PointRecord(1, 2);
var r2 = new PointRecord(1, 2);
var s1 = new PointStruct(1, 2);
var s2 = new PointStruct(1, 2);
Console.WriteLine($"   class:  == {c1 == c2}, Equals {c1.Equals(c2)}");
Console.WriteLine($"   record: == {r1 == r2}, Equals {r1.Equals(r2)}, ReferenceEquals {ReferenceEquals(r1, r2)}");
Console.WriteLine($"   struct: Equals {s1.Equals(s2)} (struct `==` nemá, dokud ho nenapíšeš: CS0019)");

// 2) Ruční rovnost: IEquatable<T> + override Equals(object) + GetHashCode + operátory
Console.WriteLine("2) Money: vlastní Equals, měna bez ohledu na velikost písmen");
var a = new Money(100, "czk");
var b = new Money(100, "CZK");
Console.WriteLine($"   a == b {a == b}, a.Equals(b) {a.Equals(b)}, hash stejný {a.GetHashCode() == b.GetHashCode()}");
Console.WriteLine($"   HashSet {{a, b}}.Count = {new HashSet<Money> { a, b }.Count}, a == null {a == null}");

// 🧨 Equals přepsaný, operátor == ne → `==` dál porovnává reference
var h1 = new HalfDone(1);
var h2 = new HalfDone(1);
Console.WriteLine($"   🧨 HalfDone: Equals {h1.Equals(h2)}, == {h1 == h2}");
object o1 = r1, o2 = r2;
Console.WriteLine($"   🧨 record přes object: == {o1 == o2} (operátor se vybírá podle statického typu), Equals {o1.Equals(o2)}");

// 3) Record porovná pole, ale List v něm porovná referencí -----------------------
Console.WriteLine("3) record s kolekcí");
var t1 = new Tagged("x", ["a"]);
var t2 = new Tagged("x", ["a"]);
Console.WriteLine($"   🧨 Tagged(\"x\", [\"a\"]) == Tagged(\"x\", [\"a\"])? {t1 == t2}");
Console.WriteLine($"   ToString: {t1}");
var renamed = r1 with { X = 10 };                      // nedestruktivní kopie ≈ Go kopie structu
Console.WriteLine($"   with: {r1} → {renamed}");

// 4) 🧨 Mutable klíč v Dictionary / HashSet ------------------------------------------
Console.WriteLine("4) mutable klíč");
var key = new MutableKey { Name = "ann" };
var seen = new HashSet<MutableKey> { key };
key.Name = "bob";                                      // hash se změnil, prvek leží v „ann“ kbelíku
Console.WriteLine($"   Contains(key) po změně: {seen.Contains(key)}, Count {seen.Count}");
Console.WriteLine($"   ani stejný objekt ho nenajde, ani nový „bob“: {seen.Contains(new MutableKey { Name = "bob" })}");

// 5) Enumy: jen pojmenovaný int -----------------------------------------------------
Console.WriteLine("5) enumy");
var status = (Status)42;                               // 🧨 projde bez chyby
Console.WriteLine($"   (Status)42 = {status}, IsDefined {Enum.IsDefined(status)}, default(Status) = {default(Status)}");
Console.WriteLine($"   🧨 TryParse(\"42\") = {Enum.TryParse<Status>("42", out var parsed)} → {parsed}");
Console.WriteLine($"   TryParse(\"paid\", ignoreCase) = {Enum.TryParse<Status>("paid", ignoreCase: true, out var p2)} → {p2}");
try { Label((Status)42); }
catch (ArgumentOutOfRangeException e) { Console.WriteLine($"   Label((Status)42) → {e.GetType().Name}: {e.Message.Split('\n')[0]}"); }
Console.WriteLine($"   GetValues: {string.Join(", ", Enum.GetValues<Status>())}");

var perm = Perm.Read | Perm.Write;
Console.WriteLine($"   [Flags] {perm} = {(int)perm}, HasFlag(Write) {perm.HasFlag(Perm.Write)}, (perm & Exec) != 0 {(perm & Perm.Exec) != 0}");
Console.WriteLine($"   bez flagu Exec: {(perm | Perm.Exec) & ~Perm.Exec}, (Perm)8 = {(Perm)8}");

static string Label(Status s) => s switch
{
    Status.Open => "open",
    Status.Paid => "paid",
    Status.Cancelled => "cancelled",
    _ => throw new ArgumentOutOfRangeException(nameof(s), s, "unknown status"),   // bez `_` varování CS8524
};

// ---------------------------------------------------------------------------------
sealed class PointClass(int x, int y) { public int X => x; public int Y => y; }
record PointRecord(int X, int Y);
struct PointStruct(int x, int y) { public int X = x; public int Y = y; }

sealed class Money(decimal amount, string currency) : IEquatable<Money>
{
    public decimal Amount { get; } = amount;
    public string Currency { get; } = currency;

    public bool Equals(Money? other) =>
        other is not null
        && Amount == other.Amount
        && string.Equals(Currency, other.Currency, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as Money);

    // stejná pravidla jako Equals: "czk" a "CZK" musí mít stejný hash
    public override int GetHashCode() =>
        HashCode.Combine(Amount, StringComparer.OrdinalIgnoreCase.GetHashCode(Currency));

    public static bool operator ==(Money? left, Money? right) => left is null ? right is null : left.Equals(right);
    public static bool operator !=(Money? left, Money? right) => !(left == right);
}

#pragma warning disable CS0660, CS0661 // lekce: Equals přepsaný bez operátoru == (kompilátor tu nevaruje vůbec)
sealed class HalfDone(int v)
{
    public int V => v;
    public override bool Equals(object? obj) => obj is HalfDone h && h.V == V;
    public override int GetHashCode() => V;
}
#pragma warning restore CS0660, CS0661

record Tagged(string Name, List<string> Tags);

sealed class MutableKey
{
    public string Name { get; set; } = "";
    public override bool Equals(object? obj) => obj is MutableKey k && k.Name == Name;
    public override int GetHashCode() => Name.GetHashCode();
}

enum Status { Open = 1, Paid = 2, Cancelled = 3 }

[Flags]
enum Perm { None = 0, Read = 1, Write = 2, Exec = 4 }

// Výstup:
// 1) reference vs hodnota
//    class:  == False, Equals False
//    record: == True, Equals True, ReferenceEquals False
//    struct: Equals True (struct `==` nemá, dokud ho nenapíšeš: CS0019)
// 2) Money: vlastní Equals, měna bez ohledu na velikost písmen
//    a == b True, a.Equals(b) True, hash stejný True
//    HashSet {a, b}.Count = 1, a == null False
//    🧨 HalfDone: Equals True, == False
//    🧨 record přes object: == False (operátor se vybírá podle statického typu), Equals True
// 3) record s kolekcí
//    🧨 Tagged("x", ["a"]) == Tagged("x", ["a"])? False
//    ToString: Tagged { Name = x, Tags = System.Collections.Generic.List`1[System.String] }
//    with: PointRecord { X = 1, Y = 2 } → PointRecord { X = 10, Y = 2 }
// 4) mutable klíč
//    Contains(key) po změně: False, Count 1
//    ani stejný objekt ho nenajde, ani nový „bob“: False
// 5) enumy
//    (Status)42 = 42, IsDefined False, default(Status) = 0
//    🧨 TryParse("42") = True → 42
//    TryParse("paid", ignoreCase) = True → Paid
//    Label((Status)42) → ArgumentOutOfRangeException: unknown status (Parameter 's')
//    GetValues: Open, Paid, Cancelled
//    [Flags] Read, Write = 3, HasFlag(Write) True, (perm & Exec) != 0 False
//    bez flagu Exec: Read, Write, (Perm)8 = 8
