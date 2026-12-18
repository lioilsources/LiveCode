#:package Microsoft.AspNetCore.TestHost
// CRUD v paměti od začátku do konce: DTO s validací → service (singleton, zámek)
// → endpoint modul přes MapGroup → TypedResults. Tvar, který chceš umět napsat za 30 minut.
//   dotnet run lessons/G4-aspnet-basics/examples/04-crud-in-memory.cs
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.TestHost;

await using var app = App.Build(b => b.WebHost.UseTestServer());
await app.StartAsync();
var client = app.GetTestClient();

async Task Call(HttpMethod method, string url, string? json = null)
{
    var request = new HttpRequestMessage(method, url)
    {
        Content = json is null ? null : new StringContent(json, Encoding.UTF8, "application/json"),
    };
    var res = await client.SendAsync(request);
    var body = System.Text.RegularExpressions.Regex.Replace(
        await res.Content.ReadAsStringAsync(), ",\"traceId\":\"[^\"]+\"", "");
    var location = res.Headers.Location is { } loc ? $" Location: {loc}" : "";
    Console.WriteLine($"{method,-6} {url,-27} → {(int)res.StatusCode}{location} {body}");
}

await Call(HttpMethod.Post, "/products", """{"sku":"MUG-001","name":"Mug","priceCents":900}""");
await Call(HttpMethod.Post, "/products", """{"sku":"MUG-001","name":"Mug again","priceCents":900}""");
await Call(HttpMethod.Post, "/products", """{"sku":"PEN-002","name":"Pen","priceCents":250,"tags":["office"]}""");
await Call(HttpMethod.Post, "/products", """{"sku":"bad","name":"","priceCents":0}""");
await Call(HttpMethod.Get, "/products?maxPriceCents=500");
await Call(HttpMethod.Patch, "/products/1", """{"priceCents":750}""");
await Call(HttpMethod.Patch, "/products/1", """{"id":5}""");
await Call(HttpMethod.Delete, "/products/1");
await Call(HttpMethod.Get, "/products/1");
await Call(HttpMethod.Get, "/products/abc");
await Call(HttpMethod.Get, "/products");

// ---------------------------------------------------------------- DTO ---------
// Vstupní recordy musí být public, jinak je AddValidation tiše přeskočí.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]   // pole navíc → 400
public record ProductCreate(
    [Required, RegularExpression(@"^[A-Z]{3}-\d{3}$")] string Sku,
    [Required, StringLength(100, MinimumLength = 1)] string Name,
    [Range(1, int.MaxValue)] int PriceCents,
    List<string>? Tags = null);

// PATCH: null = „neposláno". C# record neodliší chybějící pole od explicitního null.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record ProductUpdate(
    [StringLength(100, MinimumLength = 1)] string? Name = null,
    [Range(1, int.MaxValue)] int? PriceCents = null,
    List<string>? Tags = null);

public record Product(int Id, string Sku, string Name, int PriceCents, List<string> Tags);

// ------------------------------------------------------------ service ---------
public class SkuConflictException(string sku) : Exception($"sku {sku} already exists");

public class ProductService
{
    readonly Dictionary<int, Product> _items = [];
    readonly Lock _lock = new();   // singleton + souběžné requesty na thread poolu → zámek
    int _nextId = 1;               // ne Count + 1: po smazání by se id vrátilo

    public List<Product> FindAll(int? maxPriceCents)
    {
        lock (_lock)
            return [.. _items.Values
                .Where(p => maxPriceCents is null || p.PriceCents <= maxPriceCents)
                .OrderBy(p => p.Id)];   // Dictionary pořadí negarantuje
    }

    public Product? Find(int id)
    {
        lock (_lock) return _items.GetValueOrDefault(id);
    }

    public Product Create(ProductCreate data)
    {
        lock (_lock)
        {
            if (_items.Values.Any(p => p.Sku == data.Sku)) throw new SkuConflictException(data.Sku);
            var product = new Product(_nextId++, data.Sku, data.Name, data.PriceCents, data.Tags ?? []);
            _items[product.Id] = product;
            return product;
        }
    }

