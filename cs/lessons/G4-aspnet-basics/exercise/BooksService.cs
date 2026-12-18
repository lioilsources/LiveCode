// Logika a úložiště v paměti. Žádný HttpContext, žádné IResult: jde otestovat bez HTTP.

public class IsbnConflictException(string isbn) : Exception($"isbn {isbn} already exists");

public class BooksService
{
    // TODO: úložiště (Dictionary<int, Book>), počítadlo id a zámek

    // author volitelný, porovnání case-insensitive; výsledek v pořadí vložení
    public List<Book> FindAll(string? author = null) => throw new NotImplementedException("TODO");

    // null = kniha neexistuje
    public Book? Find(int id) => throw new NotImplementedException("TODO");

    // ISBN už existuje → IsbnConflictException
    public Book Create(BookCreate data) => throw new NotImplementedException("TODO");

    // změň jen poslaná pole (null = neposláno); null = kniha neexistuje; ISBN jiné knihy → IsbnConflictException
    public Book? Update(int id, BookUpdate patch) => throw new NotImplementedException("TODO");

    // false = kniha neexistuje
    public bool Remove(int id) => throw new NotImplementedException("TODO");
}
