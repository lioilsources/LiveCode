// Interface vs abstract class (explicitní implementace, default metody), generika
// s constraints (class, new(), IComparable<T>, notnull, INumber<T>), reified generika
// a kovariance IEnumerable<out T>.
//   dotnet run lessons/G2-types-generics-errors/examples/01-interfaces-and-generics.cs

using System.Numerics;

// 1) Interface: kontrakt, implementace explicitně (`: INotifier`) ----------------
Console.WriteLine("1) interface + default metoda + explicitní implementace");
var email = new EmailNotifier();
email.Send("ann", "hi");
// email.SendMany(["a"], "x");   ❌ CS1061: 'EmailNotifier' does not contain a definition for 'SendMany'
INotifier n = email;              // default metoda je vidět jen přes typ interfacu
n.SendMany(["bob", "cyril"], "deploy done");

var both = new AuditedFile();
((IReader)both).Close();          // explicitní implementace: dvě různé Close() pro dva interfacy
((IWriter)both).Close();
// both.Close();                  ❌ CS1061: přes typ třídy explicitní členy nevidíš

// 2) Abstract class: sdílený kód + stav, jedna rodina -----------------------------
Console.WriteLine("2) abstract class = template method");
// var s = new Storage();          ❌ CS0144: Cannot create an instance of the abstract type or interface 'Storage'
Storage storage = new MemoryStorage();
Console.WriteLine($"   ReadOr(missing) = {storage.ReadOr("missing", "default")}, reads = {storage.Reads}");

// 3) Generika s constraints --------------------------------------------------------
Console.WriteLine("3) constraints");
Console.WriteLine($"   Max(3, 9, 4) = {Generic.Max([3, 9, 4])}, Max(strings) = {Generic.Max(["pear", "apple", "zucchini"])}");
Console.WriteLine($"   Max(versions) = {Generic.Max([new Version2(1, 9), new Version2(1, 10), new Version2(0, 99)])}");
var fresh = Generic.Fill<Cart>(2);
Console.WriteLine($"   Fill<Cart>(2): {fresh.Count} instance, stejná reference? {ReferenceEquals(fresh[0], fresh[1])}");
var index = Generic.IndexBy(["ann", "bob", "anna"], s => s[0]);
Console.WriteLine($"   IndexBy(first letter): {string.Join(", ", index.Select(kv => $"{kv.Key}=[{string.Join(",", kv.Value)}]"))}");
Console.WriteLine($"   Sum<int> = {Generic.Sum([1, 2, 3])}, Sum<decimal> = {Generic.Sum([0.1m, 0.2m])}, Sum<double> = {Generic.Sum([0.1, 0.2])}");

// 4) Reified generika: typ T existuje i za běhu (Go: GC shape stenciling, Java: erasure)
Console.WriteLine("4) reified");
Console.WriteLine($"   typeof(List<int>) == typeof(List<string>)? {typeof(List<int>) == typeof(List<string>)}");
Console.WriteLine($"   Describe<int>() = {Generic.Describe<int>()}, Describe<string>() = {Generic.Describe<string>()}");
object boxed = new List<int> { 1 };
Console.WriteLine($"   boxed is List<string>? {boxed is List<string>}, boxed is List<int>? {boxed is List<int>}");

// 5) Kovariance: IEnumerable<Dog> JE IEnumerable<Animal>, List<Dog> není List<Animal>
Console.WriteLine("5) kovariance");
List<Dog> dogs = [new("Rex"), new("Bára")];
Console.WriteLine($"   CountNames(List<Dog>) přes IEnumerable<Animal> = {Zoo.CountNames(dogs)}");
// List<Animal> animals = dogs;    ❌ CS0029: Cannot implicitly convert type '…List<Dog>' to '…List<Animal>'
object[] arr = new string[1];      // 🧨 pole jsou kovariantní z historických důvodů
try { arr[0] = 42; }
catch (ArrayTypeMismatchException e) { Console.WriteLine($"   🧨 object[] = string[]; arr[0] = 42 → {e.GetType().Name}"); }

// ---------------------------------------------------------------------------------
interface INotifier
{
    void Send(string to, string text);

    // default interface method (C# 8): přidáš metodu a staré implementace se nerozbijí
    void SendMany(IEnumerable<string> to, string text)
    {
        foreach (var user in to) Send(user, text);
    }
}

