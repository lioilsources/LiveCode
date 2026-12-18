// Task 06 — generická LRU cache s TTL + singleflight. Zadání: README.md.

using System.Diagnostics.CodeAnalysis;

public sealed class LruTtlCache<TKey, TValue>
    where TKey : notnull
{
    /// <summary>capacity &lt; 1 → ArgumentOutOfRangeException. time = null → TimeProvider.System.</summary>
    public LruTtlCache(int capacity, TimeSpan ttl, TimeProvider? time = null)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>Počet platných (neexpirovaných) záznamů.</summary>
    public int Count => throw new NotImplementedException("TODO");

    /// <summary>Je tam platný záznam? Recency NEMĚNÍ.</summary>
    public bool ContainsKey(TKey key)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>Platný záznam → true a hodnota; obnoví recency. TTL neprodlužuje.</summary>
    public bool TryGet(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>Uloží s TTL od teď, klíč je nejčerstvější. Plno → vyhoď nejdéle nepoužitý.</summary>
    public void Set(TKey key, TValue value)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>true, pokud tam platný záznam byl.</summary>
    public bool Remove(TKey key)
    {
        throw new NotImplementedException("TODO");
    }

    /// <summary>Hit → hodnota. Miss → loader, výsledek uložit. Souběžné missy na jeden klíč sdílí jeden loader.</summary>
    public Task<TValue> GetOrLoadAsync(TKey key, Func<Task<TValue>> loader)
    {
        throw new NotImplementedException("TODO");
    }
}
