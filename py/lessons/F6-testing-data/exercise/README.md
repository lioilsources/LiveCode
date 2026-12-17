# Exercise F6 — Users API: repozitář, service, stránkování a testy

**Časový limit: 40 minut** · na pohovoru by tohle byla celá live coding úloha:
*„udělej stránkovaný seznam uživatelů a vytváření, ať se to dá testovat"*.

Dané jsou tvary (`User`, `Page[T]`, `Role`), port `UserRepository` a obě
doménové chyby. Ty píšeš validaci vstupů, in-memory repozitář, tři metody
service a HTTP vrstvu. Kostra se naimportuje a `create_app()` vrátí prázdnou
appku, takže testy padají na 404 a `NotImplementedError: TODO`, ne na importu.

```bash
uv run pytest lessons/F6-testing-data/exercise/test_service.py   # nejdřív unit
uv run pytest lessons/F6-testing-data/exercise                   # pak všechno
```

## Zadání

| Routa | Odpověď | Poznámka |
|---|---|---|
| `GET /users?page&size&role` | `200 {"items", "total", "page", "size"}` | default `page=1`, `size=10`; `size` nejvýš 100; `role` jen `admin` / `member`; řazeno podle `id`; stránka za koncem je `200` s `items: []` |
| `GET /users/{user_id}` | `200 User` | neznámé id → **404** `{"detail": "user 999 not found"}`; `abc` → 422 |
| `POST /users` `{"name", "email", "role"}` | `201 User` + `Location: /users/{id}` | obsazený e-mail → **409** `{"detail": "email … is already taken"}` |

Validace (nevalidní vstup → 422, odpověď skládá FastAPI samo):

- `name`: okrajové mezery pryč, pak 1..100 znaků,
- `email`: okrajové mezery pryč, malými písmeny, tvar `x@y.z` bez mezer, nejvýš 254 znaků,
- neznámé pole v těle i neznámý query parametr je chyba.

```
routy v main.py ──► UserService ──► UserRepository (Protocol = port)
     │                                    ▲
     └─ Depends(get_service)     InMemoryUserRepository  (app.state.repo)
              └─ Depends(get_repo)   ← tady ho test vymění přes dependency_overrides
```

## Soubory

| Soubor | Stav |
|---|---|
| `schemas.py` | `User`, `Page[T]`, `Role` dané; **doplň validaci** do `UserCreate` a `ListUsersQuery` |
| `repository.py` | port `UserRepository` daný; **napiš `InMemoryUserRepository`** |
| `service.py` | chyby dané; **doplň `list_users`, `get_user`, `create_user`** |
| `main.py` | **napiš `get_repo`, `get_service`, routy a překlad chyb** v `create_app()` |
| `test_service.py` | unit testy: vstupní model + service s mockem repozitáře (`create_autospec`) |
| `test_api.py` | API testy přes `TestClient`, čerstvá appka na každý test |

Doporučené pořadí: `schemas.py` → `service.py` (unit testy zelené) →
`repository.py` → `main.py` (API testy zelené). Tak bys to říkal i nahlas:
*„začnu doménou a unit testem, HTTP vrstvu přidám nakonec"*.

Nápověda, když se zasekneš na normalizaci: typ pole může být
`Annotated[str, StringConstraints(strip_whitespace=True, to_lower=True, pattern=...)]`.
`EmailStr` tu není k dispozici (chybí balíček `email-validator`), stačí regulární výraz.

## Co interviewer sleduje

- **Stránkuje repozitář** (`find_page(role=, offset=, limit=)` → `(items, total)`),
  service jen přepočítá `page/size → offset`. V DB to bude `LIMIT/OFFSET`
  a `COUNT(*)`, ne „načti všechno a udělej slice".
- `total` je počet všech záznamů **po filtru**, ne délka stránky.
- Service hází doménové chyby a o HTTP neví. Status kódy přiřazuje jedno místo
  v `main.py` (`add_exception_handler`), ne `try/except` v každé routě.
- Normalizace e-mailu je na **jednom** místě, ve vstupním modelu. Service
  i repozitář už dostávají čistá data, a proto `USER1@x.cz` narazí na `user1@x.cz`.
- Stav vzniká v `create_app()` a žije v `app.state`. Modulová proměnná by
  protekla mezi testy (hlídá to `test_each_app_has_its_own_users`).
- Routy berou data jen přes `Depends`. Jinak by `dependency_overrides` neměl co vyměnit.
- Query parametry jsou jeden model s horní mezí a `extra="forbid"`, ne tři volné argumenty.

Doplňující otázky, na které si připrav odpověď nahlas:

1. Proč je `UserRepository` `Protocol`, a ne abstraktní třída? (structural typing:
   fake ani stub v testu z ničeho nedědí, stačí stejné metody; v Go je to interface)
2. Proč 409, a ne 400 nebo 422, pro obsazený e-mail? (vstup je validní, koliduje
   se **stavem** serveru)
3. Dva souběžné `POST` se stejným e-mailem: co se stane? (oba projdou kontrolou
   `get_by_email` dřív, než první stihne `add` → unique index v DB a překlad
   `IntegrityError` na `EmailTakenError`)
4. Jak vyměníš in-memory za SQL, aniž sáhneš na service a unit testy? (nová
   třída se stejnými metodami, jiný řádek v `create_app()`; session a transakce
   přes `yield` dependency)
5. Kdy bys místo `page/size` nabídl cursor? (feed, velké tabulky, zápisy během listování)

Vzorové řešení: `solution/` — **až po pokusu**:

```bash
uv run pytest lessons/F6-testing-data/exercise/solution
```