    public Product? Update(int id, ProductUpdate patch)
    {
        lock (_lock)
        {
            if (!_items.TryGetValue(id, out var current)) return null;
            var updated = current with
            {
                Name = patch.Name ?? current.Name,              // null = nech, jak to je
                PriceCents = patch.PriceCents ?? current.PriceCents,
                Tags = patch.Tags ?? current.Tags,
            };
            _items[id] = updated;
            return updated;
        }
    }

    public bool Remove(int id)
    {
        lock (_lock) return _items.Remove(id);
    }
}

// ---------------------------------------------------------- endpoints ---------
// Endpoint modul: extension metoda nad IEndpointRouteBuilder (≈ Nest controller, APIRouter).
public static class ProductEndpoints
{
    public static RouteGroupBuilder MapProducts(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/products").WithTags("products");
        group.MapGet("", List);
        group.MapGet("/{id:int}", Get);
        group.MapPost("", Create);
        group.MapPatch("/{id:int}", Update);
        group.MapDelete("/{id:int}", Delete);
        return group;
    }

    static Ok<List<Product>> List(int? maxPriceCents, ProductService service) =>
        TypedResults.Ok(service.FindAll(maxPriceCents));

    static Results<Ok<Product>, ProblemHttpResult> Get(int id, ProductService service) =>
        service.Find(id) is { } product ? TypedResults.Ok(product) : NotFound(id);

    static Results<Created<Product>, ProblemHttpResult> Create(ProductCreate data, ProductService service)
    {
        try
        {
            var product = service.Create(data);
            return TypedResults.Created($"/products/{product.Id}", product);
        }
        catch (SkuConflictException e)
        {
            return TypedResults.Problem(e.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    static Results<Ok<Product>, ProblemHttpResult> Update(int id, ProductUpdate patch, ProductService service) =>
        service.Update(id, patch) is { } product ? TypedResults.Ok(product) : NotFound(id);

    static Results<NoContent, ProblemHttpResult> Delete(int id, ProductService service) =>
        service.Remove(id) ? TypedResults.NoContent() : NotFound(id);

    static ProblemHttpResult NotFound(int id) =>
        TypedResults.Problem($"product {id} not found", statusCode: StatusCodes.Status404NotFound);
}

// --------------------------------------------------------------- app ----------
public static class App
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();
        builder.Services.AddSingleton<ProductService>();   // ne AddScoped: data by zmizela po requestu
        configure?.Invoke(builder);                        // test: TestServer, náhrada služeb
        var app = builder.Build();
        app.UseStatusCodePages();                          // i prázdné 400/404 dostanou ProblemDetails
        app.MapProducts();
        return app;
    }
}

// Výstup:
// POST   /products                   → 201 Location: /products/1 {"id":1,"sku":"MUG-001","name":"Mug","priceCents":900,"tags":[]}
// POST   /products                   → 409 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.10","title":"Conflict","status":409,"detail":"sku MUG-001 already exists"}
// POST   /products                   → 201 Location: /products/2 {"id":2,"sku":"PEN-002","name":"Pen","priceCents":250,"tags":["office"]}
// POST   /products                   → 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"Sku":["The field Sku must match the regular expression '^[A-Z]{3}-\\d{3}$'."],"Name":["The Name field is required."],"PriceCents":["The field PriceCents must be between 1 and 2147483647."]}}
// GET    /products?maxPriceCents=500 → 200 [{"id":2,"sku":"PEN-002","name":"Pen","priceCents":250,"tags":["office"]}]
// PATCH  /products/1                 → 200 {"id":1,"sku":"MUG-001","name":"Mug","priceCents":750,"tags":[]}
// PATCH  /products/1                 → 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"Bad Request","status":400}
// DELETE /products/1                 → 204
// GET    /products/1                 → 404 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.5","title":"Not Found","status":404,"detail":"product 1 not found"}
// GET    /products/abc               → 404 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.5","title":"Not Found","status":404}
// GET    /products                   → 200 [{"id":2,"sku":"PEN-002","name":"Pen","priceCents":250,"tags":["office"]}]
