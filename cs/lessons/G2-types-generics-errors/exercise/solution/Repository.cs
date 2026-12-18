// Exercise G2 — generický in-memory repozitář (vzorové řešení). Zadání: ../README.md

/// <summary>Cokoli s čitelným Id. Record s pozičním `Id` ho splní sám.</summary>
public interface IHasId
{
    string Id { get; }
}

/// <summary>Kořen chyb repozitáře: `catch (RepositoryException)` chytí obě chyby níž.</summary>
public abstract class RepositoryException(string message) : Exception(message);

public sealed class NotFoundException(string id) : RepositoryException($"entity {id} not found")
{
    public string Id { get; } = id;
}

public sealed class DuplicateIdException(string id) : RepositoryException($"entity {id} already exists")
{
    public string Id { get; } = id;
}

public sealed record Page<T>(IReadOnlyList<T> Items, int Total);

public sealed class InMemoryRepository<T> where T : class, IHasId
{
    // OrderedDictionary<,> (.NET 9) drží pořadí vložení i po Remove;
    // Dictionary<,> obsadí uvolněný slot a nové položky „přeskočí" dopředu
    private readonly OrderedDictionary<string, T> _items = new();

    public T Add(T entity)
    {
        if (!_items.TryAdd(entity.Id, entity)) throw new DuplicateIdException(entity.Id);
        return entity;
    }

    public T? Find(string id) => _items.GetValueOrDefault(id);

    public T Get(string id) =>
        _items.TryGetValue(id, out var entity) ? entity : throw new NotFoundException(id);

    public T Update(T entity)
    {
        if (!_items.ContainsKey(entity.Id)) throw new NotFoundException(entity.Id);
        _items[entity.Id] = entity;               // přepis existujícího klíče pozici nemění
        return entity;
    }

    public bool Delete(string id) => _items.Remove(id);

    public List<T> FindBy(Func<T, bool> predicate) => _items.Values.Where(predicate).ToList();

    public Page<T> GetPage(bool descending = false, int offset = 0, int limit = 20)
    {
        IEnumerable<T> items = _items.Values;
        if (descending) items = items.Reverse();
        return Slice(items, offset, limit);
    }

    public Page<T> GetPage<TKey>(Func<T, TKey> sortKey, bool descending = false, int offset = 0, int limit = 20)
    {
        // OrderBy / OrderByDescending jsou stabilní: shody zůstanou v pořadí vložení
        var sorted = descending ? _items.Values.OrderByDescending(sortKey) : _items.Values.OrderBy(sortKey);
        return Slice(sorted, offset, limit);
    }

    private Page<T> Slice(IEnumerable<T> items, int offset, int limit)
    {
        // Skip(-1) a Take(-1) nehází: tiše vezmou všechno / nic
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        return new Page<T>(items.Skip(offset).Take(limit).ToList(), _items.Count);
    }
}
