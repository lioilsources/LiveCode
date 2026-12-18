// Port (interface) a jeho implementace nad EF Core.

using Microsoft.EntityFrameworkCore;

public interface IUserRepository
{
    /// <summary>Stránka seřazená podle Id + počet VŠECH uživatelů odpovídajících filtru.</summary>
    Task<(List<User> Items, int Total)> FindPageAsync(string? role, int offset, int limit, CancellationToken ct = default);

    Task<User?> GetAsync(int id, CancellationToken ct = default);

    Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);

    /// <summary>Uloží uživatele; obsazený e-mail (unique index) → EmailTakenException.</summary>
    Task<User> AddAsync(User user, CancellationToken ct = default);
}

public sealed class EfUserRepository(UsersDb db) : IUserRepository
{
    public async Task<(List<User> Items, int Total)> FindPageAsync(string? role, int offset, int limit, CancellationToken ct = default)
    {
        var query = db.Users.AsNoTracking();
        if (role is not null)
            query = query.Where(u => u.Role == role);       // filtr PŘED Count i Skip/Take

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(u => u.Id).Skip(offset).Take(limit).ToListAsync(ct);
        return (items, total);
    }

    public Task<User?> GetAsync(int id, CancellationToken ct = default) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == id, ct);

    public Task<User?> GetByEmailAsync(string email, CancellationToken ct = default) =>
        db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Email == email, ct);

    public async Task<User> AddAsync(User user, CancellationToken ct = default)
    {
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);   // repozitář tu commituje: celá operace je jeden insert
            return user;
        }
        catch (DbUpdateException)
        {
            db.Entry(user).State = EntityState.Detached;   // jinak by ho další SaveChanges zkusil znovu
            throw new EmailTakenException(user.Email);     // dva souběžné POSTy: rozhodne unique index
        }
    }
}
