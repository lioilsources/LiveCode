using System.Text.Json.Nodes;
using Microsoft.Extensions.Options;

public sealed class DrillTests
{
    // Konfigurace z testu: in-memory zdroj přidaný jako poslední přebije appsettings i env.
    static WebApplication Build(Dictionary<string, string?> config) =>
        App.Build(b =>
        {
            b.WebHost.UseTestServer();
            b.Logging.ClearProviders();
            b.Configuration.AddInMemoryCollection(config);
        });

    static async Task<int> PageSize(WebApplication app, string query = "")
    {
        var res = await app.GetTestClient().GetAsync($"/items{query}");
        Assert.Equal(200, (int)res.StatusCode);
        return JsonNode.Parse(await res.Content.ReadAsStringAsync())!["pageSize"]!.GetValue<int>();
    }

    [Fact]
    public async Task NoConfig_UsesClassDefaults()
    {
        await using var app = Build([]);
        await app.StartAsync();
        Assert.Equal(20, await PageSize(app));
    }

    [Fact]
    public async Task ConfiguredDefault_IsUsed()
    {
        await using var app = Build(new() { ["Paging:DefaultPageSize"] = "50" });
        await app.StartAsync();
        Assert.True(await PageSize(app) == 50, "hodnota je natvrdo v kódu, ne z IOptions<PagingOptions>");
    }

    [Theory]
    [InlineData("?pageSize=500", 80)]  // nad max → MaxPageSize z konfigurace
    [InlineData("?pageSize=0", 1)]     // pod 1 → 1
    [InlineData("?pageSize=33", 33)]
    public async Task RequestedSize_IsClamped(string query, int expected)
    {
        await using var app = Build(new() { ["Paging:MaxPageSize"] = "80" });
        await app.StartAsync();
        Assert.Equal(expected, await PageSize(app, query));
    }

    [Fact]
    public async Task OutOfRangeValue_FailsAtStartup()
    {
        await using var app = Build(new() { ["Paging:DefaultPageSize"] = "0" });
        var ex = await Assert.ThrowsAsync<OptionsValidationException>(() => app.StartAsync());
        Assert.Contains("DefaultPageSize", ex.Message);
    }

    [Fact]
    public async Task InconsistentValues_FailAtStartup()
    {
        await using var app = Build(new() { ["Paging:DefaultPageSize"] = "90", ["Paging:MaxPageSize"] = "50" });
        var ex = await Assert.ThrowsAsync<OptionsValidationException>(() => app.StartAsync());
        Assert.Contains("DefaultPageSize must be <= MaxPageSize", ex.Message);
    }
}
