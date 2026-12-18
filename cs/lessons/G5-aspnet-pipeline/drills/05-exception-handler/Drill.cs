// DRILL 05 — doménové výjimky → ProblemDetails na jednom místě (≈ Go: errors.As + switch v jednom writeError)
//
// Napiš:
//
//   public sealed class NotFoundException(string message) : Exception(message);
//   public sealed class ConflictException(string message) : Exception(message);
//
//   public sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
//    - TryHandleAsync: NotFoundException → 404, ConflictException → 409
//        ctx.Response.StatusCode = status;
//        return await problems.TryWriteAsync(new ProblemDetailsContext
//            { HttpContext = ctx, Exception = ex, ProblemDetails = { Status = status, Detail = ex.Message } });
//    - jiná výjimka → return false (postará se default: 500 bez textu výjimky)
//
//   public static class App
//   {
//       public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
//   }
//    - služby: AddProblemDetails(), AddExceptionHandler<DomainExceptionHandler>()
//    - pipeline: UseExceptionHandler(), UseStatusCodePages()
//    - routy (handlery, které jen hází, potřebují explicitní návratový typ):
//        GET  /items/{id:int} → id == 1 ? { "id": 1, "name": "apple" } : throw new NotFoundException($"item {id} not found")
//        POST /items/{id:int} → throw new ConflictException($"item {id} already exists")
//        GET  /boom           → throw new InvalidOperationException("db password=hunter2")
//
//  ⚠️ UseExceptionHandler() bez AddProblemDetails() shodí start appky.
//  ⚠️ Text neznámé výjimky nesmí ven (heslo v message!).
//
// Sval: usings Microsoft.AspNetCore.Diagnostics (IExceptionHandler), Microsoft.AspNetCore.Http (ProblemDetailsContext)
//       int? status = ex switch { NotFoundException => 404, ConflictException => 409, _ => null };
//
//   dotnet test lessons/G5-aspnet-pipeline/drills/05-exception-handler
