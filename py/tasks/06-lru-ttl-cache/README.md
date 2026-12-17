# Task 06 — Generická LRU cache s TTL + singleflight

**Časový limit: 15 minut** (+5 na `get_or_load`) · čistý Python + asyncio · vzor: `OrderedDict` jako LRU

Go verze potřebovala `RWMutex` a goroutinu na expiraci. V asyncio zámek
nepotřebuješ (jedno vlákno, metody bez `await` nikdo nepřeruší) a expiraci
uděláš líně při čtení. TS verze stála na `Map`, tady je to `OrderedDict`.

## Zadání

```python
class LruTtlCache[K, V]:
    def __init__(self, capacity: int, ttl_seconds: float,
                 clock: Callable[[], float] = time.monotonic) -> None
    def __len__(self) -> int                 # jen platné záznamy
    def __contains__(self, key: K) -> bool   # `key in cache`; recency NEMĚNÍ
    def get(self, key: K) -> V | None        # obnoví recency; expirovaný → None
    def set(self, key: K, value: V) -> None  # TTL od teď; plno → vyhoď nejdéle nepoužitý
    def delete(self, key: K) -> bool         # True, pokud tam platný záznam byl
    async def get_or_load(self, key: K, loader: Callable[[], Awaitable[V]]) -> V
```

- `capacity < 1` → `ValueError`.
- `get` **neprodlužuje** TTL, `set` ano. Záznam platí, dokud `clock() < čas uložení + ttl_seconds`.
- Expirovaný záznam = jako by tam nebyl: `get` → `None`, `in` → `False`,
  `len` ho nepočítá, `delete` → `False`.
- Uložit jde i `0` / `""` / `False`.
- `get_or_load`: hit → hodnota; miss → `await loader()`, výsledek uložit.
  **Souběžné missy na stejný klíč sdílí jeden běžící loader** (singleflight).
  Chyba loaderu se necachuje a dostanou ji všichni čekající.
- Čas jen přes `clock`.

```bash
uv run pytest tasks/06-lru-ttl-cache
uv run pytest tasks/06-lru-ttl-cache/solution
```

## Co interviewer sleduje

- Znáš `OrderedDict`: `move_to_end(key)` = „touch", `popitem(last=False)` =
  nejstarší pryč, obojí O(1). Žádný vlastní spojový seznam.
- Jde to i s obyčejným `dict`: od 3.7 drží **pořadí vložení**, takže
  `d[key] = d.pop(key)` přesune klíč na konec a `next(iter(d))` je nejstarší.
  `OrderedDict` je ale správná volba: `next(iter(d))` musí přeskákat díry po
  smazaných klíčích na začátku tabulky, `popitem(last=False)` jde rovnou na místo.
- 🧨 Přepis existujícího klíče (`d[key] = …`) jeho pozici **nemění**, v `dict`
  ani v `OrderedDict`. Bez `move_to_end` v `set` vyhodíš čerstvě zapsaný klíč.
- `get` vrací `V | None`, proto `if not value` je bug pro `0`. A `None` jako
  hodnotu od missu nerozlišíš: buď ji zakážeš, nebo sentinel (`_MISSING = object()`).
- Singleflight = slovník klíč → **`Task`**, ne hodnota. ⚠️ Korutinu jde awaitnout
  jen jednou (`RuntimeError: cannot reuse already awaited coroutine`), `Task` a
  `Future` opakovaně. JS `Promise` se chová jako `Task`, proto v TS stačila
  `Map<K, Promise<V>>`.
- Race bez vláken: „podívej se do cache → `await loader()` → ulož" pustí mezi
  kontrolou a zápisem ostatní. Kontrola a zápis do `inflight` musí proběhnout
  bez `await` mezi nimi.
- Úklid ve `finally`, ať neúspěšný task nezůstane v `inflight` navěky.
- Bonus: zrušení jednoho čekajícího. Holé `await task` pošle `CancelledError`
  i do sdíleného tasku a shodí načítání všem, `await asyncio.shield(task)` ne
  (Go: `singleflight.DoChan` + `select` na `ctx.Done()`).
- `clock` je `time.monotonic`, ne `time.time` (skáče s NTP). Go má monotónní
  složku schovanou v `time.Now()`.
- Proč `len` není O(1): pořadí je podle použití, ne podle expirace.
- Produkce: `cachetools.TTLCache`, `functools.lru_cache` (jen sync, bez TTL),
  Redis. In-process cache se mezi instancemi rozchází (invalidace).

> Věta na pohovor: **„LRU je `OrderedDict` s `move_to_end` a `popitem(last=False)`, TTL kontroluju líně při čtení a proti cache stampede si držím slovník rozběhnutých tasků."**

<details>
<summary>Hint 1 — eviction</summary>

```python
self._entries[key] = entry
self._entries.move_to_end(key)
while len(self._entries) > self._capacity:
    self._entries.popitem(last=False)
```
</details>

<details>
<summary>Hint 2 — jedna pomocná metoda na expiraci</summary>

`get`, `in`, `delete` i `get_or_load` potřebují totéž: „platný záznam, nebo
`None`, a expirovaný rovnou smaž". Napiš to jednou (`_live(key)`), recency v ní
neměň. `get` pak jen přidá `move_to_end`.
</details>

<details>
<summary>Hint 3 — singleflight</summary>

```python
task = self._inflight.get(key)
if task is None:
    task = asyncio.create_task(self._load(key, loader))
    self._inflight[key] = task  # synchronně, před prvním await
return await task
```

`_load` je korutina s `try: value = await loader(); self.set(key, value); return value`
a `finally: del self._inflight[key]`. Slovník zároveň drží na task referenci,
takže ho garbage collector nesebere za běhu.
</details>
