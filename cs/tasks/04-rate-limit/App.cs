// Task 04 — aplikace. Připravené, neměň.

public static class App
{
    public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Services.AddProblemDetails();
        builder.Services.AddOptions<RateLimitOptions>(); // defaulty z třídy; test je přepíše přes Configure
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<FixedWindowLimiter>();

        // Až PO výchozích registracích: poslední registrace vyhrává, test tak přebije hodiny.
        configure?.Invoke(builder);

        var app = builder.Build();

        app.MapGet("/ping", () => "pong").AddEndpointFilter<RateLimitFilter>();
        app.MapGet("/health", () => "ok"); // bez limitu

        return app;
    }
}
