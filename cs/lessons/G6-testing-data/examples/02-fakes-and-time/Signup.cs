// EXAMPLE 02 — kód pod testem: service se dvěma porty, čas přes TimeProvider, retry s injektovaným
//              čekáním a timeout, který práci opravdu zruší. Testy: SignupTests.cs, TimeTests.cs.
//
//   dotnet test lessons/G6-testing-data/examples/02-fakes-and-time

public record User(int Id, string Email, DateTimeOffset CreatedAt);

public class EmailTakenException(string email) : Exception($"email {email} is already taken");

// Porty: malé interface u konzumenta (≈ Go interface definovaný tam, kde se používá).
public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
    Task<User> AddAsync(string email, DateTimeOffset createdAt, CancellationToken ct = default);
}

public interface IMailer
{
    Task SendAsync(string to, string subject, CancellationToken ct = default);
}

// TimeProvider (od .NET 8) je vestavěný „clock" port: v produkci TimeProvider.System,
// v testu FakeTimeProvider. DateTime.UtcNow natvrdo = netestovatelný kód.
public sealed class SignupService(IUserRepository repo, IMailer mailer, TimeProvider time)
{
    public async Task<User> RegisterAsync(string email, CancellationToken ct = default)
    {
        email = email.Trim().ToLowerInvariant();
        if (await repo.GetByEmailAsync(email, ct) is not null)
            throw new EmailTakenException(email);

        var user = await repo.AddAsync(email, time.GetUtcNow(), ct);
        await mailer.SendAsync(user.Email, "Welcome", ct);
        return user;
    }
}

public record Invite(string Code, DateTimeOffset ExpiresAt);

public sealed class InviteService(TimeProvider time)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(24);

    public Invite Issue() => new(Guid.NewGuid().ToString("N"), time.GetUtcNow() + Lifetime);

    // Hranice je součást specifikace: v okamžiku ExpiresAt už pozvánka NEPLATÍ.
    public bool IsValid(Invite invite) => time.GetUtcNow() < invite.ExpiresAt;
}

public static class Retry
{
    // Čekání je parametr (≈ v Go `sleep func(time.Duration)` v structu). Test dostane seznam
    // čekání a nečeká ani milisekundu. V produkci: (d, ct) => Task.Delay(d, ct).
    public static async Task<T> WithBackoffAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        int attempts,
        Func<TimeSpan, CancellationToken, Task> delay,
        CancellationToken ct = default)
    {
        var wait = TimeSpan.FromMilliseconds(500);
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await operation(ct);
            }
            catch (HttpRequestException) when (attempt < attempts)   // filtr: poslední pokus výjimku pustí ven
            {
                await delay(wait, ct);
                wait *= 2;
            }
        }
    }
}

public sealed class RatesClient(Func<CancellationToken, Task<decimal>> fetch, TimeProvider time)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);

    public async Task<decimal> GetRateAsync(CancellationToken ct = default)
    {
        // Časovač běží na TimeProvideru → v testu ho posune FakeTimeProvider.Advance.
        using var timeout = new CancellationTokenSource(Timeout, time);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, timeout.Token);
        try
        {
            return await fetch(linked.Token);   // timeout práci ZRUŠÍ, ne jen přestane čekat
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested && !ct.IsCancellationRequested)
        {
            throw new TimeoutException($"rates did not answer within {Timeout.TotalSeconds:0} s");
        }
    }
}
