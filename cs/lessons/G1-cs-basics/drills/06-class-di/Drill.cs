// DRILL 06 — služba se závislostí v konstruktoru (≈ Go interface + NewSessionService(clock, ttl))
//
// Tenhle tvar má každá služba v ASP.NET Core: závislost přijde konstruktorem
// jako interface, DI kontejner dodá implementaci, test podstrčí fake.
//
// Napiš:
//
//   public interface IClock                          // ≈ type Clock interface { Now() time.Time }
//   {
//       DateTimeOffset UtcNow { get; }
//   }
//
//   public sealed class SystemClock : IClock         // explicitní `: IClock` (v Go implicitní)
//       UtcNow → DateTimeOffset.UtcNow
//
//   public sealed class SessionService(IClock clock, TimeSpan ttl)
//   {
//       public DateTimeOffset Start(string userId)
//           zapamatuje si a vrátí čas vypršení = clock.UtcNow + ttl (opakovaný Start ho posune)
//       public bool IsActive(string userId)
//           true, dokud clock.UtcNow < čas vypršení; neznámý uživatel → false
//   }
//
//   Stav (Dictionary userId → čas vypršení) patří INSTANCI, ne `static` poli.
//   Žádné DateTimeOffset.UtcNow uvnitř SessionService: čas jen přes clock.
//
// Sval: `interface IX { … }`, `class X : IX`, primary constructor,
//       `private readonly Dictionary<string, DateTimeOffset> _x = [];`, `TryGetValue(…, out var v) && …`.
//
//   dotnet test lessons/G1-cs-basics/drills/06-class-di
