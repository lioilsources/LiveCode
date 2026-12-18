// Task 01 — modely: uložený záznam (= odpověď) a vstupní DTO s validací. Vzorové řešení.

using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

/// <summary>Uložený záznam i tvar odpovědi. Ven jde jako camelCase JSON.</summary>
public sealed record Todo(
    Guid Id,
    string Title,
    string? Description,
    bool Done,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

// ⚠️ DTO musí být PUBLIC: validační source generator (AddValidation) internal typy
// tiše přeskočí a nevaliduje nic.
// Disallow: neznámé pole (i "id", "createdAt") → 400. Default System.Text.Json je tiše zahodí.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TodoCreate(
    [Required, StringLength(200)] string Title, // [Required] odmítne null, "" i "   "
    [StringLength(1000)] string? Description,
    bool Done = false);

/// <summary>Tělo PATCH: všechna pole volitelná, null = neměnit.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TodoUpdate(
    [StringLength(200)] string? Title,
    [StringLength(1000)] string? Description,
    bool? Done) : IValidatableObject
{
    // Pravidlo napříč hodnotou, které atribut neumí: poslaný title nesmí být prázdný.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Title is not null && string.IsNullOrWhiteSpace(Title))
        {
            yield return new ValidationResult("The Title field must not be blank.", [nameof(Title)]);
        }
    }
}
