# G4 drills — minimal API tvar do prstů

> Ne na pochopení, ale na **psaní**. Každý `Drill.cs` je prázdný (jen zadání
> v komentáři) a má test. Cíl: napsat `App.Build`, routu, DTO s validací, službu
> se správným lifetimem a `TypedResults` **bez přemýšlení nad syntaxí**, aby na
> pohovoru zbyla hlava na doménu.

## Jak drilovat

1. Otevři `Drill.cs`. Je **prázdný** (jen zadání).
2. Napiš řešení bez koukání do LESSON.md a examples.
3. `dotnet test lessons/G4-aspnet-basics/drills/01-route-basics`. Dokud chybí
   typy, které test používá, hlásí build `CS0103: The name 'App' does not exist`.
   To je záměr.
4. Po všech šesti obsah smaž a jeď znovu. Cíl: každý do 4 minut, třetí kolo naslepo.

```bash
cd cs
dotnet test lessons/G4-aspnet-basics/drills/02-service-lifetime   # jeden
bin/test lessons/G4-aspnet-basics/drills                         # všechny
```

| # | Drill | Sval | Go obdoba |
|---|---|---|---|
| 01 | route-basics | `App.Build` továrna, `MapGet`, `{id:int}`, volitelný query, anonymní objekt → JSON | `mux.HandleFunc("GET /items/{id}", h)` + `r.PathValue` + `strconv.Atoi` |
| 02 | service-lifetime | `AddSingleton<ICounter, Counter>()`, `AddScoped`, služba parametrem handleru, náhrada přes `configure`, `ValidateScopes` | struct předaný handleru v `main()`, `sync/atomic` |
| 03 | params-binding | `[AsParameters]` record, `[FromHeader]`, `[Range]`, `[AllowedValues]`, defaulty | `r.URL.Query().Get(...)` + ruční `if` na každý parametr |
| 04 | dto-validation | public record + DataAnnotations, `AddValidation()`, `JsonUnmappedMemberHandling.Disallow`, výstupní DTO bez hesla | struct s `json` tagy + `DisallowUnknownFields` + ruční validace |
| 05 | typed-results | `Results<Created<T>, ProblemHttpResult>`, `TypedResults.Problem(…, statusCode: 404)`, `NoContent` | `http.Error(w, msg, 404)`, `w.WriteHeader(204)` |
| 06 | route-group | `MapGroup("/api/todos").WithTags(…)`, extension metoda `MapTodos`, static handlery | subrouter s prefixem, `func RegisterTodos(mux *http.ServeMux)` |

## Proč všude `App.Build(configure)`

Test si každou appku staví sám a čerstvou: `App.Build(b => b.WebHost.UseTestServer())`,
`StartAsync`, `GetTestClient()`. Stav (počítadlo, poznámky, todos) žije v **singletonu
z DI té appky**, ne ve `static` poli, takže si testy navzájem nevidí do dat. Druhé
použití `configure`: test do něj zaregistruje fake (`b.Services.AddSingleton<ICounter>(fake)`)
a protože se `configure` volá **po** tvých registracích, vyhraje (poslední registrace
vyhrává při resolve jedné služby).

Go obdoba: `newServer(deps)` v každém testu místo globálního `var store = map[...]`.

## 6 tvarů, které chceš mít v prstech

Přečti jednou, zavři, piš.

```csharp
// 1) Továrna appky: builder → služby → configure → Build → endpointy
public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
{
    var builder = WebApplication.CreateBuilder();
    builder.Services.AddValidation();
    builder.Services.AddProblemDetails();
    builder.Services.AddSingleton<XStore>();
    configure?.Invoke(builder);
    var app = builder.Build();
    app.MapXs();
    return app;
}

// 2) Routa: parametry podle jména a typu (route, query, služba)
app.MapGet("/items/{id:int}", (int id, string? q, XStore store) => new { id, q });

// 3) Query v recordu s validací
public record SearchQuery(
    [StringLength(50, MinimumLength = 2)] string Q,
    [Range(1, 100)] int Limit = 20,
    [FromHeader(Name = "X-Request-Id")] string? RequestId = null);
app.MapGet("/search", ([AsParameters] SearchQuery query) => query);

// 4) Vstupní DTO: public, DataAnnotations, pole navíc = 400
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public record XCreate([Required, StringLength(100, MinimumLength = 1)] string Name, [Range(0, 999)] int Qty);

// 5) Union návratový typ + ProblemDetails
static Results<Ok<X>, ProblemHttpResult> Get(int id, XStore store) =>
    store.Find(id) is { } x
        ? TypedResults.Ok(x)
        : TypedResults.Problem($"x {id} not found", statusCode: StatusCodes.Status404NotFound);

// 6) Endpoint modul
public static RouteGroupBuilder MapXs(this IEndpointRouteBuilder app)
{
    var group = app.MapGroup("/xs").WithTags("xs");
    group.MapGet("/{id:int}", Get);
    group.MapPost("", Create);   // "" → /xs ; Created($"/xs/{x.Id}", x)
    return group;
}
```

Testy v drillech jsou zároveň vzor testu přes TestServer (čerstvá appka v
`IAsyncLifetime`, náhrada služby přes `configure`, fake místo mocku). V G6 je
budeš psát sám.
