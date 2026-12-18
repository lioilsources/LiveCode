// Nullable reference types jsou jen VAROVÁNÍ kompilátoru: za běhu se null dostane
// dovnitř přes deserializaci, přes `!` nebo z kódu bez anotací. Plus ?. ?? ??= a hlídání na hranici.
//   dotnet run lessons/G1-cs-basics/examples/04-nullable-is-a-warning.cs

using System.Text.Json;

// Web defaults = camelCase a case-insensitive jména (tak to dělá ASP.NET Core).
// 🧨 Výchozí JsonSerializerOptions jsou case-SENSITIVE: "name" by se na Name vůbec nenamapovalo.
var web = new JsonSerializerOptions(JsonSerializerDefaults.Web);

// 1) Operátory na null: ?. (null-conditional), ?? (default za null), ??= (přiřaď, je-li null).
string? nickname = null;
Console.WriteLine($"1) nickname?.Length → {nickname?.Length.ToString() ?? "null"}");
var display = nickname ?? "anonymous";
nickname ??= "guest";
Console.WriteLine($"   ?? → {display}, po ??= → {nickname}");
int? limit = 0;                                    // int? = Nullable<int>, skutečný typ za běhu
Console.WriteLine($"   int? limit=0: limit ?? 20 → {limit ?? 20} (0 zůstane, ?? reaguje jen na null)");

// 2) Kompilátor varuje, ale nezastaví. `!` (null-forgiving) varování jen umlčí.
string? maybe = FindUser(42);
// var len = maybe.Length;                         // ⚠️ CS8602: Dereference of a possibly null reference.
try
{
    var len = maybe!.Length;                       // `!` = „věř mi" → bez varování, za běhu NRE
    Console.WriteLine($"2) len={len}");
}
catch (NullReferenceException e)
{
    Console.WriteLine($"2) maybe!.Length → {e.GetType().Name}");
}

// 3) Deserializace: string Name (bez ?) a přesto null. JSON o tvých anotacích neví.
var user = JsonSerializer.Deserialize<UserDto>("""{"id": 1}""", web)!;
try
{
    Console.WriteLine(user.Name.ToUpperInvariant());   // kompilátor mlčí, typ je přece `string`
}
catch (NullReferenceException e)
{
    Console.WriteLine($"3) {{\"id\": 1}} → user.Name.ToUpperInvariant() → {e.GetType().Name}");
}
// (Kontrolu `is null` dávám až sem: po ní by kompilátor u user.Name hlásil „možná null".)
Console.WriteLine($"   chybějící name → user.Name is null: {user.Name is null}");
var explicitNull = JsonSerializer.Deserialize<UserDto>("""{"id": 2, "name": null}""", web)!;
Console.WriteLine($"   \"name\": null → Name is null: {explicitNull.Name is null}");

// 4) Validace za běhu je skutečný kód. `required` v JSONu hlídá, že klíč PŘIŠEL…
try
{
    JsonSerializer.Deserialize<StrictUserDto>("""{"id": 1}""", web);
}
catch (JsonException e)
{
    Console.WriteLine($"4) required + chybějící klíč → JsonException: {e.Message}");
}
// …ale explicitní null projde.
var nullName = JsonSerializer.Deserialize<StrictUserDto>("""{"id": 3, "name": null}""", web)!;
Console.WriteLine($"   required + \"name\": null → Name is null: {nullName.Name is null}");

// RespectNullableAnnotations (.NET 9+) zapne kontrolu anotací v System.Text.Json.
var strict = new JsonSerializerOptions(JsonSerializerDefaults.Web) { RespectNullableAnnotations = true };
try
{
    JsonSerializer.Deserialize<StrictUserDto>("""{"id": 3, "name": null}""", strict);
}
catch (JsonException e)
{
    Console.WriteLine($"   RespectNullableAnnotations → JsonException: {e.Message}");
}

// 5) Guard clause na veřejném API: ArgumentNullException.ThrowIfNull / ThrowIfNullOrWhiteSpace.
try
{
    Greet(null!);                                  // volající „obešel" typ přes `!`
}
catch (ArgumentNullException e)
{
    Console.WriteLine($"5) Greet(null!) → {e.GetType().Name}: {e.Message}");
}
Console.WriteLine($"   Greet(\"Eva\") → {Greet("Eva")}");

// 6) Flow analysis: po kontrole na null kompilátor ví, že hodnota null není (≈ narrowing v TS).
string? fromHeader = Environment.GetEnvironmentVariable("G1_DEMO_HEADER");
if (fromHeader is null)
{
    Console.WriteLine("6) header chybí → default");
}
else
{
    Console.WriteLine($"6) header má {fromHeader.Length} znaků");   // tady už bez varování
}

static string? FindUser(int id) => id == 1 ? "eva" : null;

static string Greet(string name)
{
    ArgumentException.ThrowIfNullOrWhiteSpace(name);  // hodí ArgumentNullException pro null
    return $"Hello, {name}";
}

class UserDto
{
    public int Id { get; set; }
    // Bez inicializace → ⚠️ CS8618 (Non-nullable property 'Name' must contain a non-null value…).
    // Častá „oprava" `= null!` varování umlčí a null je tam od začátku.
    public string Name { get; set; } = null!;
}

class StrictUserDto
{
    public required int Id { get; init; }
    public required string Name { get; init; }
}

// Výstup:
// 1) nickname?.Length → null
//    ?? → anonymous, po ??= → guest
//    int? limit=0: limit ?? 20 → 0 (0 zůstane, ?? reaguje jen na null)
// 2) maybe!.Length → NullReferenceException
// 3) {"id": 1} → user.Name.ToUpperInvariant() → NullReferenceException
//    chybějící name → user.Name is null: True
//    "name": null → Name is null: True
// 4) required + chybějící klíč → JsonException: JSON deserialization for type 'StrictUserDto' was missing required properties including: 'name'.
//    required + "name": null → Name is null: True
//    RespectNullableAnnotations → JsonException: The property or field 'name' on type 'StrictUserDto' doesn't allow setting null values. Consider updating its nullability annotation. Path: $.name | LineNumber: 0 | BytePositionInLine: 22.
// 5) Greet(null!) → ArgumentNullException: Value cannot be null. (Parameter 'name')
//    Greet("Eva") → Hello, Eva
// 6) header chybí → default
