// EXAMPLE 03b — WebApplicationFactory<Program>: spustí SKUTEČNÝ Program.cs na TestServeru
//               a dovolí přepsat služby přes ConfigureTestServices
//
//   dotnet test lessons/G6-testing-data/examples/03-api-tests-wafactory/TodoApi.Tests
//
// Balíček Microsoft.AspNetCore.Mvc.Testing + ProjectReference na TodoApi. Factory najde vstupní bod
// Program, pustí ho, v okamžiku builder.Build() host odchytí a místo Kestrelu dá TestServer.
// Obdoba Nest `Test.createTestingModule(...).overrideProvider(...)` nad celým AppModule.

using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Time.Testing;

// 1) Nejprostší: factory jako IClassFixture → jeden host pro celou třídu (start je drahý).
public class TodoApiSmokeTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact]
    public async Task Get_SeededTodo_FromRealProgram()
    {
        var client = factory.CreateClient();   // HttpClient na TestServer, BaseAddress http://localhost

        var todo = await client.GetFromJsonAsync<TodoItem>("/todos/1");

        Assert.Equal(new TodoItem(1, "seeded in production code"), todo);
    }

    [Fact]
    public async Task Get_Unknown_Is404()
    {
        var res = await factory.CreateClient().GetAsync("/todos/42");

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
}

// 2) Výměna služeb pro jeden test: WithWebHostBuilder vyrobí odvozenou factory (nový host).
public class TodoApiOverrideTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private sealed class StubStore : ITodoStore
    {
        public TodoItem? Get(int id) => id == 7 ? new TodoItem(7, "from the stub") : null;
    }

    [Fact]
    public async Task Get_UsesTheOverriddenStore()
    {
        using var custom = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            // ConfigureTestServices běží PO registracích z Program.cs → poslední registrace vyhrává
            services.AddSingleton<ITodoStore, StubStore>();
        }));

        var todo = await custom.CreateClient().GetFromJsonAsync<TodoItem>("/todos/7");

        Assert.Equal(new TodoItem(7, "from the stub"), todo);
    }

    [Fact]
    public async Task Now_UsesTheFakeClock()
    {
        var fake = new FakeTimeProvider(new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero));
        using var custom = factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(fake)));

        var now = await custom.CreateClient().GetFromJsonAsync<Now>("/now");

        Assert.Equal(new Now(fake.GetUtcNow()), now);
    }
}

// 3) Vlastní factory: společné nastavení všech testů na jednom místě (prostředí, fake služby, DB).
public sealed class TodoApiFactory : WebApplicationFactory<Program>
{
    public FakeTimeProvider Time { get; } = new(new DateTimeOffset(2030, 1, 1, 9, 0, 0, TimeSpan.Zero));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");   // appsettings.Testing.json, žádné dev-only middleware
        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Time));
    }
}

public class TodoApiCustomFactoryTests(TodoApiFactory factory) : IClassFixture<TodoApiFactory>
{
    [Fact]
    public async Task Now_ComesFromTheFactoryClock()
    {
        var now = await factory.CreateClient().GetFromJsonAsync<Now>("/now");

        Assert.Equal(factory.Time.GetUtcNow(), now?.Utc);
    }
}
