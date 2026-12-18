// DRILL 04 — IDisposable / IAsyncDisposable + `using` (≈ defer tx.Rollback() + tx.Commit())
//
// Napiš:
//
//   public sealed class Transaction : IDisposable
//     - ctor (List<string> log)         → zapíše "begin"
//     - void Commit()                   → zapíše "commit"; po Commit nebo po Dispose
//                                         znovu → InvalidOperationException
//     - void Dispose()                  → nebylo-li Commit, zapíše "rollback"; pak vždy "close";
//                                         druhé volání Dispose nedělá nic
//
//   public sealed class Lease : IAsyncDisposable
//     - ctor (List<string> log, string name)  → zapíše "acquire <name>"
//     - ValueTask DisposeAsync()              → zapíše "release <name>" (jen jednou)
//
//   public static class Db
//   {
//       public static void Transfer(List<string> log, int amount)
//       public static Task WithLeasesAsync(List<string> log, Func<Task> work)
//   }
//
//  - Transfer: `using var` transakci; amount <= 0 → ArgumentOutOfRangeException (až po "begin");
//    jinak zapíše "transfer <amount>" a commitne.
//    Log úspěchu: begin, transfer 5, commit, close. Log chyby: begin, rollback, close.
//  - WithLeasesAsync: `await using` lease "a", pak lease "b", pak `await work()`;
//    uvolnění v opačném pořadí (b, a), i když work hodí.
//
// Sval: `using var`, flag `_committed` / `_disposed`, `await using`, `ValueTask.CompletedTask`.
//
//   dotnet test lessons/G2-types-generics-errors/drills/04-using-disposable
