# Task 02 — asyncio pool (`map_with_concurrency`)

**Časový limit: 15 minut** · čistý Python / asyncio · vzor: worker pool = `errgroup.WithContext` + `SetLimit`

Klasika na Python pohovoru: „máme 10 000 URL, stáhni je, ale max 5 naráz".
`await asyncio.gather(*(fn(x) for x in items))` spustí **všech 10 000 hned** — to
je přesně ta odpověď, kterou interviewer chce slyšet, že nedáš.

## Zadání

```python
async def map_with_concurrency[T, R](
    items: Sequence[T],
    limit: int,
    fn: Callable[[T], Awaitable[R]],
) -> list[R]
```

- Nejvýš `limit` volání `fn` běží zároveň a limit se opravdu využije: jakmile
  jedno volání doběhne, startuje další (pool, ne dávky po `limit`).
- Výsledek ve **stejném pořadí** jako `items`, bez ohledu na pořadí dokončení.
- `limit < 1` → `ValueError`, dřív než se cokoli spustí. Prázdný vstup → `[]`.
- Při první chybě z `fn`:
  1. volající dostane **tu samou výjimku**, ne `ExceptionGroup`;
  2. rozběhnutá volání dostanou `CancelledError` a **počká se na ně** — když
     `map_with_concurrency` skončí, na pozadí neběží nic;
  3. žádná další položka už **nedoběhne**. Přesně: žádné další `fn` se nedostane
     za svůj první `await` (viz Hint 3).
- Zrušení volajícího (`task.cancel()`, `asyncio.timeout`) zruší i rozběhnutá volání.

```bash
uv run pytest tasks/02-map-concurrency            # tvoje řešení
uv run pytest tasks/02-map-concurrency/solution   # referenční
```

## Co interviewer sleduje

- Víš, proč `gather(*map)` nestačí, a kdy práce startuje: korutina po `fn(x)`
  **neběží** (Promise v JS ano, `go f()` taky), rozběhne ji až task. Limit musí
  řídit, *kdy* se `fn` zavolá.
- `gather` vs `TaskGroup`: `gather` při chybě vrátí výjimku hned, ale ostatní
  **neruší** a nechá je běžet na pozadí. `TaskGroup` sourozence zruší a počká na
  ně (= `errgroup.WithContext`). Daň: chyba přijde zabalená v `ExceptionGroup`.
- Na rozdíl od JS jde rozběhnutá práce **zrušit**: `CancelledError` vyletí v místě
  `await`. Nikdy ji nespolkneš (`except Exception` ji nechytí, holé `except:` ano).
- Sdílený stav bez zámku a umíš říct proč (jedno vlákno, přepíná se jen na
  `await`) — v Go bys potřeboval channel nebo mutex.
- Bonus: semafor = O(n) tasků, workeři nad frontou (`asyncio.Queue`, sdílený iterátor) = O(limit);
  `gather(..., return_exceptions=True)` jako `allSettled`, když jedna chyba nemá
  shodit zbytek.

<details>
<summary>Hint 1 — tvar</summary>

`sem = asyncio.Semaphore(limit)` a vnitřní `async def run(item)`, která dělá
`async with sem: return await fn(item)`. Tasky vytvoř všechny hned, čekat budou
na semaforu:

```python
async with asyncio.TaskGroup() as tg:
    tasks = [tg.create_task(run(item)) for item in items]
return [t.result() for t in tasks]
```

Pořadí výsledků drží seznam tasků.
</details>

<details>
<summary>Hint 2 — chyba</summary>

`TaskGroup` při chybě zruší ostatní tasky, počká na ně a vyhodí
`ExceptionGroup`, i když selhal jediný task. Původní chybu vybal:

```python
except ExceptionGroup as group:
    raise group.exceptions[0] from None
```

`except*` se hodí, když chceš z jedné skupiny obsloužit víc typů chyb zvlášť.
Tady chceš jednu konkrétní výjimku, takže stačí obyčejné `except`.
</details>

<details>
<summary>Hint 3 — worker pool jako v Go a proč „za první await"</summary>

Druhý tvar: `limit` workerů nad sdíleným iterátorem `todo = iter(enumerate(items))`,
každý dělá `for index, item in todo: results[index] = await fn(item)`. `next()`
neobsahuje `await`, takže si dva workeři nevezmou stejnou položku.

⚠️ Semafor + `TaskGroup` po chybě ještě jedno čekající volání odstartuje:
padající task při odchodu z `async with sem` uvolní místo dřív, než `TaskGroup`
stihne ostatní zrušit. To volání doběhne jen k prvnímu `await`, kde dostane
`CancelledError`. Proto zadání říká „nedoběhne", ne „nezačne". V Go je to
podobné: `g.Go` čekající na místo v `errgroup.SetLimit` se po chybě spustí taky
a zrušený `ctx` si funkce musí zkontrolovat sama.
</details>
