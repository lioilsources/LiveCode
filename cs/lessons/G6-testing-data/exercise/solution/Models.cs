// Tvary dat. User je EF entita (tabulka), ven jde UserDto; vstupy jsou recordy s validací.

using System.ComponentModel.DataAnnotations;

public class User
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public required string Role { get; set; }

    public UserDto ToDto() => new(Id, Name, Email, Role);
}

public record UserDto(int Id, string Name, string Email, string Role);

public record Paged<T>(List<T> Items, int Total, int Page, int Size);

// ⚠️ Validace (.NET 10 AddValidation) běží jen nad VEŘEJNÝMI typy.
// Normalizace (trim, malá písmena) je v UserService: atributy jen kontrolují, nic nemění.
public record CreateUserRequest(
    [Required, StringLength(100)] string Name,
    [Required, StringLength(254), RegularExpression(CreateUserRequest.EmailPattern)] string Email,
    [Required, AllowedValues("admin", "member")] string Role)
{
    // tvar x@y.z bez mezer uvnitř; okrajové mezery povolené, ořízne je service
    public const string EmailPattern = @"^\s*[^@\s]+@[^@\s]+\.[^@\s]+\s*$";
}

public record ListUsersQuery(
    [Range(1, int.MaxValue)] int Page = 1,
    [Range(1, 100)] int Size = 10,                     // horní mez: klient si nesmí říct o milion řádků
    [AllowedValues("admin", "member", null)] string? Role = null);
