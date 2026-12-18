// Stringy (immutable, interpolace, porovnání, StringBuilder) a kolekce na jedné stránce.
//   dotnet run lessons/G1-cs-basics/examples/02-strings-and-collections.cs

using System.Globalization;
using System.Text;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; // ať výstup nezávisí na nastavení stroje

// 1) string je immutable reference type, ale == porovnává OBSAH (přetížený operátor).
var s1 = "hello";
var s2 = new string(['h', 'e', 'l', 'l', 'o']);   // jiný objekt, stejný obsah
Console.WriteLine($"1) s1 == s2: {s1 == s2} | ReferenceEquals: {ReferenceEquals(s1, s2)}");
var upper = s1.ToUpperInvariant();                 // vrací NOVÝ string, s1 se nemění
Console.WriteLine($"   ToUpperInvariant: {upper}, s1 zůstal: {s1}");
// s1[0] = 'H';  // ❌ CS0200: Property or indexer 'string.this[int]' cannot be assigned to -- it is read only

// 🧨 přes object se == stane porovnáním referencí (operátor se vybírá podle statického typu)
object o1 = s1, o2 = s2;
Console.WriteLine($"   (object)s1 == (object)s2: {o1 == o2} | o1.Equals(o2): {o1.Equals(o2)}");

// 2) Case-insensitive porovnání: StringComparison, ne ToLower() na obou stranách.
Console.WriteLine($"2) Equals OrdinalIgnoreCase: {string.Equals("Content-Type", "content-type", StringComparison.OrdinalIgnoreCase)}");
Console.WriteLine($"   StartsWith Ordinal: {"api/users".StartsWith("api/", StringComparison.Ordinal)}");

// 3) Délka a indexování: string je UTF-16, Length = počet char (UTF-16 code units).
var word = "žluťoučký";
Console.WriteLine($"3) Length={word.Length}, UTF-8 bajtů={Encoding.UTF8.GetByteCount(word)}, word[0]={word[0]}, word[1..4]={word[1..4]}, word[^1]={word[^1]}");
Console.WriteLine($"   emoji \"👍\".Length={"👍".Length} (surrogate pair)");

// 4) Interpolace s formátem: {hodnota,zarovnání:formát}
var name = "Eva"; var price = 12.5m; var n = 7;
Console.WriteLine($"4) {name} platí {price:F2} | {n:D3} | [{n,5}] | [{name,-5}] | {1234567:N0}");
var raw = $$"""{"name": "{{name}}", "n": {{n}}}""";   // raw string: JSON bez escapování
Console.WriteLine($"   raw: {raw}");

// 5) StringBuilder ve smyčce (≈ strings.Builder); pro seznam stačí string.Join.
var sb = new StringBuilder();
for (var i = 0; i < 3; i++) sb.Append(i).Append(';');
Console.WriteLine($"5) StringBuilder: {sb} | Join: {string.Join(", ", new[] { "a", "b", "c" })}");
Console.WriteLine($"   Split: [{string.Join("|", " a, b ,,c ".Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))}]");

// 6) Pole: pevná délka, reference type (přiřazení sdílí).
int[] arr = [3, 1, 2];
var alias = arr;
alias[0] = 99;
Console.WriteLine($"6) array: arr[0]={arr[0]} (sdílené), Length={arr.Length}");

// 7) List<T> (≈ slice), collection expression a spread.
List<int> list = [1, 2, 3];
list.Add(4);
List<int> more = [0, .. list, 5];                  // spread jako Go append(xs, ys...)
Console.WriteLine($"7) list: [{string.Join(", ", more)}], Count={more.Count}");

// 8) Dictionary: indexer na chybějící klíč HÁŽE (v Go dostaneš nulovou hodnotu).
var stock = new Dictionary<string, int> { ["pen"] = 3, ["ink"] = 0 };
try
{
    _ = stock["paper"];
}
catch (KeyNotFoundException e)
{
    Console.WriteLine($"8) stock[\"paper\"] → {e.GetType().Name}: {e.Message}");
}
if (stock.TryGetValue("ink", out var ink))          // ≈ v, ok := m["ink"]
    Console.WriteLine($"   TryGetValue(ink) → true, {ink}");
Console.WriteLine($"   GetValueOrDefault(paper)={stock.GetValueOrDefault("paper")}, s defaultem={stock.GetValueOrDefault("paper", -1)}");
stock["paper"] = 10;                                  // zápis indexerem: přidá nebo přepíše
Console.WriteLine($"   Add duplicitního klíče: {Try(() => stock.Add("pen", 1))}, TryAdd: {stock.TryAdd("pen", 1)}");

// 9) HashSet<T> (≈ map[T]struct{}).
var tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Go", "csharp" };
Console.WriteLine($"9) Add(\"go\") → {tags.Add("go")} (už tam je, comparer ignoruje velikost), Contains(\"CSHARP\") → {tags.Contains("CSHARP")}");

static string Try(Action action)
{
    try { action(); return "ok"; }
    catch (Exception e) { return $"{e.GetType().Name}"; }
}

// Výstup:
// 1) s1 == s2: True | ReferenceEquals: False
//    ToUpperInvariant: HELLO, s1 zůstal: hello
//    (object)s1 == (object)s2: False | o1.Equals(o2): True
// 2) Equals OrdinalIgnoreCase: True
//    StartsWith Ordinal: True
// 3) Length=9, UTF-8 bajtů=13, word[0]=ž, word[1..4]=luť, word[^1]=ý
//    emoji "👍".Length=2 (surrogate pair)
// 4) Eva platí 12.50 | 007 | [    7] | [Eva  ] | 1,234,567
//    raw: {"name": "Eva", "n": 7}
// 5) StringBuilder: 0;1;2; | Join: a, b, c
//    Split: [a|b|c]
// 6) array: arr[0]=99 (sdílené), Length=3
// 7) list: [0, 1, 2, 3, 4, 5], Count=6
// 8) stock["paper"] → KeyNotFoundException: The given key 'paper' was not present in the dictionary.
//    TryGetValue(ink) → true, 0
//    GetValueOrDefault(paper)=0, s defaultem=-1
//    Add duplicitního klíče: ArgumentException, TryAdd: False
// 9) Add("go") → False (už tam je, comparer ignoruje velikost), Contains("CSHARP") → True
