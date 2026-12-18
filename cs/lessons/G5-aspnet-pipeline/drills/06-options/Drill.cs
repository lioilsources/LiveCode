// DRILL 06 — options pattern: bind, validace, fail fast při startu (≈ Go: envconfig.Process v main() + validate())
//
// Napiš:
//
//   public sealed class PagingOptions
//   {
//       public const string Section = "Paging";
//       [Range(1, 100)]  public int DefaultPageSize { get; set; } = 20;
//       [Range(1, 1000)] public int MaxPageSize { get; set; } = 100;
//   }
//
//   public static class App
//   {
//       public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
//   }
//    - configure(builder) hned po CreateBuilder() (test v něm přidá konfiguraci)
//    - builder.Services.AddOptions<PagingOptions>()
//          .BindConfiguration(PagingOptions.Section)
//          .ValidateDataAnnotations()
//          .Validate(o => o.DefaultPageSize <= o.MaxPageSize, "DefaultPageSize must be <= MaxPageSize")
//          .ValidateOnStart();
//    - GET /items?pageSize=N  (int? pageSize, IOptions<PagingOptions> options)
//        → { "pageSize": Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize) }
//
//  ⚠️ Špatná konfigurace má shodit app.StartAsync(), ne první request.
//     Bez ValidateOnStart se validuje až při prvním .Value.
//
// Sval: using System.ComponentModel.DataAnnotations; using Microsoft.Extensions.Options;
//       v env proměnné je ':' → '__' (Paging__MaxPageSize=50)
//
//   dotnet test lessons/G5-aspnet-pipeline/drills/06-options
