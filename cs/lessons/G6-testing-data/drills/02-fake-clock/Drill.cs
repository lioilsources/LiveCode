// DRILL 02 — SessionStore: čas přes TimeProvider, test s FakeTimeProvider (≈ `clock` v Go structu)
//
// Napiš:
//
//   public sealed class SessionStore(TimeProvider time)
//   {
//       public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
//
//       public string Create(string userId)
//           - nový náhodný token (např. Guid.NewGuid().ToString("N")), platí Lifetime od TEĎ
//
//       public string? GetUser(string token)
//           - platný token → userId a platnost se PRODLOUŽÍ na Lifetime od teď (sliding expiration)
//           - neznámý nebo prošlý token → null
//           - prošlý = teď >= okamžik vypršení (přesně na hraně už neplatí)
//   }
//
//  - „teď" je VŽDY time.GetUtcNow(); žádné DateTime.UtcNow / DateTimeOffset.UtcNow.
//    Test běží v roce 2040, takže skutečné hodiny poznáš okamžitě.
//
// Sval: `TimeProvider` v primary constructoru, `time.GetUtcNow() + Lifetime`,
//       slovník token → (userId, expiresAt); v testu `new FakeTimeProvider(start)` a `.Advance(...)`.
//
//   dotnet test lessons/G6-testing-data/drills/02-fake-clock
