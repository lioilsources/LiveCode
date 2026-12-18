// Port (interface) a jeho implementace nad EF Core.
// Budeš potřebovat `using Microsoft.EntityFrameworkCore;` (AsNoTracking, ToListAsync, DbUpdateException…).

public interface IUserRepository   // DANÉ — tohle jediné zná service
{
    /// <summary>Stránka seřazená podle Id + počet VŠECH uživatelů odpovídajících filtru.</summary>
    Task<(List<User> Items, int Total)> FindPageAsync(string? role, int offset, int limit, CancellationToken ct = default);

    Task<User?> GetAsync(int id, CancellationToken ct = default);

    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);

    /// <summary>Uloží uživatele; obsazený e-mail (unique index) → EmailTakenException.</summary>
    Task<User> AddAsync(User user, CancellationToken ct = default);
}

// TODO:
//   FindPageAsync  AsNoTracking, filtr role PŘED Count i Skip/Take, OrderBy(Id), (items, total)
//   GetAsync / GetByEmailAsync  null, když není
//   AddAsync       Add + SaveChangesAsync; DbUpdateException → odpoj entitu (State = Detached)
//                  a hoď EmailTakenException(user.Email)
#pragma warning disable CS9113 // kostra: parametr `db` použiješ ve svém řešení
public sealed class EfUserRepository(UsersDb db) : IUserRepository
#pragma warning restore CS9113
{
    public Task<(List<User> Items, int Total)> FindPageAsync(string? role, int offset, int limit, CancellationToken ct = default) =>
        throw new NotImplementedException("TODO");

    public Task<User?> GetAsync(int id, CancellationToken ct = default) =>
        throw new NotImplementedException("TODO");

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        throw new NotImplementedException("TODO");

    public Task<User> AddAsync(User user, CancellationToken ct = default) =>
        throw new NotImplementedException("TODO");
}
