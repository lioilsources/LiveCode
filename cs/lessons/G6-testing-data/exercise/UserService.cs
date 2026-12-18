// Doménová logika. O HTTP neví nic: hází doménové výjimky, status kódy řeší App.cs.

public class UserNotFoundException(int id) : Exception($"user {id} not found");                  // DANÉ

public class EmailTakenException(string email) : Exception($"email {email} is already taken");  // DANÉ

#pragma warning disable CS9113 // kostra: parametr `repo` použiješ ve svém řešení
public sealed class UserService(IUserRepository repo)
#pragma warning restore CS9113
{
    // TODO: page/size → offset; repo.FindPageAsync(...) → Paged<UserDto> (u.ToDto())
    public Task<Paged<UserDto>> ListUsersAsync(ListUsersQuery query, CancellationToken ct = default) =>
        throw new NotImplementedException("TODO");

    // TODO: repozitář vrátí null → UserNotFoundException(id)
    public Task<UserDto> GetUserAsync(int id, CancellationToken ct = default) =>
        throw new NotImplementedException("TODO");

    // TODO: e-mail Trim + ToLowerInvariant, jméno Trim (normalizace na JEDNOM místě);
    //       e-mail už existuje → EmailTakenException(normalizovaný e-mail) a AddAsync se NEVOLÁ;
    //       jinak repo.AddAsync(new User { ... }) a vrať ToDto()
    public Task<UserDto> CreateUserAsync(CreateUserRequest request, CancellationToken ct = default) =>
        throw new NotImplementedException("TODO");
}
