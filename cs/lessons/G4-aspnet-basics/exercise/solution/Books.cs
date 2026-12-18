// Tvar dat: co přijde (BookCreate, BookUpdate) a co odejde (Book).
// Recordy jsou public: interní typy by AddValidation tiše přeskočil.
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]   // pole navíc → 400
public record BookCreate(
    [Required, StringLength(200, MinimumLength = 1)] string Title,
    [Required, StringLength(100, MinimumLength = 1)] string Author,
    [Required, RegularExpression("^[0-9]{13}$")] string Isbn,       // \d by pustil i arabské číslice
    [Range(1450, 2100)] int Year,
    List<string>? Tags = null);

// PATCH: null = „neposláno". Record neodliší chybějící pole od explicitního null,
// takže explicitní null se tu ignoruje (kniha zůstane celá).
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]   // i {"id":5} → 400
public record BookUpdate(
    [StringLength(200, MinimumLength = 1)] string? Title = null,
    [StringLength(100, MinimumLength = 1)] string? Author = null,
    [RegularExpression("^[0-9]{13}$")] string? Isbn = null,
    [Range(1450, 2100)] int? Year = null,
    List<string>? Tags = null);

public record Book(int Id, string Title, string Author, string Isbn, int Year, List<string> Tags);