sealed class EmailNotifier : INotifier
{
    public void Send(string to, string text) => Console.WriteLine($"   email → {to}: {text}");
}

interface IReader { void Close(); }
interface IWriter { void Close(); }

sealed class AuditedFile : IReader, IWriter
{
    void IReader.Close() => Console.WriteLine("   IReader.Close: zavírám čtení");
    void IWriter.Close() => Console.WriteLine("   IWriter.Close: flush + zavírám zápis");
}

abstract class Storage
{
    public int Reads { get; private set; }                  // stav: interface ho mít nemůže

    protected abstract string? Read(string key);            // díra pro potomka

    public string ReadOr(string key, string fallback)       // sdílená logika (template method)
    {
        Reads++;
        return Read(key) ?? fallback;
    }
}

sealed class MemoryStorage : Storage
{
    private readonly Dictionary<string, string> _data = [];
    protected override string? Read(string key) => _data.GetValueOrDefault(key);
}

sealed class Cart { public List<string> Items { get; } = []; }

record Version2(int Major, int Minor) : IComparable<Version2>
{
    public int CompareTo(Version2? other) =>
        other is null ? 1 : (Major, Minor).CompareTo((other.Major, other.Minor));    // tuple porovná po složkách
    public override string ToString() => $"{Major}.{Minor}";
}

static class Generic
{
    // ≈ Go func Max[T cmp.Ordered](xs []T) T; tady „umí se porovnat" = IComparable<T>
    public static T Max<T>(IEnumerable<T> items) where T : IComparable<T>
    {
        using var e = items.GetEnumerator();
        if (!e.MoveNext()) throw new InvalidOperationException("empty sequence");
        var best = e.Current;
        while (e.MoveNext())
            if (e.Current.CompareTo(best) > 0) best = e.Current;
        return best;
    }

    // class = referenční typ, new() = má bezparametrický konstruktor → `new T()` jde
    public static List<T> Fill<T>(int count) where T : class, new()
    {
        var list = new List<T>(count);
        for (var i = 0; i < count; i++) list.Add(new T());
        return list;
    }

    // notnull = klíč nesmí být nullable (Dictionary null klíč nepřijme) ≈ Go [K comparable]
    public static Dictionary<TKey, List<T>> IndexBy<T, TKey>(IEnumerable<T> items, Func<T, TKey> key)
        where TKey : notnull
    {
        var result = new Dictionary<TKey, List<T>>();
        foreach (var item in items)
        {
            var k = key(item);
            if (!result.TryGetValue(k, out var bucket)) result[k] = bucket = [];
            bucket.Add(item);
        }
        return result;
    }

    // generic math (.NET 7): static abstract members v interfacu ≈ Go [T ~int | ~float64]
    public static T Sum<T>(IEnumerable<T> items) where T : INumber<T>
    {
        var total = T.Zero;
        foreach (var x in items) total += x;
        return total;
    }

    public static string Describe<T>() =>
        $"{typeof(T).Name}, value type: {typeof(T).IsValueType}, default: {default(T)?.ToString() ?? "null"}";
}

record Animal(string Name);
record Dog(string Name) : Animal(Name);

static class Zoo
{
    public static int CountNames(IEnumerable<Animal> animals) => animals.Count();
}

// Výstup:
// 1) interface + default metoda + explicitní implementace
//    email → ann: hi
//    email → bob: deploy done
//    email → cyril: deploy done
//    IReader.Close: zavírám čtení
//    IWriter.Close: flush + zavírám zápis
// 2) abstract class = template method
//    ReadOr(missing) = default, reads = 1
// 3) constraints
//    Max(3, 9, 4) = 9, Max(strings) = zucchini
//    Max(versions) = 1.10
//    Fill<Cart>(2): 2 instance, stejná reference? False
//    IndexBy(first letter): a=[ann,anna], b=[bob]
//    Sum<int> = 6, Sum<decimal> = 0.3, Sum<double> = 0.30000000000000004
// 4) reified
//    typeof(List<int>) == typeof(List<string>)? False
//    Describe<int>() = Int32, value type: True, default: 0, Describe<string>() = String, value type: False, default: null
//    boxed is List<string>? False, boxed is List<int>? True
// 5) kovariance
//    CountNames(List<Dog>) přes IEnumerable<Animal> = 2
//    🧨 object[] = string[]; arr[0] = 42 → ArrayTypeMismatchException
