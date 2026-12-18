// DRILL 03 — nullable: ?. ?? ??= a guard clause (≈ Go `if p == nil`, TS `??` vs `||`)
//
// Napiš:
//
//   public record UserDto(string? Name, string? Email, int? Age);
//
//   public static class Users
//   {
//       public static string DisplayName(UserDto user)
//           Name, pokud není null ani jen mezery (oříznuté Trim);
//           jinak část Emailu před '@' (Email bez '@' celý);
//           jinak "anonymous"
//       public static int AgeOrDefault(UserDto user, int fallback)
//           Age, a když je null, tak fallback. Age = 0 je platný věk!
//       public static int? EmailLength(UserDto? user)
//           délka Emailu; null, když chybí user nebo Email. Jeden výraz.
//       public static string RequireName(string? name)
//           null → ArgumentNullException, "" nebo mezery → ArgumentException,
//           jinak oříznuté jméno
//       public static List<string> Tags(Dictionary<string, List<string>> tagsByUser, string userId)
//           vrátí list uživatele; když ještě není, založí prázdný, uloží ho do slovníku a vrátí ho
//   }
//
// Sval: `x?.Y?.Length`, `a ?? b`, `d[k] ??= …` / TryGetValue, `string.IsNullOrWhiteSpace`,
//       `ArgumentException.ThrowIfNullOrWhiteSpace(name)`.
//
//   dotnet test lessons/G1-cs-basics/drills/03-nullable
