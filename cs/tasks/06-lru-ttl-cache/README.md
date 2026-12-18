# Task 06 — Generická LRU cache s TTL + singleflight

**Časový limit: 15 minut** (+5 na `GetOrLoadAsync`) · čisté C# · vzor: `Dictionary` + `LinkedList` jako LRU

Go verze potřebovala `container/list` + mapu + mutex, TS stála na `Map`
(pořadí vložení), Python na `OrderedDict`. C# nic takového hotového nemá:
`Dictionary` pořadí **neslibuje** a `OrderedDictionary<K,V>` (.NET 9) neumí
přesun na konec v O(1). Takže klasika: slovník klíč → uzel `LinkedList`u.
A na rozdíl od asyncia běží metody souběžně na víc vláknech → zámek.

## Zadání

```csharp
public sealed class LruTtlCache<TKey, TValue> where TKey : notnull
{
    public LruTtlCache(int capacity, TimeSpan ttl, TimeProvider? time = null)
    public int Count { get; }                                       // jen platné záznamy
    public bool ContainsKey(TKey key)                               // recency NEMĚNÍ
    public bool TryGet(TKey key, [MaybeNullWhen(false)] out TValue value) // obnoví recency
    public void Set(TKey key, TValue value)                         // TTL od teď; plno → vyhoď LRU
    public bool Remove(TKey key)                                    // true, pokud tam platný záznam byl
    public Task<TValue> GetOrLoadAsync(TKey key, Func<Task<TValue>> loader)
}
```

- `capacity < 1` → `ArgumentOutOfRangeException`. `time` null → `TimeProvider.System`.
- `TryGet` i `Set` jsou **O(1)**. Test pustí 300k operací nad kapacitou 50k a čeká nejvýš 2 s.
- `TryGet` **neprodlužuje** TTL, `Set` ano. Záznam platí, dokud
  `time.GetUtcNow() < čas uložení + ttl`.
- Expirovaný záznam = jako by tam nebyl: `TryGet` → `false`, `ContainsKey` → `false`,
  `Count` ho nepočítá, `Remove` → `false`.
- Uložit jde i `0` a `null` — `TryGet` je odliší od missu.
- Bezpečné pro volání z víc vláken.
- `GetOrLoadAsync`: hit → hodnota; miss → `await loader()`, výsledek uložit.
  **Souběžné missy na stejný klíč sdílí jeden běžící loader** (singleflight).
  Chyba loaderu se necachuje a dostanou ji všichni čekající. Loader běží mimo zámek.

```bash
dotnet test tasks/06-lru-ttl-cache
dotnet test tasks/06-lru-ttl-cache/solution
```

## Co interviewer sleduje

- `Dictionary<TKey, LinkedListNode<Entry>>` + `LinkedList<Entry>`: lookup O(1),
  „touch" = `Remove(node)` + `AddFirst(node)` O(1), eviction = `Last` O(1).
  🧨 `LinkedList.Remove(value)` (hodnota, ne uzel) je **O(n)** scan — proto
  slovník drží uzel. Uzel nese i klíč, jinak při eviction nevíš, co smazat ze slovníku.
- 🧨 `Dictionary` pořadí neslibuje: po `Remove` se uvolněný slot znovu použije
  a nový klíč se ve výčtu objeví „uprostřed". Na pořadí vložení nespoléhej (v Go
  mapa pořadí randomizuje schválně, tady to jen někdy vypadá, že funguje).
- `TryGet(key, out value)` + `[MaybeNullWhen(false)]` je idiomatický C# tvar
  „hodnota, nebo nic". Vracet `TValue?` u generického `TValue` nefunguje, jak čekáš:
  pro `int` je `T?` pořád `int` a miss splyne s uloženou nulou.
- Zámek: `lock` (nově nad `System.Threading.Lock`, .NET 9). 🧨 V `lock` **nejde `await`**
  (CS1996) — a to je dobře: držet zámek přes I/O loaderu by zastavilo všechny.
  Proto: pod zámkem rozhodni, kdo načítá, loader zavolej venku.
- Singleflight = slovník klíč → **`Task<TValue>`**, ne hodnota. `Task` jde awaitovat
  opakovaně a víc čekateli (jako JS Promise; Python korutina ne). Kontrola i zápis
  do `_inflight` pod jedním zámkem, jinak dva missy oba spustí loader.
  `TaskCompletionSource<TValue>(TaskCreationOptions.RunContinuationsAsynchronously)`
  — bez té volby by `SetResult` pustil pokračování čekatelů synchronně na tvém vlákně.
- Úklid `_inflight` při úspěchu i chybě, ať neúspěšný load nezůstane viset navěky.
- `TimeProvider.GetUtcNow()`, ne `DateTime.Now` (lokální čas skáče se změnou času)
  — a hlavně jde v testu vyměnit za `FakeTimeProvider.Advance(...)`.
- Proč `Count` není O(1): pořadí v seznamu je podle použití, ne podle expirace.
- Produkce: `IMemoryCache` (`Microsoft.Extensions.Caching.Memory`: `SizeLimit`,
  `AbsoluteExpirationRelativeToNow`; nad `SizeLimit` ale nový záznam odmítne
  a úklid pustí dávkově na pozadí — přesná LRU to není), `HybridCache` (.NET 9, má vestavěný stampede protection), Redis.
  In-process cache se mezi instancemi rozchází (invalidace).

> Věta na pohovor: **„LRU je slovník klíč → uzel spojového seznamu, touch i eviction jsou O(1), TTL kontroluju líně při čtení a proti cache stampede si pod zámkem držím slovník rozběhnutých `Task`ů."**

<details>
<summary>Hint 1 — tvar dat</summary>

```csharp
sealed class Entry(TKey key, TValue value, DateTimeOffset expiresAt)
{
    public TKey Key { get; } = key;
    public TValue Value { get; set; } = value;
    public DateTimeOffset ExpiresAt { get; set; } = expiresAt;
}

readonly Dictionary<TKey, LinkedListNode<Entry>> _map = [];
readonly LinkedList<Entry> _order = new(); // First = nejčerstvější
readonly Lock _lock = new();
```
</details>

<details>
<summary>Hint 2 — jedna pomocná metoda na expiraci</summary>

`TryGet`, `ContainsKey`, `Remove` i `GetOrLoadAsync` potřebují totéž: „platný uzel,
nebo `null`, a expirovaný rovnou smaž". Napiš to jednou (`Live(key)`), recency v ní
neměň. `TryGet` pak jen přidá `_order.Remove(node); _order.AddFirst(node);`.
</details>

<details>
<summary>Hint 3 — singleflight</summary>

```csharp
TaskCompletionSource<TValue>? flight = null;
Task<TValue>? running;
lock (_lock)
{
    if (TryGetLocked(key, out var cached)) return cached;
    if (!_inflight.TryGetValue(key, out running))
    {
        flight = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _inflight[key] = running = flight.Task;
    }
}
if (flight is null) return await running; // načítá někdo jiný

// jsem vlastník: await loader() v try, pod zámkem Set + _inflight.Remove,
// pak flight.SetResult(value); v catch _inflight.Remove + flight.SetException(e) + throw;
```
</details>
