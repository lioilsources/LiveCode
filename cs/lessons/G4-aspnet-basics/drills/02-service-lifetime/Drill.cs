// DRILL 02 — služby a DI lifetimes (≈ Nest @Injectable singleton, FastAPI app.state + Depends)
//
// Napiš:
//
//   public interface ICounter { int Get(); int Increment(); }
//
//   public class Counter : ICounter      — start 0, Increment zvýší o 1 a vrátí novou hodnotu;
//                                          thread-safe (requesty běží souběžně na thread poolu)
//
//   public class RequestContext          — public Guid Id { get; } = Guid.NewGuid();
//
//   public static class App
//   {
//       public static WebApplication Build(Action<WebApplicationBuilder>? configure = null)
//   }
//       — ICounter → Counter jako SINGLETON, RequestContext jako SCOPED,
//         TEPRVE POTOM configure?.Invoke(builder) (test tak registraci přepíše: poslední vyhrává)
//
//   GET  /counter      → 200 {"value":0}
//   POST /counter/inc  → 200 {"value":1}
//   GET  /request-id   → 200 {"first":"<guid>","second":"<guid>"}
//        handler si RequestContext vezme DVAKRÁT (dva parametry) a vrátí obě Id
//        → v jednom requestu stejné, mezi requesty různé
//
// Handlery berou ICounter, ne Counter: jinak je test nevymění za fake.
//
// Sval: `builder.Services.AddSingleton<ICounter, Counter>()`, `AddScoped<RequestContext>()`,
//       `Interlocked.Increment(ref _value)`, `(ICounter counter) => new { value = counter.Get() }`.
//
//   dotnet test lessons/G4-aspnet-basics/drills/02-service-lifetime
