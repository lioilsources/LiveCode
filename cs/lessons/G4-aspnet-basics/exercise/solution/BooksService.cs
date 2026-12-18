// Logika a úložiště v paměti. Žádný HttpContext, žádné IResult: jde otestovat bez HTTP.
// „Nenalezeno" = null / false (handler z toho udělá 404), konflikt = výjimka (handler → 409).
// Čistší varianta pro větší appku: doménové výjimky + IExceptionHandler (G5).

public class IsbnConflictException(string isbn) : Exception($"isbn {isbn} already exists");

public class BooksService
{
    readonly Dictionary<int, Book> _books = [];
    readonly Lock _lock = new();   // singleton + souběžné requesty na thread poolu → zámek
    int _nextId = 1;               // nikdy Count + 1: po smazání by se id vrátilo

    public List<Book> FindAll(string? author = null)
    {
        lock (_lock)
            return [.. _books.Values
                .Where(b => author is null || string.Equals(b.Author, author, StringComparison.OrdinalIgnoreCase))
                .OrderBy(b => b.Id)];   // Dictionary pořadí vložení negarantuje
    }

    public Book? Find(int id)
    {
        lock (_lock) return _books.GetValueOrDefault(id);
    }

    public Book Create(BookCreate data)
    {
        lock (_lock)   // kontrola ISBN a zápis musí být jeden atomický krok
        {
            EnsureIsbnFree(data.Isbn);
            var book = new Book(_nextId++, data.Title, data.Author, data.Isbn, data.Year, data.Tags ?? []);
            _books[book.Id] = book;
            return book;
        }
    }

    public Book? Update(int id, BookUpdate patch)
    {
        lock (_lock)
        {
            if (!_books.TryGetValue(id, out var book)) return null;
            if (patch.Isbn is not null) EnsureIsbnFree(patch.Isbn, exceptId: id);   // vlastní ISBN není konflikt
            var updated = book with
            {
                Title = patch.Title ?? book.Title,   // null = neposláno → nech původní
                Author = patch.Author ?? book.Author,
                Isbn = patch.Isbn ?? book.Isbn,
                Year = patch.Year ?? book.Year,
                Tags = patch.Tags ?? book.Tags,
            };
            _books[id] = updated;
            return updated;
        }
    }

    public bool Remove(int id)
    {
        lock (_lock) return _books.Remove(id);
    }

    void EnsureIsbnFree(string isbn, int? exceptId = null)
    {
        if (_books.Values.Any(b => b.Isbn == isbn && b.Id != exceptId))
            throw new IsbnConflictException(isbn);
    }
}
