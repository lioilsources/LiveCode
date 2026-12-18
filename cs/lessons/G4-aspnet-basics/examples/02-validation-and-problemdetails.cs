#:package Microsoft.AspNetCore.TestHost
// Validace v .NET 10 (AddValidation + DataAnnotations na recordech), ProblemDetails
// a JSON vstup: co projde, co je 400 s tělem a co 400 bez těla.
// Na konci pro čtení: [ApiController] a jeho automatická 400.
//   dotnet run lessons/G4-aspnet-basics/examples/02-validation-and-problemdetails.cs
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;

HttpContent Json(string s) => new StringContent(s, Encoding.UTF8, "application/json");

async Task Show(HttpClient client, string label, HttpMethod method, string url, string? json = null)
{
    var res = await client.SendAsync(new HttpRequestMessage(method, url) { Content = json is null ? null : Json(json) });
    var body = await res.Content.ReadAsStringAsync();
    body = System.Text.RegularExpressions.Regex.Replace(body, ",\"traceId\":\"[^\"]+\"", "");  // traceId je pokaždé jiné
    Console.WriteLine($"  {label,-30} → {(int)res.StatusCode} {(body == "" ? "(prázdné tělo)" : body)}");
}

WebApplication Build(bool statusCodePages)
{
    var builder = WebApplication.CreateBuilder();
    builder.WebHost.UseTestServer();
    builder.Logging.ClearProviders();
    builder.Services.AddValidation();       // .NET 10: validace DataAnnotations pro minimal API
    builder.Services.AddProblemDetails();   // chyby ve tvaru RFC 9457 (application/problem+json)
    builder.Services.AddControllers();      // jen kvůli ukázce [ApiController] na konci
    var app = builder.Build();
    if (statusCodePages)
    {
        app.UseExceptionHandler();          // výjimka → 500 ProblemDetails
        app.UseStatusCodePages();           // prázdná 4xx/5xx → ProblemDetails tělo
    }
    app.MapPost("/books", (BookCreate book) => TypedResults.Created("/books/1", book));
    app.MapPost("/internal", (InternalBook book) => TypedResults.Ok(book));
    app.MapPost("/strict", (StrictBook book) => TypedResults.Ok(book));
    app.MapPost("/signup", (Signup s) => TypedResults.Ok(s.Email));
    app.MapGet("/manual", () => TypedResults.ValidationProblem(new Dictionary<string, string[]>
    {
        ["isbn"] = ["isbn already exists"],
    }));
    app.MapGet("/conflict", () => TypedResults.Problem(detail: "isbn 978 already exists", statusCode: 409));
    app.MapGet("/boom", IResult () => throw new InvalidOperationException("internal detail: db timeout on node 7"));
    app.MapControllers();
    return app;
}

Console.WriteLine("1) AddValidation + AddProblemDetails:");
await using (var app = Build(statusCodePages: false))
{
    await app.StartAsync();
    var c = app.GetTestClient();
    await Show(c, "POST /books ok", HttpMethod.Post, "/books", """{"title":"Dune","year":1965}""");
    await Show(c, "POST /books neplatné", HttpMethod.Post, "/books", """{"title":"","year":3000}""");
    await Show(c, "POST /books bez title", HttpMethod.Post, "/books", """{"year":1965}""");
    await Show(c, "POST /books PascalCase klíče", HttpMethod.Post, "/books", """{"Title":"Dune","YEAR":1965}""");
    await Show(c, "POST /books year jako string", HttpMethod.Post, "/books", """{"title":"Dune","year":"1965"}""");
    await Show(c, "POST /books pole navíc", HttpMethod.Post, "/books", """{"title":"Dune","year":1965,"id":5}""");
    await Show(c, "POST /strict pole navíc", HttpMethod.Post, "/strict", """{"title":"Dune","id":5}""");
    await Show(c, "POST /books rozbitý JSON", HttpMethod.Post, "/books", """{"title":""");
    await Show(c, "POST /books bez těla", HttpMethod.Post, "/books");
    await Show(c, "POST /internal neplatné 🧨", HttpMethod.Post, "/internal", """{"title":"","year":3000}""");
    await Show(c, "POST /signup hesla nesedí", HttpMethod.Post, "/signup",
        """{"email":"a@b.cz","password":"12345678","passwordAgain":"1234"}""");
    await Show(c, "GET /manual", HttpMethod.Get, "/manual");
    await Show(c, "GET /conflict", HttpMethod.Get, "/conflict");
    // Bez exception handleru TestServer neošetřenou výjimku pošle až do testu
    // (Kestrel by klientovi vrátil holou 500). Viz část 2.
    try { await Show(c, "GET /boom", HttpMethod.Get, "/boom"); }
    catch (InvalidOperationException e) { Console.WriteLine($"  {"GET /boom",-30} → výjimka až v testu: {e.Message}"); }
}

