// Task 01 — modely: uložený záznam (= odpověď) a vstupní DTO s validací. Zadání: README.md.

/// <summary>Uložený záznam i tvar odpovědi. Hotové.</summary>
public sealed record Todo(
    Guid Id,
    string Title,
    string? Description,
    bool Done,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

/// <summary>
/// Tělo POST /todos. TODO: Title (povinný, ne prázdný, max 200), Description (volitelný,
/// max 1000), Done (default false); neznámé pole → 400.
/// </summary>
public sealed record TodoCreate;

/// <summary>Tělo PATCH /todos/{id}: stejná pole, všechna volitelná, null = neměnit. TODO</summary>
public sealed record TodoUpdate;
