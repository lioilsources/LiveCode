// Exercise G2 — generický in-memory repozitář. Zadání: README.md

/// <summary>Cokoli s čitelným Id. Record s pozičním `Id` ho splní sám.</summary>
public interface IHasId
{
    string Id { get; }
}

/// <summary>Kořen chyb repozitáře: `catch (RepositoryException)` chytí obě chyby níž.</summary>
public abstract class RepositoryException(string message) : Exception(message);

public sealed class NotFoundException : RepositoryException
{
    public NotFoundException(string id) : base("TODO") => throw new NotImplementedException("TODO");

    public string Id { get; } = "";
}

public sealed class DuplicateIdException : RepositoryException
{
    public DuplicateIdException(string id) : base("TODO") => throw new NotImplementedException("TODO");

    public string Id { get; } = "";
}

public sealed record Page<T>(IReadOnlyList<T> Items, int Total);

public sealed class InMemoryRepository<T> where T : class, IHasId
{
    // TODO: úložiště. Pozor na pořadí vložení po Delete (README).

    public T Add(T entity) => throw new NotImplementedException("TODO");

    public T? Find(string id) => throw new NotImplementedException("TODO");

    public T Get(string id) => throw new NotImplementedException("TODO");

    public T Update(T entity) => throw new NotImplementedException("TODO");

    public bool Delete(string id) => throw new NotImplementedException("TODO");

    public List<T> FindBy(Func<T, bool> predicate) => throw new NotImplementedException("TODO");

    public Page<T> GetPage(bool descending = false, int offset = 0, int limit = 20) =>
        throw new NotImplementedException("TODO");

    public Page<T> GetPage<TKey>(Func<T, TKey> sortKey, bool descending = false, int offset = 0, int limit = 20) =>
        throw new NotImplementedException("TODO");
}
