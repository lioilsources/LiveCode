// Ruční fake: skutečné chování nad seznamem + záznam toho, co se uložilo a s jakým tokenem.
public sealed class FakeUserRepository(params User[] users) : IUserRepository
{
    public List<User> Rows { get; } = [.. users];
    public List<(string Email, string Name)> Added { get; } = [];
    public List<CancellationToken> Tokens { get; } = [];

    public Task<User?> GetAsync(int id, CancellationToken ct = default)
    {
        Tokens.Add(ct);
        return Task.FromResult(Rows.SingleOrDefault(u => u.Id == id));
    }

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default)
    {
        Tokens.Add(ct);
        return Task.FromResult(Rows.SingleOrDefault(u => u.Email == email));
    }

    public Task<User> AddAsync(string email, string name, CancellationToken ct = default)
    {
        Tokens.Add(ct);
        Added.Add((email, name));
        var user = new User(Rows.Count == 0 ? 1 : Rows.Max(u => u.Id) + 1, email, name);
        Rows.Add(user);
        return Task.FromResult(user);
    }
}

public class DrillTests
{
    private static readonly User Eva = new(1, "eva@x.cz", "Eva");

    private readonly FakeUserRepository _repo = new(Eva);
    private readonly UserService _service;

    public DrillTests() => _service = new UserService(_repo);

    [Fact]
    public async Task Get_ReturnsTheUser() => Assert.Equal(Eva, await _service.GetAsync(1));

    [Fact]
    public async Task Get_Unknown_ThrowsNotFoundWithTheId()
    {
        var ex = await Assert.ThrowsAsync<UserNotFoundException>(() => _service.GetAsync(42));

        Assert.Equal("user 42 not found", ex.Message);
    }

    [Fact]
    public async Task Register_StoresNormalizedEmail()
    {
        var user = await _service.RegisterAsync("  Adam@X.cz ", "Adam");

        Assert.Equal(new User(2, "adam@x.cz", "Adam"), user);
        Assert.Equal([("adam@x.cz", "Adam")], _repo.Added);
    }

    [Fact]
    public async Task Register_TakenEmail_ThrowsAndAddsNothing()
    {
        var ex = await Assert.ThrowsAsync<EmailTakenException>(() => _service.RegisterAsync("EVA@x.cz ", "Impostor"));

        Assert.Equal("email eva@x.cz is already taken", ex.Message);   // e-mail v hlášce už normalizovaný
        Assert.Empty(_repo.Added);                                     // vedlejší efekt se nesmí stát
    }

    [Fact]
    public async Task EveryRepositoryCall_GetsTheCallersToken()
    {
        using var cts = new CancellationTokenSource();

        await _service.GetAsync(1, cts.Token);
        await _service.RegisterAsync("adam@x.cz", "Adam", cts.Token);

        Assert.Equal(3, _repo.Tokens.Count);
        Assert.All(_repo.Tokens, t => Assert.Equal(cts.Token, t));   // default? Zapomněl jsi předat `ct`.
    }
}
