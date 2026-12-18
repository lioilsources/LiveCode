// HTTP vrstva: request id, autentizace, mapování chyb, obálka, routy.
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http.HttpResults;

public sealed record Envelope<T>(T Data);

public sealed record ProjectOut(string Id, string Name, string OwnerId)
{
    public static ProjectOut From(Project p) => new(p.Id, p.Name, p.OwnerId); // DeployToken sem nepatří
}

public sealed record ProjectCreate([Required] string Name);

public sealed class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext ctx, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException domain) return false;      // neznámá → default 500
        var status = domain switch
        {
            NotFoundException => StatusCodes.Status404NotFound,
            AccessDeniedException => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status400BadRequest,
        };
        ctx.Response.StatusCode = status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = ctx,
            Exception = exception,
            ProblemDetails =
            {
                Status = status,
                Detail = domain.Message,
                Extensions = { ["code"] = domain.Code },
            },
        });
    }
}

public static class App
{
    const string RequestIdKey = "RequestId";

    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddSingleton<IProjectService, ProjectService>(); // stav patří appce → čerstvá app = čerstvý stav
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = ctx =>
            ctx.ProblemDetails.Extensions["requestId"] = ctx.HttpContext.Items[RequestIdKey]);
        builder.Services.AddExceptionHandler<DomainExceptionHandler>();
        builder.Services.AddAuthentication(ApiKeys.SchemeName)
            .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, ApiKeyHandler>(ApiKeys.SchemeName, null);
        builder.Services.AddAuthorization();

        configure?.Invoke(builder); // až po defaultech: registrace z testu vyhraje
        var app = builder.Build();

        app.Use(async (ctx, next) =>                                     // vnější: vidí každou odpověď
        {
            var rid = ctx.Request.Headers["X-Request-Id"].FirstOrDefault() ?? Guid.NewGuid().ToString("N");
            ctx.Items[RequestIdKey] = rid;
            ctx.Response.OnStarting(() =>                                 // přežije Response.Clear() v exception handleru
            {
                ctx.Response.Headers["X-Request-Id"] = rid;
                return Task.CompletedTask;
            });
            await next(ctx);
        });
        app.UseExceptionHandler();
        app.UseStatusCodePages();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapGet("/health", () => new { status = "ok" });

        var api = app.MapGroup("").RequireAuthorization();
        api.MapGet("/me", GetMe);
        var projects = api.MapGroup("/projects");
        projects.MapGet("/", ListProjects);
        projects.MapGet("/{projectId}", GetProject);
        projects.MapPost("/", CreateProject);
        return app;
    }

    static Ok<Envelope<User>> GetMe(ClaimsPrincipal user) => TypedResults.Ok(new Envelope<User>(user.ToUser()));

    static Ok<Envelope<ProjectOut[]>> ListProjects(ClaimsPrincipal user, IProjectService projects) =>
        TypedResults.Ok(new Envelope<ProjectOut[]>([.. projects.ListFor(user.ToUser().Id).Select(ProjectOut.From)]));

    static Ok<Envelope<ProjectOut>> GetProject(string projectId, ClaimsPrincipal user, IProjectService projects) =>
        TypedResults.Ok(new Envelope<ProjectOut>(ProjectOut.From(projects.GetFor(user.ToUser().Id, projectId))));

    static Created<Envelope<ProjectOut>> CreateProject(ProjectCreate body, ClaimsPrincipal user, IProjectService projects)
    {
        var project = projects.Create(user.ToUser().Id, body.Name);
        return TypedResults.Created($"/projects/{project.Id}", new Envelope<ProjectOut>(ProjectOut.From(project)));
    }
}
