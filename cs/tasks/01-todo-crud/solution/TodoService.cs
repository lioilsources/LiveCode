// Task 01 — logika a úložiště. O HTTP tu nepadne ani slovo. Vzorové řešení.

/// <summary>In-memory úložiště. Jedna instance na aplikaci (singleton v DI).</summary>
public sealed class TodoService(TimeProvider time)
{
    // OrderedDictionary<K,V> (.NET 9): lookup podle klíče + drží pořadí vložení i po Remove.
    // 🧨 Obyčejný Dictionary po Remove znovu použije uvolněný slot → nový záznam se
    // ve výčtu objeví uprostřed.
    readonly OrderedDictionary<Guid, Todo> _todos = [];

    // Singleton obsluhuje souběžné requesty z thread poolu → zámek.
    readonly Lock _lock = new();

    public Todo Create(TodoCreate input)
    {
        var now = time.GetUtcNow();
        var todo = new Todo(Guid.NewGuid(), input.Title.Trim(), input.Description, input.Done, now, now);
        lock (_lock)
        {
            _todos.Add(todo.Id, todo);
        }

        return todo;
    }

    /// <summary>V pořadí vytvoření. Nejdřív filtr, potom stránka.</summary>
    public IReadOnlyList<Todo> List(bool? done, int limit, int offset)
    {
        lock (_lock)
        {
            // ToList() uvnitř zámku: LINQ je líný, bez materializace by se kolekce
            // četla až při serializaci odpovědi — mimo zámek.
            return _todos.Values
                .Where(t => done is null || t.Done == done)
                .Skip(offset)
                .Take(limit)
                .ToList();
        }
    }

    /// <summary>null = neexistuje.</summary>
    public Todo? Get(Guid id)
    {
        lock (_lock)
        {
            return _todos.GetValueOrDefault(id);
        }
    }

    /// <summary>Změní jen poslaná (ne-null) pole. null = neexistuje.</summary>
    public Todo? Update(Guid id, TodoUpdate patch)
    {
        lock (_lock)
        {
            if (!_todos.TryGetValue(id, out var current))
            {
                return null;
            }

            // `with` = kopie recordu se změněnými poli (≈ model_copy(update=...)).
            var updated = current with
            {
                Title = patch.Title?.Trim() ?? current.Title,
                Description = patch.Description ?? current.Description,
                Done = patch.Done ?? current.Done,
                UpdatedAt = time.GetUtcNow(),
            };
            _todos[id] = updated; // přepis hodnoty pořadí nemění
            return updated;
        }
    }

    /// <summary>false = neexistuje.</summary>
    public bool Delete(Guid id)
    {
        lock (_lock)
        {
            return _todos.Remove(id);
        }
    }
}
