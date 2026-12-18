// DRILL 03 — vlastní výjimka s poli, InnerException, filtr `when`
//            (≈ fmt.Errorf("…: %w", err) + errors.As)
//
// Napiš:
//
//   public class AppException : Exception
//     - ctor (string message, Exception? inner = null) → předá obojí do base
//
//   public sealed class ConfigException : AppException
//     - ctor (string key, string reason, Exception? inner = null)
//     - vlastnosti Key a Reason
//     - Message == "config <key>: <reason>"
//
//   public static class Config
//   {
//       public static int ReadPort(IReadOnlyDictionary<string, string> env, string key = "PORT")
//       public static int ReadPortOr(IReadOnlyDictionary<string, string> env, string key, int fallback)
//   }
//
//  ReadPort:
//  - klíč chybí               → ConfigException(key, "missing"), bez InnerException
//  - int.Parse hodí FormatException nebo OverflowException
//                             → ConfigException(key, "not an integer"), InnerException = původní výjimka
//  - číslo mimo 1..65535      → ConfigException(key, "out of range"), bez InnerException
//  - jinak vrátí port
//  ReadPortOr:
//  - jen při Reason == "missing" vrátí fallback; ostatní ConfigException letí ven
//    NEDOTČENÁ (stejná instance, stack trace pořád začíná v ReadPort)
//
// Sval: `: base(message, inner)`, `catch (Exception e) when (e is FormatException or OverflowException)`,
// `throw new ConfigException(key, "...", e)`, `catch (ConfigException e) when (e.Reason == "missing")`.
//
//   dotnet test lessons/G2-types-generics-errors/drills/03-custom-exception
