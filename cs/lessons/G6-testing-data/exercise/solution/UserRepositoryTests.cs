// Integrační testy repozitáře: skutečné SQL nad SQLite :memory:, čistá DB pro každý test.
// Proto ne EF InMemory provider: ten nezná unique index ani transakce a test by lhal.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

public sealed class UserRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<UsersDb> _options;

    public UserRepositoryTests()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<UsersDb>().UseSqlite(_connection).Options;
        using var db = new UsersDb(_options);
        db.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private static User NewUser(string email, string role = "member") =>
        new() { Name = email.Split('@')[0], Email = email, Role = role };

    private async Task SeedAsync(int count)
    {
        await using var db = new UsersDb(_options);
        var repo = new EfUserRepository(db);
        for (var i = 1; i <= count; i++)
            await repo.AddAsync(NewUser($"user{i}@x.cz", i % 3 == 0 ? "admin" : "member"));
    }

    [Fact]
    public async Task Add_ThenGetInAnotherContext()
    {
        int id;
        await using (var db = new UsersDb(_options))
            id = (await new EfUserRepository(db).AddAsync(NewUser("eva@x.cz"))).Id;

        await using var other = new UsersDb(_options);   // jiný kontext = čtení z DB, ne z trackeru
        var repo = new EfUserRepository(other);

        Assert.Equal("eva@x.cz", (await repo.GetAsync(id))?.Email);
        Assert.Equal(id, (await repo.GetByEmailAsync("eva@x.cz"))?.Id);
        Assert.Null(await repo.GetAsync(999));
        Assert.Null(await repo.GetByEmailAsync("nobody@x.cz"));
    }

    [Fact]
    public async Task Add_DuplicateEmail_ThrowsEmailTaken_AndRepositoryStaysUsable()
    {
        await SeedAsync(1);
        await using var db = new UsersDb(_options);
        var repo = new EfUserRepository(db);

        var ex = await Assert.ThrowsAsync<EmailTakenException>(() => repo.AddAsync(NewUser("user1@x.cz")));
        var next = await repo.AddAsync(NewUser("adam@x.cz"));   // neúspěšná entita nesmí zůstat v trackeru

        Assert.Equal("email user1@x.cz is already taken", ex.Message);
        Assert.Equal("adam@x.cz", next.Email);
    }

    [Fact]
    public async Task FindPage_FiltersBeforePaging_AndCountsAllMatches()
    {
        await SeedAsync(12);   // admini: 3, 6, 9, 12
        await using var db = new UsersDb(_options);

        var (items, total) = await new EfUserRepository(db).FindPageAsync("admin", offset: 2, limit: 2);

        Assert.Equal([9, 12], items.Select(u => u.Id));
        Assert.Equal(4, total);
    }

    [Fact]
    public async Task FindPage_WithoutFilter_IsOrderedById_AndPastTheEndIsEmpty()
    {
        await SeedAsync(5);
        await using var db = new UsersDb(_options);
        var repo = new EfUserRepository(db);

        var (first, total) = await repo.FindPageAsync(null, offset: 0, limit: 3);
        var (pastEnd, totalPastEnd) = await repo.FindPageAsync(null, offset: 50, limit: 3);

        Assert.Equal([1, 2, 3], first.Select(u => u.Id));
        Assert.Equal(5, total);
        Assert.Empty(pastEnd);
        Assert.Equal(5, totalPastEnd);
    }

    [Fact]
    public async Task FindPage_DoesNotTrackEntities()
    {
        await SeedAsync(2);
        await using var db = new UsersDb(_options);

        await new EfUserRepository(db).FindPageAsync(null, 0, 10);

        Assert.Empty(db.ChangeTracker.Entries());   // čtení → AsNoTracking
    }
}
