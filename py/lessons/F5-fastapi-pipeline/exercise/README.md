# Exercise F5 — auth, current user, obálka, doménové chyby, request id

**Časový limit: 40 minut** · typická „druhá půlka" live codingu: *„service máš,
teď kolem ní postav HTTP vrstvu s autentizací a jednotným formátem odpovědí"*.

Hotové a **neměnné** jsou dva soubory: `errors.py` (doménové chyby) a
`projects.py` (`ProjectService` nad dataclass `Project`). Ani jeden neimportuje
FastAPI. Ty píšeš `auth.py::get_current_user` a celý `main.py`. Kostra se
naimportuje a `create_app()` vrátí prázdnou appku, takže testy padají na 404,
ne na importu.

```bash
uv run pytest lessons/F5-fastapi-pipeline/exercise
```

## Zadání

Uživatelé a klíče jsou v `auth.py` (`key-alice` → `u1`, `key-bob` → `u2`).

| Routa | Odpověď | Poznámka |
|---|---|---|
| `GET /health` | `200 {"status": "ok"}` | veřejná, bez obálky |
| `GET /me` | `200 {"data": {"id", "name"}}` | přihlášený uživatel |
| `GET /projects` | `200 {"data": [ProjectOut, …]}` | jen projekty přihlášeného |
| `GET /projects/{project_id}` | `200 {"data": ProjectOut}` | cizí → 403, neznámý → 404 |
| `POST /projects` `{"name": "…"}` | `201 {"data": ProjectOut}` | `name` aspoň 1 znak; owner = přihlášený |

| Kde | Co napsat |
|---|---|
| `auth.py` | `get_current_user`: hlavička `X-API-Key` → `User` z `API_KEYS`; chybí / neznámý → **401**, detail `"invalid or missing API key"`, hlavička `WWW-Authenticate: APIKey` |
| `main.py` — modely | `Envelope[T]` (`data: T`), `ProjectOut` (`id`, `name`, `owner_id` — **bez** `deploy_token`), `ProjectCreate` |
| `main.py` — routy | veřejný router + router chráněný **jednou** dependency; service si handler bere z `app.state.projects` přes dependency |
| `main.py` — middleware | request id: `X-Request-ID` převezmi nebo vygeneruj, ulož do `request.state.request_id`, vrať v hlavičce **každé** odpovědi |
| `main.py` — chyby | `NotFoundError` → 404, `AccessDeniedError` → 403, validace → 422; všechny tři ve tvaru `{"error": {"code", "message", "request_id"}}` (validace má `code` `"VALIDATION"`) |

401 z dependency zůstává v defaultním tvaru `{"detail": …}`.

## Co interviewer sleduje

- Auth je **dependency na routeru**, ne middleware: middleware neví, která routa
  poběží, a `raise HTTPException` v něm skončí jako holá 500.
- 401 (nevím, kdo jsi) má hlavičku `WWW-Authenticate`; 403 (nesmíš) tu vzniká
  v doméně jako `AccessDeniedError`, ne v auth vrstvě.
- `/health` je veřejná tím, **kam** jsi dependency pověsil. Žádný `@Public()`.
- Service hází doménové chyby bez HTTP; status přiřazuje jedno místo
  (`@app.exception_handler(DomainError)`).
- `response_model=Envelope[ProjectOut]` ořízne `deploy_token` a zároveň popíše
  odpověď v OpenAPI. Ruční skládání dictů ani obalování v middleware ne.
- Stav je v `app.state`, vzniká v `create_app()`. Globální proměnná modulu by
  protekla mezi testy.
- Request id jde z middleware do exception handleru přes `request.state`.

Doplňující otázky, na které si připrav odpověď nahlas:

1. Jak sjednotíš i 401 a 404 z routeru do tvaru `{"error": …}`? (handler na
   `starlette.exceptions.HTTPException`; ten z `fastapi` routerové 404 nechytí)
2. Co uvidí klient, když service hodí `RuntimeError`? Bude mít ta odpověď
   `X-Request-ID`? (holá 500 z `ServerErrorMiddleware`, která stojí **vně**
   tvého middleware → hlavičku nemá)
3. Jak dostaneš request id do každého log řádku, i ze service? (`ContextVar`
   nastavená v middleware + `logging.Filter`)
4. Kam bys dal rate limit per API klíč? (dependency za `get_current_user` —
   zná uživatele; počítadlo v Redisu, protože workerů je víc)

Vzorové řešení: `solution/` — **až po pokusu**:

```bash
uv run pytest lessons/F5-fastapi-pipeline/exercise/solution
```
