// HTTP vrstva: request id, autentizace, mapování chyb, obálka, routy.
//
// Všechno označené TODO píšeš ty. Errors.cs a Projects.cs jsou hotové a nemění se,
// v Auth.cs chybí ApiKeyHandler a ToUser.
using System.Security.Claims;

// TODO 1 — DTO (veřejné typy, jinak je validace přeskočí):
//   record Envelope<T>(T Data)
//   record ProjectOut(string Id, string Name, string OwnerId)       BEZ DeployToken
//   record ProjectCreate(string Name)                               Name povinné ([Required])
//
// TODO 2 — IExceptionHandler pro DomainException:
//   NotFoundException → 404, AccessDeniedException → 403
//   ProblemDetails: Status, Detail = message, extension "code" = exception.Code
//   jiná výjimka → false (default 500 bez textu výjimky)

public static class App
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<IProjectService, ProjectService>(); // stav patří appce → čerstvá app = čerstvý stav

        // TODO 3 — služby: AddValidation, AddProblemDetails (CustomizeProblemDetails přidá
        //   "requestId" KAŽDÉMU ProblemDetails), exception handler, autentizace schématem
        //   ApiKeys.SchemeName s ApiKeyHandler, AddAuthorization

        configure?.Invoke(builder); // až po defaultech: registrace z testu vyhraje
        var app = builder.Build();

        // TODO 4 — pipeline (pořadí = pořadí průchodu):
        //   request id: X-Request-Id převezmi nebo vygeneruj (Guid "N"), ulož do
        //     ctx.Items["RequestId"] a vrať v hlavičce KAŽDÉ odpovědi (i 401, 404, 500)
        //   UseExceptionHandler, UseStatusCodePages, autentizace, autorizace
        //
        // TODO 5 — routy:
        //   GET  /health                 → { "status": "ok" }                 veřejné, bez obálky
        //   a skupina s RequireAuthorization() na JEDNOM místě:
        //   GET  /me                     → Envelope<User>
        //   GET  /projects               → Envelope<ProjectOut[]>             jen projekty přihlášeného
        //   GET  /projects/{projectId}   → Envelope<ProjectOut>
        //   POST /projects               → 201 Envelope<ProjectOut>, Location /projects/{id}
        return app;
    }

    // Kostry handlerů — namapuj je a doplň. Uživatel přijde jako ClaimsPrincipal parametr.
    static IResult GetMe(ClaimsPrincipal user) => throw new NotImplementedException("TODO");
    static IResult ListProjects(ClaimsPrincipal user, IProjectService projects) => throw new NotImplementedException("TODO");
    static IResult GetProject(string projectId, ClaimsPrincipal user, IProjectService projects) => throw new NotImplementedException("TODO");
}
