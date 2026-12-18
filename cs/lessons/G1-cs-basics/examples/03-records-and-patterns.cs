// Records jako „sum type" + switch expression a pattern matching
// (type, property, relational, list patterns, discard, when).
//   dotnet run lessons/G1-cs-basics/examples/03-records-and-patterns.cs

// 1) Type pattern + property pattern + when (≈ Go type switch, jen umí i rozbalovat).
static string Render(Notification n) => n switch
{
    Email { Subject: var subject, To: var to } => $"email to {to}: {subject}",
    Sms(var phone, var text) when text.Length > 10 => $"sms to {phone}: {text[..10]}…",   // positional pattern
    Sms(var phone, var text) => $"sms to {phone}: {text}",
    Push { Silent: true } => "silent push",
    Push p => $"push: {p.Title}",
    _ => throw new ArgumentOutOfRangeException(nameof(n), n, "unknown notification"),
};

Notification[] notifications =
[
    new Email("ops@example.com", "Faktura"),
    new Sms("+420123", "Ahoj, zítra v 9 na standupu"),
    new Sms("+420123", "OK"),
    new Push("Nová zpráva", Silent: true),
    new Push("Nová zpráva", Silent: false),
];
Console.WriteLine("1) " + string.Join("\n   ", notifications.Select(Render)));

// 2) Relational + logical patterns (and, or) na čísle.
static string Classify(int status) => status switch
{
    200 or 201 or 204 => "success",
    >= 300 and < 400 => "redirect",
    404 => "not found",
    >= 400 and < 500 => "client error",
    >= 500 => "server error",
    _ => "unknown",
};
Console.WriteLine($"2) {string.Join(", ", new[] { 201, 302, 404, 422, 503, 99 }.Select(s => $"{s}={Classify(s)}"))}");

// 3) List patterns: tvar pole/listu, `..` = zbytek, `var` = capture.
static string Shape(int[] xs) => xs switch
{
    [] => "empty",
    [var only] => $"one: {only}",
    [var first, .., var last] when first == last => $"same ends: {first}",
    [var first, .. var middle, var last] => $"first={first}, middle=[{string.Join(",", middle)}], last={last}",
};
Console.WriteLine($"3) {Shape([])} | {Shape([7])} | {Shape([1, 2, 1])} | {Shape([1, 2, 3, 4])}");

// 4) Pattern v `if` a `is`: is null / is not null, type pattern s deklarací.
object payload = 42;
if (payload is int number and > 0)
    Console.WriteLine($"4) payload is int and > 0 → {number}");
string? header = null;
Console.WriteLine($"   header is null → {header is null}, header is not null → {header is not null}");

// 5) Tuple pattern: rozhodování podle dvojice (stavový automat na jeden řádek tabulky).
static string Next(string state, string ev) => (state, ev) switch
{
    ("closed", "open") => "open",
    ("open", "close") => "closed",
    ("open" or "closed", "lock") => "locked",
    (_, _) => throw new InvalidOperationException($"invalid transition: {state} -> {ev}"),
};
Console.WriteLine($"5) closed+open → {Next("closed", "open")}, open+lock → {Next("open", "lock")}");
try { Next("locked", "open"); }
catch (InvalidOperationException e) { Console.WriteLine($"   {e.Message}"); }

// 6) Record: hodnotová rovnost, with, dekonstrukce.
var e1 = new Email("ops@example.com", "Faktura");
var e2 = e1 with { Subject = "Upomínka" };
var (_, subject) = e2;                            // Deconstruct vygenerovaný pro positional record
Console.WriteLine($"6) e1 == new Email(...) → {e1 == new Email("ops@example.com", "Faktura")}, e2 = {e2}, rozbalený subject = {subject}");

// 7) Exhaustivita: bez `_` kompilátor varuje CS8509 a za běhu letí SwitchExpressionException.
#pragma warning disable CS8509 // záměr: ukázka chybějící větve
static string NoDefault(Notification n) => n switch
{
    Email => "email",
    Sms => "sms",
};
#pragma warning restore CS8509
try { NoDefault(new Push("x", false)); }
catch (Exception ex) { Console.WriteLine($"7) {ex.GetType().Name}: {ex.Message}"); }

abstract record Notification;
record Email(string To, string Subject) : Notification;
record Sms(string Phone, string Text) : Notification;
record Push(string Title, bool Silent) : Notification;

// Výstup:
// 1) email to ops@example.com: Faktura
//    sms to +420123: Ahoj, zítr…
//    sms to +420123: OK
//    silent push
//    push: Nová zpráva
// 2) 201=success, 302=redirect, 404=not found, 422=client error, 503=server error, 99=unknown
// 3) empty | one: 7 | same ends: 1 | first=1, middle=[2,3], last=4
// 4) payload is int and > 0 → 42
//    header is null → True, header is not null → False
// 5) closed+open → open, open+lock → locked
//    invalid transition: locked -> open
// 6) e1 == new Email(...) → True, e2 = Email { To = ops@example.com, Subject = Upomínka }, rozbalený subject = Upomínka
// 7) SwitchExpressionException: Non-exhaustive switch expression failed to match its input.
// Unmatched value was Push { Title = x, Silent = False }.