Console.WriteLine("2) + UseExceptionHandler + UseStatusCodePages:");
await using (var app = Build(statusCodePages: true))
{
    await app.StartAsync();
    var c = app.GetTestClient();
    await Show(c, "POST /books rozbitý JSON", HttpMethod.Post, "/books", """{"title":""");
    await Show(c, "GET /nope", HttpMethod.Get, "/nope");
    await Show(c, "GET /boom", HttpMethod.Get, "/boom");
}

Console.WriteLine("3) [ApiController] (controller, jen na čtení):");
await using (var app = Build(statusCodePages: false))
{
    await app.StartAsync();
    var c = app.GetTestClient();
    await Show(c, "POST /api/users neplatné", HttpMethod.Post, "/api/users", """{"name":""}""");
    await Show(c, "POST /api/users ok", HttpMethod.Post, "/api/users", """{"name":"Ada"}""");
    await Show(c, "GET /api/users/7", HttpMethod.Get, "/api/users/7");
}

// ⚠️ Validované typy musí být PUBLIC. Source generator AddValidation interní typy
// přeskočí a nic nehlásí: viz /internal → 200 s nevalidními daty.
public record BookCreate(
    [Required, StringLength(200, MinimumLength = 1)] string Title,
    [Range(1450, 2100)] int Year);

record InternalBook([Required] string Title, [Range(1450, 2100)] int Year);  // internal!

// ≈ Pydantic extra="forbid": neznámé pole = chyba deserializace → 400
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record StrictBook(string Title);

// Pravidlo přes víc polí: IValidatableObject (≈ @model_validator)
public record Signup(
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password,
    string PasswordAgain) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Password != PasswordAgain)
            yield return new ValidationResult("passwords do not match", [nameof(PasswordAgain)]);
    }
}

public record UserCreate([Required, MinLength(1)] string Name);

// Controller: atributy místo Map*, model binding a validace přes [ApiController].
[ApiController]
[Route("api/users")]
public class UsersController : ControllerBase
{
    [HttpGet("{id:int}")]
    public ActionResult<UserCreate> Get(int id) => id == 7 ? new UserCreate("Ada") : NotFound();

    [HttpPost]
    public IActionResult Create(UserCreate user) => CreatedAtAction(nameof(Get), new { id = 7 }, user);
}

// Výstup:
// 1) AddValidation + AddProblemDetails:
//   POST /books ok                 → 201 {"title":"Dune","year":1965}
//   POST /books neplatné           → 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"Title":["The Title field is required."],"Year":["The field Year must be between 1450 and 2100."]}}
//   POST /books bez title          → 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"Title":["The Title field is required."]}}
//   POST /books PascalCase klíče   → 201 {"title":"Dune","year":1965}
//   POST /books year jako string   → 201 {"title":"Dune","year":1965}
//   POST /books pole navíc         → 201 {"title":"Dune","year":1965}
//   POST /strict pole navíc        → 400 (prázdné tělo)
//   POST /books rozbitý JSON       → 400 (prázdné tělo)
//   POST /books bez těla           → 400 (prázdné tělo)
//   POST /internal neplatné 🧨     → 200 {"title":"","year":3000}
//   POST /signup hesla nesedí      → 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"PasswordAgain":["passwords do not match"]}}
//   GET /manual                    → 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"isbn":["isbn already exists"]}}
//   GET /conflict                  → 409 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.10","title":"Conflict","status":409,"detail":"isbn 978 already exists"}
//   GET /boom                      → výjimka až v testu: internal detail: db timeout on node 7
// 2) + UseExceptionHandler + UseStatusCodePages:
//   POST /books rozbitý JSON       → 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"Bad Request","status":400}
//   GET /nope                      → 404 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.5","title":"Not Found","status":404}
//   GET /boom                      → 500 {"type":"https://tools.ietf.org/html/rfc9110#section-15.6.1","title":"An error occurred while processing your request.","status":500}
// 3) [ApiController] (controller, jen na čtení):
//   POST /api/users neplatné       → 400 {"type":"https://tools.ietf.org/html/rfc9110#section-15.5.1","title":"One or more validation errors occurred.","status":400,"errors":{"Name":["The Name field is required.","The field Name must be a string or array type with a minimum length of '1'."]}}
//   POST /api/users ok             → 201 {"name":"Ada"}
//   GET /api/users/7               → 200 {"name":"Ada"}
