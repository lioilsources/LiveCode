// DRILL 06 — hodnotová rovnost ručně: IEquatable<T>, Equals, GetHashCode, == a !=
//            (Go porovná struct `==` sám; v C# class porovnává reference)
//
// Napiš:
//
//   public sealed class Money : IEquatable<Money>
//     - ctor (decimal amount, string currency)
//     - vlastnosti Amount a Currency (Currency drží PŮVODNÍ zápis, "czk" zůstane "czk")
//     - dvě Money se rovnají, když se rovná Amount a Currency bez ohledu na velikost písmen
//     - Equals(Money?), override Equals(object?), override GetHashCode(), operátory == a !=
//
//  - rovné objekty MUSÍ mít stejný hash, jinak je HashSet / Dictionary nenajde
//  - == i != fungují s null na kterékoli straně (žádná NullReferenceException)
//  - record nestačí: jeho vygenerovaný Equals porovná "czk" a "CZK" jako různé
//
// Sval: `string.Equals(a, b, StringComparison.OrdinalIgnoreCase)`,
// `HashCode.Combine(Amount, StringComparer.OrdinalIgnoreCase.GetHashCode(Currency))`,
// `Equals(obj as Money)`, `left is null ? right is null : left.Equals(right)`.
//
//   dotnet test lessons/G2-types-generics-errors/drills/06-equality
