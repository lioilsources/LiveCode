// DRILL 04 — service nad portem + doménové výjimky (async, CancellationToken až dolů)
//
// Napiš:
//
//   public record User(int Id, string Email, string Name);
//
//   public class UserNotFoundException(int id) : Exception          zpráva "user {id} not found"
//   public class EmailTakenException(string email) : Exception      zpráva "email {email} is already taken"
//
//   public interface IUserRepository
//   {
//       Task<User?> GetAsync(int id, CancellationToken ct = default);
//       Task<User?> GetByEmailAsync(string email, CancellationToken ct = default);
//       Task<User> AddAsync(string email, string name, CancellationToken ct = default);
//   }
//
//   public sealed class UserService(IUserRepository repo)
//   {
//       Task<User> GetAsync(int id, CancellationToken ct = default)
//           - repozitář vrátí null → UserNotFoundException(id)
//
//       Task<User> RegisterAsync(string email, string name, CancellationToken ct = default)
//           - e-mail nejdřív normalizuj: Trim() + ToLowerInvariant()
//           - už existuje → EmailTakenException(normalizovaný e-mail) a AddAsync se NEVOLÁ
//           - jinak vrať, co vrátí repo.AddAsync(normalizovaný e-mail, name, ct)
//   }
//
//  - `ct` předávej do KAŽDÉHO volání repozitáře (test to kontroluje, ≈ ctx v Go)
//  - implementaci repozitáře nepiš, test si přinese vlastní fake
//  - výjimky jsou doménové: žádné Results.NotFound ani status kódy; na HTTP je přeloží až API vrstva
//
// Sval: interface jako port, primary constructor `(IUserRepository repo)`,
//       `if (await repo.GetAsync(id, ct) is not { } user) throw ...`, výjimka s primary constructorem.
//
//   dotnet test lessons/G6-testing-data/drills/04-service-errors
