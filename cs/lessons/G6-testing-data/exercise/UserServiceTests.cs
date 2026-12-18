// Unit testy service: ruční fake repozitáře, žádné HTTP, žádná DB. Běží v milisekundách.

public sealed class FakeUserRepository : IUserRepository
{
    public List<User> Rows { get; } = [];
    public List<User> Added { get; } = [];
    public (string? Role, int Offset, int Limit)? LastPage { get; private set; }

    public Task<(List<User> Items, int Total)> FindPageAsync(string? role, int offset, int limit, CancellationToken ct = default)
    {
        LastPage = (role, offset, limit);
        var matching = Rows.Where(u => role is null || u.Role == role).OrderBy(u => u.Id).ToList();
        return Task.FromResult((matching.Skip(offset).Take(limit).ToList(), matching.Count));
    }

    public Task<User?> GetAsync(int id, CancellationToken ct = default) =>
        Task.FromResult(Rows.SingleOrDefault(u => u.Id == id));

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        Task.FromResult(Rows.SingleOrDefault(u => u.Email == email));

    public Task<User> AddAsync(User user, CancellationToken ct = default)
    {
        user.Id = Rows.Count + 1;
        Rows.Add(user);
        Added.Add(user);
        return Task.FromResult(user);
    }
}

public class UserServiceTests
{
    private readonly FakeUserRepository _repo = new();
    private readonly UserService _service;

    public UserServiceTests() => _service = new UserService(_repo);

    private void Seed(int count)
    {
        for (var i = 1; i <= count; i++)
            _repo.Rows.Add(new User { Id = i, Name = $"user-{i}", Email = $"user{i}@x.cz", Role = i % 3 == 0 ? "admin" : "member" });
    }

    // --- ListUsersAsync -------------------------------------------------------------

    [Fact]
    public async Task List_TurnsPageIntoOffset()
    {
        Seed(31);

        var page = await _service.ListUsersAsync(new ListUsersQuery(Page: 3, Size: 10, Role: "admin"));

        Assert.Equal(("admin", 20, 10), _repo.LastPage);   // service jen přepočítá page/size → offset
        Assert.Equal((10, 3, 10), (page.Total, page.Page, page.Size));
        Assert.Empty(page.Items);                          // 10 adminů, třetí stránka po deseti je prázdná
    }

    [Fact]
    public async Task List_DefaultsStartAtOffsetZero()
    {
        Seed(3);

        var page = await _service.ListUsersAsync(new ListUsersQuery());

        Assert.Equal((null, 0, 10), _repo.LastPage);
        Assert.Equal([1, 2, 3], page.Items.Select(u => u.Id));
        Assert.Equal(3, page.Total);
    }

    // --- GetUserAsync ------------------------------------------------------------------

    [Fact]
    public async Task Get_ReturnsTheUserAsDto()
    {
        Seed(3);

        Assert.Equal(new UserDto(3, "user-3", "user3@x.cz", "admin"), await _service.GetUserAsync(3));
    }

    [Fact]
    public async Task Get_Unknown_ThrowsNotFound()
    {
        var ex = await Assert.ThrowsAsync<UserNotFoundException>(() => _service.GetUserAsync(99));

        Assert.Equal("user 99 not found", ex.Message);
    }

    // --- CreateUserAsync ---------------------------------------------------------------

    [Fact]
    public async Task Create_NormalizesNameAndEmail()
    {
        var user = await _service.CreateUserAsync(new CreateUserRequest("  Eva ", "  Eva@X.cz ", "member"));

        Assert.Equal(new UserDto(1, "Eva", "eva@x.cz", "member"), user);
        Assert.Equal("eva@x.cz", Assert.Single(_repo.Added).Email);   // do repozitáře jde už čistý e-mail
    }

    [Fact]
    public async Task Create_TakenEmailInAnotherCase_ThrowsAndAddsNothing()
    {
        Seed(1);

        var ex = await Assert.ThrowsAsync<EmailTakenException>(() =>
            _service.CreateUserAsync(new CreateUserRequest("Impostor", "USER1@x.cz", "member")));

        Assert.Equal("email user1@x.cz is already taken", ex.Message);
        Assert.Empty(_repo.Added);                                     // vedlejší efekt se nesmí stát
    }
}
