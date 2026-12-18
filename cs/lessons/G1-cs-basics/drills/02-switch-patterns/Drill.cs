// DRILL 02 — switch expression a patterny (≈ Go type switch + default)
//
// Napiš:
//
//   public abstract record Shape;
//   public sealed record Circle(double Radius) : Shape;
//   public sealed record Rect(double Width, double Height) : Shape;
//
//   public static class Shapes
//   {
//       public static double Area(Shape shape)
//           Circle → π·r², Rect → w·h, cokoli jiného → ArgumentOutOfRangeException
//       public static string Name(Shape shape)
//           Circle s poloměrem 0 → "point", jinak "circle"
//           Rect se stejnými stranami → "square", jinak "rect"
//           cokoli jiného → ArgumentOutOfRangeException
//       public static string Classify(int statusCode)
//           200–299 "success", 300–399 "redirect", 404 "not found",
//           ostatní 400–499 "client error", 500–599 "server error", jinak "unknown"
//   }
//
//  - všechno jako `=> x switch { … }`, žádný řetěz if/else
//
// Sval: `Circle c => …`, `Circle { Radius: 0 } => …`, `Rect(var w, var h) when w == h => …`,
//       `>= 200 and < 300 => …`, `_ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null)`.
//
//   dotnet test lessons/G1-cs-basics/drills/02-switch-patterns
