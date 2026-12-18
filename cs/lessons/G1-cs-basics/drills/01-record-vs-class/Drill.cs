// DRILL 01 — record vs class: hodnota vs identita (≈ Go `T` s `==` vs `*T`)
//
// Napiš:
//
//   public record Money(long Amount, string Currency)
//   {
//       public static Money Zero(string currency)      → Money(0, currency)
//       public Money Add(Money other)
//           jiná měna → InvalidOperationException
//           jinak NOVÝ Money se součtem; this ani other se nemění
//   }
//
//   public class Wallet(string currency)               // obyčejná class, NE record
//   {
//       public Money Balance { get; private set; }     // začíná na Money.Zero(currency)
//       public void Deposit(Money amount)
//           amount.Amount <= 0 → ArgumentOutOfRangeException
//           jiná měna → InvalidOperationException (stačí nechat Add, ať hodí)
//   }
//
//  - dva Money se stejnými hodnotami jsou si rovné (==, Equals, HashSet je sloučí)
//  - dvě peněženky se stejným zůstatkem si rovné NEJSOU (class = identita)
//
// Sval: positional `record`, `with` / `new` místo mutace, `{ get; private set; } = …`,
//       primary constructor, `throw new InvalidOperationException(...)`.
//
//   dotnet test lessons/G1-cs-basics/drills/01-record-vs-class
