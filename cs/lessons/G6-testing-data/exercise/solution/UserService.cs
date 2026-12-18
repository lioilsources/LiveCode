// Doménová logika. O HTTP neví nic: hází doménové výjimky, status kódy řeší App.cs.

public class UserNotFoundException(int id) : Exception($"user {id} not found");

public class EmailTakenException(string email) : Exception($"email {email} is already taken");

public sealed class UserService(IUserRepository repo)
{
    public async Task<Paged<UserDto>> ListUsersAsync(ListUsersQuery query, CancellationToken ct = default)
    {
        var offset = (query.Page - 1) * query.Size;
        var (items, total) = await repo.FindPageAsync(query.Role, offset, query.Size, ct);
        return new Paged<UserDto>([.. items.Select(u => u.ToDto())], total, query.Page, query.Size);
    }

    public async Task<UserDto> GetUserAsync(int id, CancellationToken ct = default)
    {
        var user = await repo.GetAsync(id, ct) ?? throw new UserNotFoundException(id);
        return user.ToDto();
    }

    public async Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default)
    {
        // normalizace na JEDNOM místě: repozitář i DB už dostávají čistá data
        var email = request.Email.Trim().ToLowerInvariant();
        if (await repo.GetByEmailAsync(email, ct) is not null)
            throw new EmailTakenException(email);   // hezčí hláška; závod dvou requestů chytí unique index

        var user = await repo.AddAsync(new User { Name = request.Name.Trim(), Email = email, Role = request.Role }, ct);
        return user.ToDto();
    }
}
