# Exercise G6 — Users API: EF Core repozitář, service, stránkování a testy

**Časový limit: 45 minut** · na pohovoru by tohle byla celá live coding úloha:
*„udělej stránkovaný seznam uživatelů a vytváření nad databází, ať se to dá testovat"*.

Dané jsou tvary (`User`, `UserDto`, `Paged<T>`), `UsersDb` s unikátním indexem na
e-mailu, port `IUserRepository` a obě doménové výjimky. Ty píšeš validaci vstupů,
repozitář nad EF Core, tři metody service a HTTP vrstvu v `App.Build`. Kostra se
zkompiluje a `App.Build` vrátí appku bez endpointů, takže testy padají na 404
a `NotImplementedException: TODO`, ne na kompilaci.

```bash
dotnet test lessons/G6-testing-data/exercise --filter "FullyQualifiedName~UserServiceTests"        # nejdřív unit
dotnet test lessons/G6-testing-data/exercise --filter "FullyQualifiedName~UserRepositoryTests"     # pak repozitář
dotnet test lessons/G6-testing-data/exercise                                                       # pak všechno
```

## Zadání

| Routa | Odpověď | Poznámka |
|---|---|---|
| `GET /users?page&size&role` | `200 {"items", "total", "page", "size"}` | default `page=1`, `size=10`; `size` nejvýš 100; `role` jen `admin` / `member`; řazeno podle `id`; stránka za koncem je `200` s `items: []` |
| `GET /users/{id:int}` | `200 UserDto` | neznámé id → **404** ProblemDetails s `detail: "user 999 not found"`; `abc` → 404 (routa nesedí) |
| `POST /users` `{"name", "email", "role"}` | `201 UserDto` + `Location: /users/{id}` | obsazený e-mail → **409** s `detail: "email … is already taken"` |

Validace (nevalidní vstup → 400 ProblemDetails s `errors` podle jména vlastnosti, skládá ho `AddValidation`):

- `Name`: povinné, nejvýš 100 znaků; samé mezery = chybí,
- `Email`: povinné, nejvýš 254 znaků, tvar `x@y.z` bez mezer uvnitř,
- `Role`: povinné, `admin` nebo `member`,
- query: `Page >= 1`, `Size` 1..100, `Role` jen `admin` / `member` (nebo vynechat).

Normalizace (ořezat jméno, e-mail oříznout a malými písmeny) je v **service**, na jednom
místě: atributy v .NET kontrolují, nemění. Proto `USER1@x.cz` narazí na `user1@x.cz`.

```
endpointy v App.cs ──► UserService ──► IUserRepository (port)
     │                                      ▲
     └─ parametry handleru z DI      EfUserRepository ──► UsersDb (DbContext, scoped)
                                            ▲                   └─ SQLite :memory: (jedno spojení na appku)
            test: b.Services.AddScoped<IUserRepository, Stub>()  ← přes configure v App.Build
```

## Soubory

| Soubor | Stav |
|---|---|
| `Models.cs` | `User`, `UserDto`, `Paged<T>` dané; **doplň validační atributy** do `CreateUserRequest` a `ListUsersQuery` |
| `UsersDb.cs` | dané: `DbSet<User>`, unikátní index na `Email` |
| `UserRepository.cs` | port `IUserRepository` daný; **napiš `EfUserRepository`** |
| `UserService.cs` | výjimky dané; **doplň `ListUsersAsync`, `GetUserAsync`, `CreateUserAsync`** |
| `App.cs` | **napiš DI, překlad výjimek a endpointy** v `App.Build` |
| `UserServiceTests.cs` | unit testy service s ručním fake repozitářem |
| `UserRepositoryTests.cs` | integrační testy repozitáře nad SQLite `:memory:` |
| `ApiTests.cs` | API testy na TestServeru, čerstvá appka (a DB) na každý test |

Doporučené pořadí: `UserService.cs` (unit testy zelené) → `UserRepository.cs`
(repozitář zelený) → `Models.cs` + `App.cs` (API testy zelené). Tak bys to říkal i nahlas:
*„začnu doménou a unit testem, databázi a HTTP vrstvu přidám potom"*.

## Co interviewer sleduje

- **Stránkuje repozitář** (`FindPageAsync(role, offset, limit)` → `(items, total)`) jako
  `OrderBy` + `Skip/Take` v SQL, ne „načti všechno a udělej slice". Service jen přepočítá
  `page/size → offset`.
- `OrderBy` **před** `Skip/Take`. Bez něj je pořadí nedefinované a EF to hlásí varováním.
- `total` je `CountAsync` se **stejným filtrem** jako stránka, ne délka stránky.
- Čtení s `AsNoTracking()`. Zápis přes `SaveChangesAsync`, unikátnost hlídá **unique index**
  a repozitář překládá `DbUpdateException` na `EmailTakenException`.
- Service hází doménové výjimky a o HTTP neví. Status kódy přiřazuje jedno místo v `App.cs`,
  ne `try/catch` v každém endpointu.
- `configure` v `App.Build` běží **po** výchozích registracích, takže test vymění repozitář.
  Každé `App.Build` = vlastní SQLite spojení = vlastní data (hlídá `EachApp_HasItsOwnDatabase`).
- `CancellationToken` z handleru jde přes service až do EF dotazů.

Doplňující otázky, na které si připrav odpověď nahlas:

1. Proč testy repozitáře běží nad SQLite `:memory:`, a ne nad EF InMemory providerem?
   (InMemory nezná unique index, transakce ani SQL; test duplicitního e-mailu by prošel
   „zeleně" i bez indexu. Nejvěrnější je stejná DB jako produkce přes Testcontainers.)
2. Proč 409, a ne 400, pro obsazený e-mail? (vstup je validní, koliduje se **stavem** serveru)
3. Dva souběžné `POST` se stejným e-mailem: co se stane? (oba projdou `GetByEmailAsync`,
   jeden insert spadne na unique indexu → `DbUpdateException` → `EmailTakenException` → 409)
4. Proč je `UsersDb` scoped a co by se stalo, kdyby byl singleton? (DbContext není thread-safe
   a jeho change tracker by rostl donekonečna; souběžné requesty → „A second operation was started…")
5. Má tu repozitář nad EF smysl, když `DbContext` sám je repository + unit of work?
   (tady ano: port pro unit testy service a jedno místo pro překlad chyb DB; obhaj obě strany)

Vzorové řešení: `solution/` — **až po pokusu**:

```bash
dotnet test lessons/G6-testing-data/exercise/solution
```
