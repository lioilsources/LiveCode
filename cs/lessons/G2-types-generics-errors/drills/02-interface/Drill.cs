// DRILL 02 — interface s default metodou, explicitní implementace, kovariance
//            (≈ Go interface, jen se implementuje explicitně: `: IShape`)
//
// Napiš:
//
//   public interface IShape
//   {
//       string Name { get; }
//       double Area();
//       string Describe() => $"{Name}: {Area()}";          // default metoda
//   }
//
//   public sealed record Rect(int Width, int Height) : IShape    — Name "rect"
//   public sealed record Square(int Side) : IShape               — Name "square";
//       Describe implementuj EXPLICITNĚ: "square {Side}x{Side}"
//
//   public static class Shapes
//   {
//       public static double TotalArea(IEnumerable<IShape> shapes)
//       public static IShape Largest(IEnumerable<IShape> shapes)
//   }
//
//  - Rect Describe NEpřepisuje: použije default z interfacu ("rect: 6")
//  - TotalArea musí jít zavolat s List<Square> (parametr typu List<IShape> nepůjde přeložit)
//  - Largest: největší Area, při shodě první; prázdný vstup → InvalidOperationException
//
// Sval: default interface method, `string IShape.Describe() => …`,
// `IEnumerable<out T>` jako parametr, `MaxBy`.
//
//   dotnet test lessons/G2-types-generics-errors/drills/02-interface
