// DRILL 03 — WithTimeout: linked CancellationTokenSource + CancelAfter (≈ context.WithTimeout)
//
// Napiš:
//
//   public sealed class OperationTimeoutException : TimeoutException
//     — konstruktor (TimeSpan timeout, Exception? inner = null)
//     — Message $"timeout after {timeout.TotalMilliseconds} ms", property `TimeSpan Timeout`
//
//   public static class Timeouts
//   {
//       public static Task<T> WithTimeout<T>(
//           Func<CancellationToken, Task<T>> op, TimeSpan timeout, CancellationToken ct = default)
//   }
//
//  - vrátí hodnotu / propustí chybu `op`, když doběhne včas
//  - jinak vyhodí OperationTimeoutException; InnerException = OperationCanceledException
//  - `op` se při timeoutu OPRAVDU zruší: dostane token, který timeout zruší (předej ho dolů!)
//    a ve chvíli, kdy vyletí OperationTimeoutException, už `op` doběhla
//  - zrušení volajícím (`ct`) zůstane OperationCanceledException, není to timeout
//
// Sval: `using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(timeout);`
//       `try { return await op(cts.Token); }`
//       `catch (OperationCanceledException e) when (!ct.IsCancellationRequested) { throw new …(timeout, e); }`
// 🧨 `op(ct).WaitAsync(timeout)` jen přestane čekat — práce běží dál.
//
//   dotnet test lessons/G3-async-runtime/drills/03-with-timeout
