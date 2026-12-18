// DRILL 05 — worker pool nad Channel<T> (≈ N goroutin nad `jobs` channelem + wg.Wait())
//
// Napiš (using System.Threading.Channels;):
//
//   public static class Workers
//   {
//       public static Task<IReadOnlyList<Exception>> RunWorkers<T>(
//           ChannelReader<T> reader, int n,
//           Func<T, CancellationToken, Task> handler,
//           CancellationToken ct = default)
//   }
//
//  - spusť `n` workerů; každý čte channel, dokud ho producent nezavře (Complete) a nevyprázdní
//  - chyba handleru workera NEZABIJE: zapiš ji (thread-safe!) a pokračuj další položkou
//  - vrať se, až doběhli všichni workeři; vrať chyby handleru
//  - zrušení `ct` NENÍ chyba položky: token jde do handleru i do čtení, z RunWorkers
//    vyletí OperationCanceledException a žádná další položka už nestartuje
//  - OperationCanceledException z handleru, když `ct` zrušený NENÍ (timeout HttpClientu),
//    je obyčejná chyba položky
//
// Sval: `await foreach (var item in reader.ReadAllAsync(ct))`,
//       `try { await handler(item, ct); } catch (Exception e) when (!ct.IsCancellationRequested) { lock (gate) errors.Add(e); }`,
//       `await Task.WhenAll(Enumerable.Range(0, n).Select(_ => Worker()));`
// 🧨 `catch (Exception e)` bez filtru spolkne i zrušení — worker pak vesele čte dál.
//
//   dotnet test lessons/G3-async-runtime/drills/05-channel-worker-pool
