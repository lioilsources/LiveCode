#:package Microsoft.AspNetCore.TestHost
// Minimal API: routing, route constraints a odkud se berou parametry handleru
// (route, query, header, [AsParameters], služby). Plus JSON ven: camelCase a enum jako číslo.
// Žádný opravdový server: TestServer + HttpClient v paměti (≈ httptest v Go).
//   dotnet run lessons/G4-aspnet-basics/examples/01-routes-and-binding.cs
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;

var builder = WebApplication.CreateBuilder();
builder.WebHost.UseTestServer();             // místo Kestrelu server v paměti
builder.Logging.ClearProviders();            // čistý výstup
builder.Services.AddSingleton<Greeter>();    // služba → handler ji dostane parametrem
var app = builder.Build();

// 1) path parametr s constraintem: "abc" na {id:int} → 404 (routa vůbec nesedí)
app.MapGet("/items/{id:int}", (int id, string? q) => new { id, q, Status = OrderStatus.Shipped });
// 2) literál vyhrává nad parametrem podle specificity, ne podle pořadí registrace
app.MapGet("/items/count", () => new { count = 0 });
// 3) bez constraintu routa sedí a selže až binding: "abc" → int = 400
app.MapGet("/raw/{id}", (int id) => id);
// 4) query: bez defaultu povinný, s defaultem volitelný, `string?` volitelný
app.MapGet("/page", (int page, int size = 10) => new { page, size });
// 5) hlavička a opakovaný query parametr (?tag=a&tag=b → pole)
app.MapGet("/whoami", ([FromHeader(Name = "X-Request-Id")] string? requestId, string[] tag) =>
    new { requestId, tags = tag });
// 6) [AsParameters]: víc parametrů v jednom recordu (≈ struct pro query v Go)
app.MapGet("/search", ([AsParameters] SearchQuery query) => query);
// 7) služba z DI kontejneru: typ je registrovaný → ASP.NET ji vezme z kontejneru, ne z těla
app.MapGet("/hello/{name}", (string name, Greeter greeter) => greeter.Greet(name));

await app.StartAsync();
var client = app.GetTestClient();

async Task Show(string label, HttpRequestMessage request)
{
    var res = await client.SendAsync(request);
    var body = await res.Content.ReadAsStringAsync();
    Console.WriteLine($"{label,-34} → {(int)res.StatusCode} {(body == "" ? "(prázdné tělo)" : body)}");
}
HttpRequestMessage Get(string url) => new(HttpMethod.Get, url);

await Show("GET /items/42?q=dune", Get("/items/42?q=dune"));
await Show("GET /items/abc", Get("/items/abc"));
await Show("GET /items/count", Get("/items/count"));
await Show("GET /raw/abc", Get("/raw/abc"));
await Show("GET /page", Get("/page"));
await Show("GET /page?page=x", Get("/page?page=x"));
await Show("GET /page?Page=2", Get("/page?Page=2"));
var withHeader = Get("/whoami?tag=a&tag=b");
withHeader.Headers.Add("X-Request-Id", "req-1");
await Show("GET /whoami + X-Request-Id", withHeader);
await Show("GET /whoami", Get("/whoami"));
await Show("GET /search?q=dune&limit=5", Get("/search?q=dune&limit=5"));
await Show("GET /hello/Ada", Get("/hello/Ada"));
await Show("POST /items/42", new HttpRequestMessage(HttpMethod.Post, "/items/42"));
await Show("GET /nope", Get("/nope"));

// 🧨 Kdyby Greeter NEBYL registrovaný, ASP.NET by parametr považoval za JSON tělo.
// U GET to spadne už při startu appky:
//   InvalidOperationException: Body was inferred but the method does not allow
//   inferred body parameters. … Did you mean to register the "Body (Inferred)"
//   parameter(s) as a Service or apply the [FromServices] or [FromBody] attribute?
// U POST to projde a request pak skončí na 400/415, protože tělo nesedí.

public enum OrderStatus { New, Paid, Shipped }

public record SearchQuery(string Q, int Limit = 20, int Offset = 0);

public class Greeter
{
    public string Greet(string name) => $"Hello, {name}!";
}

// Výstup:
// GET /items/42?q=dune               → 200 {"id":42,"q":"dune","status":2}
// GET /items/abc                     → 404 (prázdné tělo)
// GET /items/count                   → 200 {"count":0}
// GET /raw/abc                       → 400 (prázdné tělo)
// GET /page                          → 400 (prázdné tělo)
// GET /page?page=x                   → 400 (prázdné tělo)
// GET /page?Page=2                   → 200 {"page":2,"size":10}
// GET /whoami + X-Request-Id         → 200 {"requestId":"req-1","tags":["a","b"]}
// GET /whoami                        → 200 {"requestId":null,"tags":[]}
// GET /search?q=dune&limit=5         → 200 {"q":"dune","limit":5,"offset":0}
// GET /hello/Ada                     → 200 Hello, Ada!
// POST /items/42                     → 405 (prázdné tělo)
// GET /nope                          → 404 (prázdné tělo)
