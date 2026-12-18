// Tvary dat. User je EF entita (tabulka), ven jde UserDto; vstupy jsou recordy s validací.
// User, UserDto a Paged jsou DANÉ; do CreateUserRequest a ListUsersQuery doplň validační atributy.

using System.ComponentModel.DataAnnotations;

public class User   // DANÉ
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string Role { get; set; }

    public UserDto ToDto() => new(Id, Name, Email, Role);
}

public record UserDto(int Id, string Name, string Email, string Role);   // DANÉ

public record Paged<T>(List<T> Items, int Total, int Page, int Size);    // DANÉ

// TODO (atributy na parametry recordu, např. [Required, StringLength(100)]):
//   Name   povinné, nejvýš 100 znaků (samé mezery = chybí; to umí [Required] sám)
//   Email  povinné, nejvýš 254 znaků, tvar x@y.z bez mezer uvnitř → [RegularExpression(EmailPattern)]
//   Role   povinné, jen "admin" | "member" → [AllowedValues(...)]
// Normalizaci (trim, malá písmena) NEDĚLEJ tady: atributy jen kontrolují. Patří do UserService.
// ⚠️ Typ musí zůstat public, jinak validace (AddValidation) vůbec nepoběží.
public record CreateUserRequest(string Name, string Email, string Role)
{
    // tvar x@y.z bez mezer uvnitř; okrajové mezery povolené, ořízne je service
    public const string EmailPattern = @"^\s*[^@\s]+@[^@\s]+\.[^@\s]+\s*$";
}

// TODO: Page >= 1, Size 1..100 ([Range]), Role jen "admin" | "member" | null; defaulty nech.
public record ListUsersQuery(int Page = 1, int Size = 10, string? Role = null);
