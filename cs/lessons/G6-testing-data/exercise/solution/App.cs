// HTTP vrstva: továrna appky, DI, tenké endpointy, překlad doménových výjimek na status kódy.

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

public static class App
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.Services.AddValidation();
        builder.Services.AddProblemDetails();

        // SQLite :memory: žije, dokud je otevřené spojení → jedno na appku (singleton, uklidí ho kontejner).
        // V produkci by tu byl connection string z konfigurace a migrace místo EnsureCreated.
        builder.Services.AddSingleton(_ =>
        {
            var connection = new SqliteConnection("DataSource=:memory:");
            connection.Open();
            return connection;
        });
        builder.Services.AddDbContext<UsersDb>((sp, o) => o.UseSqlite(sp.GetRequiredService<SqliteConnection>()));
        builder.Services.AddScoped<IUserRepository, EfUserRepository>();
        builder.Services.AddScoped<UserService>();

        configure?.Invoke(builder);   // AŽ po výchozích registracích: test tak vymění repozitář

        var app = builder.Build();

        using (var scope = app.Services.CreateScope())
            scope.ServiceProvider.GetRequiredService<UsersDb>().Database.EnsureCreated();

        // jedno místo, které zná status kódy doménových chyb (≈ FastAPI add_exception_handler)
        app.Use(async (ctx, next) =>
        {
            try
            {
                await next(ctx);
            }
            catch (UserNotFoundException e)
            {
                await Results.Problem(detail: e.Message, statusCode: StatusCodes.Status404NotFound).ExecuteAsync(ctx);
            }
            catch (EmailTakenException e)
            {
                await Results.Problem(detail: e.Message, statusCode: StatusCodes.Status409Conflict).ExecuteAsync(ctx);
            }
        });

        var users = app.MapGroup("/users");

        users.MapGet("", ([AsParameters] ListUsersQuery query, UserService service, CancellationToken ct) =>
            service.ListUsersAsync(query, ct));

        users.MapGet("/{id:int}", (int id, UserService service, CancellationToken ct) =>
            service.GetUserAsync(id, ct));

        users.MapPost("", async Task<Created<UserDto>> (CreateUserRequest body, UserService service, CancellationToken ct) =>
        {
            var user = await service.CreateUserAsync(body, ct);
            return TypedResults.Created($"/users/{user.Id}", user);
        });

        return app;
    }
}
