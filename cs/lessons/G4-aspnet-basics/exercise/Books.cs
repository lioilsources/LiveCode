// Tvar dat: co přijde (BookCreate, BookUpdate) a co odejde (Book).
//
// TODO: validace přes DataAnnotations (title 1–200, author 1–100, isbn přesně 13 číslic,
//       year 1450–2100) a odmítnutí neznámých polí. Book (výstup) je hotový.

public record BookCreate(string Title, string Author, string Isbn, int Year, List<string>? Tags = null);

public record BookUpdate(
    string? Title = null,
    string? Author = null,
    string? Isbn = null,
    int? Year = null,
    List<string>? Tags = null);

public record Book(int Id, string Title, string Author, string Isbn, int Year, List<string> Tags);
