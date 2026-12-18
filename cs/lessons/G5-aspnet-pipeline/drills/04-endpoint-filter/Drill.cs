// DRILL 04 — endpoint filtry: guard a obálka (≈ Nest guard + interceptor s map(); Go: middleware kolem jednoho handleru)
//
// Napiš:
//
//   public sealed class TenantFilter : IEndpointFilter
//    - hlavička X-Tenant chybí nebo je prázdná
//        → vrať TypedResults.Problem(title: "missing X-Tenant header", statusCode: 400)
//          a next NEVOLEJ (handler neběží)
//    - jinak ulož hodnotu do ctx.HttpContext.Items["Tenant"] a vrať await next(ctx)
//
//   public sealed class EnvelopeFilter : IEndpointFilter
//    - zavolej next, výsledek:
//        IResult (NotFound, Created, Problem…) → vrať beze změny
//        cokoli jiného (objekt, pole)          → vrať new { data = result }
//
//   public static class App
//   {
//       public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
//   }
//    - GET /health → "ok"                      bez filtrů
//    - skupina /api s .AddEndpointFilter<TenantFilter>().AddEndpointFilter<EnvelopeFilter>():
//        GET /api/items    → string[] [$"{tenant}:apple", $"{tenant}:pear"]   (tenant z ctx.Items)
//        GET /api/missing  → TypedResults.NotFound()
//
//  ⚠️ Filtr vidí OBJEKT, který handler vrátil, ještě před serializací — proto obálka
//     patří sem, ne do middleware (ten má jen bajty odpovědi).
//
// Sval: public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
//       { var result = await next(ctx); return result is IResult ? result : new { data = result }; }
//
//   dotnet test lessons/G5-aspnet-pipeline/drills/04-endpoint-filter
