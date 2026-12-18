// Task 06 — generická LRU cache s TTL + singleflight. Vzorové řešení.

using System.Diagnostics.CodeAnalysis;

public sealed class LruTtlCache<TKey, TValue>
    where TKey : notnull
{
    // Uzel spojového seznamu nese klíč, aby šel při eviction smazat i ze slovníku.
    sealed class Entry(TKey key, TValue value, DateTimeOffset expiresAt)
    {
        public TKey Key { get; } = key;
        public TValue Value { get; set; } = value;
        public DateTimeOffset ExpiresAt { get; set; } = expiresAt;
    }

    readonly int _capacity;
    readonly TimeSpan _ttl;
    readonly TimeProvider _time;

    // Slovník = O(1) lookup, LinkedList = O(1) přesun a odebrání (máme v ruce uzel).
    // Začátek seznamu = nejčerstvější, konec = kandidát na vyhození.
    readonly Dictionary<TKey, LinkedListNode<Entry>> _map = [];
    readonly LinkedList<Entry> _order = new();
    readonly Dictionary<TKey, Task<TValue>> _inflight = [];

    // Na rozdíl od asyncia běží metody souběžně na víc vláknech → zámek.
    // System.Threading.Lock (.NET 9) je dedikovaný typ pro `lock`.
    readonly Lock _lock = new();

    public LruTtlCache(int capacity, TimeSpan ttl, TimeProvider? time = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
        _ttl = ttl;
        _time = time ?? TimeProvider.System;
    }

    public int Count
    {
        get
        {
            lock (_lock)
            {
                // O(n): pořadí v seznamu je podle použití, ne podle expirace.
                var now = _time.GetUtcNow();
                return _order.Count(e => now < e.ExpiresAt);
            }
        }
    }

    public bool ContainsKey(TKey key)
    {
        lock (_lock)
        {
            return Live(key) is not null;
        }
    }

    public bool TryGet(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        lock (_lock)
        {
            return TryGetLocked(key, out value);
        }
    }

    public void Set(TKey key, TValue value)
    {
        lock (_lock)
        {
            SetLocked(key, value);
        }
    }

    public bool Remove(TKey key)
    {
        lock (_lock)
        {
            var node = Live(key);
            if (node is null)
            {
                return false;
            }

            Drop(node);
            return true;
        }
    }

    public async Task<TValue> GetOrLoadAsync(TKey key, Func<Task<TValue>> loader)
    {
        Task<TValue>? running;
        TaskCompletionSource<TValue>? flight = null;
        lock (_lock)
        {
            if (TryGetLocked(key, out var cached))
            {
                return cached;
            }

            // Kontrola i zápis do _inflight pod jedním zámkem — jinak dva missy oba spustí loader.
            if (!_inflight.TryGetValue(key, out running))
            {
                flight = new TaskCompletionSource<TValue>(TaskCreationOptions.RunContinuationsAsynchronously);
                _inflight[key] = running = flight.Task;
            }
        }

        if (flight is null)
        {
            // Někdo už načítá → nepouštěj druhý loader, počkej na jeho výsledek.
            // (`await` uvnitř `lock` nejde, CS1996 — proto až tady.)
            return await running;
        }

        try
        {
            // Loader běží MIMO zámek: držet zámek přes I/O by zablokovalo všechny.
            var value = await loader();
            lock (_lock)
            {
                SetLocked(key, value);
                _inflight.Remove(key);
            }

            flight.SetResult(value);
            return value;
        }
        catch (Exception e)
        {
            // Chyba se necachuje: klíč z _inflight pryč, další volání zkusí loader znovu.
            lock (_lock)
            {
                _inflight.Remove(key);
            }

            flight.SetException(e); // čekající dostanou stejnou výjimku
            throw;
        }
    }

    bool TryGetLocked(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        var node = Live(key);
        if (node is null)
        {
            value = default;
            return false;
        }

        // „Touch": přesun na začátek, O(1), protože uzel máme.
        _order.Remove(node);
        _order.AddFirst(node);
        value = node.Value.Value;
        return true;
    }

    void SetLocked(TKey key, TValue value)
    {
        var expiresAt = _time.GetUtcNow() + _ttl;
        if (_map.TryGetValue(key, out var node))
        {
            // Přepis: nová hodnota, nové TTL a klíč je zase nejčerstvější.
            node.Value.Value = value;
            node.Value.ExpiresAt = expiresAt;
            _order.Remove(node);
            _order.AddFirst(node);
            return;
        }

        _map[key] = _order.AddFirst(new Entry(key, value, expiresAt));
        while (_map.Count > _capacity)
        {
            Drop(_order.Last!); // nejdéle nepoužitý
        }
    }

    /// <summary>Platný uzel, nebo null. Expirovaný rovnou smaže. Recency nemění.</summary>
    LinkedListNode<Entry>? Live(TKey key)
    {
        if (!_map.TryGetValue(key, out var node))
        {
            return null;
        }

        if (_time.GetUtcNow() >= node.Value.ExpiresAt)
        {
            Drop(node);
            return null;
        }

        return node;
    }

    void Drop(LinkedListNode<Entry> node)
    {
        _order.Remove(node);
        _map.Remove(node.Value.Key);
    }
}
