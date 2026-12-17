# Live-coding úlohy na čas — Python / asyncio / FastAPI

Každá úloha: `README.md` (zadání, limit, co interviewer sleduje, hinty pod
`<details>`), kostra, testy a vzorové řešení v `solution/` (kopie testů,
vždy zelené). **`solution/` otevři až po vlastním pokusu**, i neúspěšném.

## Přehled

| # | Úloha | Limit | Co trénuje | Pravděpodobnost |
|---|---|---|---|---|
| 01 | [`01-todo-crud`](01-todo-crud/README.md) | 40 min | FastAPI od nuly: `create_app`, router, service jako dependency, Pydantic modely + validace, 201/204/404/422, `TestClient` | 🔥🔥🔥 skoro jistě něco takového |
| 02 | [`02-map-concurrency`](02-map-concurrency/README.md) | 15 min | `map_with_concurrency` — pool nad `Semaphore` + `TaskGroup`, pořadí výsledků, chyba a zrušení | 🔥🔥🔥 klasická asyncio otázka |
| 03 | [`03-retry-backoff`](03-retry-backoff/README.md) | 15 min | exponential backoff + full jitter, `CancelledError` místo `context`, injektovaný `sleep` | 🔥🔥 |
| 04 | [`04-rate-limit-dependency`](04-rate-limit-dependency/README.md) | 20 min | dependency se stavem, token bucket, `Retry-After`, čas přes `dependency_overrides` | 🔥🔥 |
| 05 | [`05-idempotency-key`](05-idempotency-key/README.md) | 25 min | `Idempotency-Key` na `POST /payments`, replay uložené odpovědi, 409 pro souběžný duplikát, 422 pro stejný klíč s jiným tělem | 🔥🔥 (seniorní pozice) |
| 06 | [`06-lru-ttl-cache`](06-lru-ttl-cache/README.md) | 15 min | generická třída, `OrderedDict` jako LRU, TTL s injektovanými hodinami, async `get_or_load` se singleflight | 🔥🔥 |
| 07 | [`07-paginated-aggregate`](07-paginated-aggregate/README.md) | 15 min | `httpx2` klient, stránkování (`page`, `total_pages`), `raise_for_status`, peníze v centech, `MockTransport` | 🔥🔥 (i HackerRank) |
| 08 | [`08-orders-service`](08-orders-service/README.md) | 35 min | service se závislostí, atomická rezervace, doménové chyby → exception handlery, unit test s fake | 🔥🔥🔥 |

Doporučené pořadí v týdnu: **01 → 02 → 08 → 07 → 03 → 06 → 04 → 05**.
Den před pohovorem: 01 a 02 znovu z prázdné stránky, nic nového.

```bash
cd py
uv run pytest tasks/02-map-concurrency            # tvoje řešení
uv run pytest tasks/02-map-concurrency/solution   # referenční
uv run pytest --solutions                         # všechna referenční řešení
uv run pytest tasks/01-todo-crud -x -k patch      # průběžně při psaní: stop na první chybě, jen testy s „patch" v názvu
uv run bin/typecheck tasks/02-map-concurrency     # mypy --strict nad tvým řešením
```

Pozn.: `uv run pytest tasks/01-todo-crud` adresář `solution/` přeskočí sám.
Spustí se, jen když na něj ukážeš cestou nebo dáš `--solutions`.

## Jak řešit (stejný rytmus jako na pohovoru)

1. **Stopky** na limit úlohy. Když vyprší, dopiš do `PROGRESS.md`, kde ses
   zasekl, a pak teprve `solution/`.
2. **Nahlas zopakuj zadání** a polož 2–3 doplňující otázky (co když je vstup
   prázdný? co vrací chyba? je to idempotentní?). Zapiš si edge cases jako
   komentáře — interviewer vidí, že na ně myslíš, i když na ně nezbude čas.
3. **Kostra** — modely, signatury s type hinty, těla `raise NotImplementedError`.
   U FastAPI: Pydantic modely → service → router → zapojit v `create_app()`.
   Spusť, ať to „žije".
4. **Happy path** — nejjednodušší funkční verze, pusť testy.
5. **Validace a chyby** — omezení v modelech, 404/409/422, hraniční případy.
6. **Testy / úklid** — u live codingu stačí říct, co bys testoval; tady
   je máš hotové, tak je pouštěj průběžně, ne až na konci.
7. Poslední 2–3 minuty: **co bys udělal v produkci** (DB, transakce,
   Redis, logování, metriky, víc workerů a instancí).

## Co interviewer na Python/FastAPI live codingu chce slyšet

- [ ] Type hinty všude a `mypy --strict` čisté: žádné `Any`, `X | None` přiznané v signatuře.
      Hinty za běhu **nic nevynucují**.
- [ ] Proto validace vstupu na hranici: Pydantic model, ne `dict` a ruční `if`.
      Víš o lax módu (`"123"` → `123`) a o `extra="forbid"`.
- [ ] Tenký handler, logika v service, závislosti přes `Depends`; čas, náhoda
      a externí API injektovatelné kvůli testům.
- [ ] Správné HTTP kódy: 201 create, 204 bez těla, **422** validace (FastAPI, ne 400), 404,
      409 konflikt stavu, 429.
- [ ] Doménové výjimky vs. `HTTPException` — a kde se mapují (exception handler).
- [ ] Event loop: jedno vlákno, korutina sama neběží (až `await` nebo task), `gather` nemá
      limit a při chybě nic neruší, blokující volání v `async def` zastaví všechny requesty
      (`def` handler běží v threadpoolu). GIL: vlákna CPU práci nezrychlí.
- [ ] Zrušení je `CancelledError` v místě `await` (= Go `context`) a nepolyká se:
      `except Exception`, nikdy holé `except:`. Deadline přes `asyncio.timeout()`.
- [ ] Odchozí HTTP: `httpx2` klient s `timeout=` a `raise_for_status()` — na 4xx/5xx sám nehází.
- [ ] Souběh i v jednom vlákně: mezi dvěma `await` se může stát cokoli
      (check-then-act přes `await` = race) → `asyncio.Lock`, u DB transakce / atomický `UPDATE … WHERE`.
- [ ] Idempotence a retry: co je bezpečné opakovat, jitter, Idempotency-Key.
- [ ] Testy: `pytest` fixtures, fake místo mocku, `TestClient`, `dependency_overrides`
      pro hodiny a konfiguraci, nová aplikace z `create_app()` na každý test.
- [ ] Python pasti, které v Go nejsou: mutable default argument, `x or default` místo
      `is None`, stav v globální proměnné modulu.
- [ ] Peníze ne jako float; ID jako UUID; čas jako `datetime` v UTC se zónou, v API ISO string.
