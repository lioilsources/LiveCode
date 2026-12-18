// HTTP vrstva: továrna appky, DI, tenké endpointy, překlad doménových výjimek na status kódy.

public static class App
{
    // TODO, v tomhle pořadí:
    //   1. builder: AddValidation(), AddProblemDetails(), Logging.ClearProviders()
    //   2. SqliteConnection("DataSource=:memory:") jako singleton z továrny (otevřený; :memory: žije se spojením),
    //      AddDbContext<UsersDb>((sp, o) => o.UseSqlite(sp.GetRequiredService<SqliteConnection>())),
    //      IUserRepository → EfUserRepository (scoped), UserService (scoped)
    //   3. configure?.Invoke(builder)  — AŽ PO registracích: test tak vymění repozitář
    //   4. app = builder.Build(); ve scope zavolej Database.EnsureCreated()
    //   5. jedno místo pro chyby (app.Use + try/catch nebo exception handler):
    //      UserNotFoundException → 404, EmailTakenException → 409, obojí ProblemDetails s detail = e.Message
    //      (Results.Problem(detail: …, statusCode: …).ExecuteAsync(ctx))
    //   6. GET  /users          [AsParameters] ListUsersQuery → service.ListUsersAsync
    //      GET  /users/{id:int} → service.GetUserAsync
    //      POST /users          CreateUserRequest → 201 + Location /users/{id} (TypedResults.Created)
    //
    // Kostra vrací appku bez endpointů: testy padají na 404 a NotImplementedException, ne na kompilaci.
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();

        configure?.Invoke(builder);

        var app = builder.Build();
        return app;
    }
}
