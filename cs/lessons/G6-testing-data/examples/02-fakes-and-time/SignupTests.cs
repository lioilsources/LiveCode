// EXAMPLE 02 — test doubles bez knihovny: fake (funguje), stub (vrací připravené), spy (pamatuje si volání)
//
//   dotnet test lessons/G6-testing-data/examples/02-fakes-and-time --filter "FullyQualifiedName~Signup"
//
// Moq ani NSubstitute tu nejsou nainstalované; jak by to s nimi vypadalo, je v komentáři dole.

using Microsoft.Extensions.Time.Testing;

// --- ruční test doubles: obyčejné třídy, které implementují port -------------------

// FAKE: zjednodušená, ale FUNKČNÍ implementace. Test se pak ptá na STAV, ne na volání.
public sealed class InMemoryUserRepository : IUserRepository
{
    public List<User> Rows { get; } = [];

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        Task.FromResult(Rows.SingleOrDefault(u => u.Email == email));

    public Task<User> AddAsync(string email, DateTimeOffset createdAt, CancellationToken ct = default)
    {
        var user = new User(Rows.Count + 1, email, createdAt);
        Rows.Add(user);
        return Task.FromResult(user);
    }
}

// STUB: vrací předem danou odpověď; na nic dalšího nesmí dojít.
public sealed class ExistingUserStub(User existing) : IUserRepository
{
    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) => Task.FromResult<User?>(existing);

    public Task<User> AddAsync(string email, DateTimeOffset createdAt, CancellationToken ct = default) =>
        throw new InvalidOperationException("AddAsync se při obsazeném e-mailu volat nemá");
}

// SPY: pamatuje si volání; test ověří INTERAKCI („odešel právě jeden mail komu").
public sealed class RecordingMailer : IMailer
{
    public List<(string To, string Subject)> Sent { get; } = [];

    public Task SendAsync(string to, string subject, CancellationToken ct = default)
    {
        Sent.Add((to, subject));
        return Task.CompletedTask;
    }
}

public class SignupTests
{
    private static readonly DateTimeOffset Start = new(2030, 1, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly InMemoryUserRepository _repo = new();
    private readonly RecordingMailer _mailer = new();
    private readonly FakeTimeProvider _time = new(Start);
    private readonly SignupService _service;

    public SignupTests() => _service = new SignupService(_repo, _mailer, _time);   // čerstvé na každý test

    [Fact]
    public async Task Register_StoresNormalizedEmailWithCurrentTime()
    {
        var user = await _service.RegisterAsync("  Eva@X.cz ");

        Assert.Equal(new User(1, "eva@x.cz", Start), user);   // record → porovnání hodnotou
        Assert.Equal([user], _repo.Rows);                     // stav úložiště, ne „kdo koho zavolal"
    }

    [Fact]
    public async Task Register_SendsExactlyOneWelcomeMail()
    {
        await _service.RegisterAsync("eva@x.cz");

        Assert.Equal([("eva@x.cz", "Welcome")], _mailer.Sent);   // tady je výsledkem samo volání → spy
    }

    [Fact]
    public async Task Register_TakenEmail_ThrowsAndSendsNothing()
    {
        var service = new SignupService(new ExistingUserStub(new User(7, "eva@x.cz", Start)), _mailer, _time);

        var ex = await Assert.ThrowsAsync<EmailTakenException>(() => service.RegisterAsync("EVA@x.cz"));

        Assert.Equal("email eva@x.cz is already taken", ex.Message);
        Assert.Empty(_mailer.Sent);                          // vedlejší efekt se nesmí stát
    }

    [Fact]
    public async Task Register_SecondTimeWithTheFake_IsRejectedByRealBehaviour()
    {
        // Fake má skutečné chování, takže scénář „dvakrát totéž" nepotřebuje žádné nastavování.
        await _service.RegisterAsync("eva@x.cz");

        await Assert.ThrowsAsync<EmailTakenException>(() => _service.RegisterAsync("eva@x.cz"));
        Assert.Single(_repo.Rows);
    }
}

// Jak by test „obsazený e-mail" vypadal s knihovnou (tady nenainstalovanou):
//
//   // Moq
//   var repo = new Mock<IUserRepository>();
//   repo.Setup(r => r.GetByEmailAsync("eva@x.cz", It.IsAny<CancellationToken>()))
//       .ReturnsAsync(new User(7, "eva@x.cz", Start));
//   var service = new SignupService(repo.Object, mailer.Object, time);
//   await Assert.ThrowsAsync<EmailTakenException>(() => service.RegisterAsync("eva@x.cz"));
//   repo.Verify(r => r.AddAsync(It.IsAny<string>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never());
//
//   // NSubstitute
//   var repo = Substitute.For<IUserRepository>();
//   repo.GetByEmailAsync("eva@x.cz", Arg.Any<CancellationToken>()).Returns(new User(7, "eva@x.cz", Start));
//   await repo.DidNotReceive().AddAsync(Arg.Any<string>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
//
// Funguje to, ale test teď zná přesný tvar volání. Přidáš do service druhé volání repozitáře
// nebo parametr a test spadne, i když chování zůstalo stejné. Neočekávané volání vrátí
// default (null, 0, prázdný Task) — „loose" mock potichu projde tam, kde by fake řekl pravdu.
