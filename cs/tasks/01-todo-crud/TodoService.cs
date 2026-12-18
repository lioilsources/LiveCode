// Task 01 — logika a úložiště. O HTTP tu nepadne ani slovo. Zadání: README.md.

/// <summary>In-memory úložiště. Jedna instance na aplikaci. TODO: hodiny (TimeProvider) z DI.</summary>
public sealed class TodoService
{
    public Todo Create(TodoCreate input)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>V pořadí vytvoření. Nejdřív filtr, potom stránka.</summary>
    public IReadOnlyList<Todo> List(bool? done, int limit, int offset)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>null = neexistuje.</summary>
    public Todo? Get(Guid id)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>Změní jen poslaná (ne-null) pole. null = neexistuje.</summary>
    public Todo? Update(Guid id, TodoUpdate patch)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>false = neexistuje.</summary>
    public bool Delete(Guid id)
    {
        throw new NotImplementedException("TODO");
    }
}
