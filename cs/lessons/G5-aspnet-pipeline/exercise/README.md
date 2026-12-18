# Exercise G5 — API klíč, current user, obálka, doménové chyby, request id

**Časový limit: 40 minut** · typická „druhá půlka" live codingu: *„service máš,
teď kolem ní postav HTTP vrstvu s autentizací a jednotným formátem chyb"*.
C# dvojče Python exercise F5.

Hotové a **neměnné** jsou dva soubory: `Errors.cs` (doménové výjimky) a
`Projects.cs` (`IProjectService` + `ProjectService` nad recordem `Project`). Ani
jeden nezná ASP.NET Core. Ty píšeš `Auth.cs` (`ApiKeyHandler`, `ToUser`) a
`App.cs`. Kostra se zkompiluje a `App.Build()` vrátí appku bez rout, takže testy
padají na 404, ne na kompilaci.

```bash
cd cs
dotnet test lessons/G5-aspnet-pipeline/exercise
```

## Zadání

Uživatelé a klíče jsou v `Auth.cs` (`key-alice` → `u1`, `key-bob` → `u2`).

| Routa | Odpověď | Poznámka |
|---|---|---|
| `GET /health` | `200 {"status":"ok"}` | veřejná, bez obálky |
| `GET /me` | `200 {"data":{"id","name"}}` | přihlášený uživatel |
| `GET /projects` | `200 {"data":[ProjectOut, …]}` | jen projekty přihlášeného |
| `GET /projects/{projectId}` | `200 {"data":ProjectOut}` | cizí → 403, neznámý → 404 |
| `POST /projects` `{"name":"…"}` | `201 {"data":ProjectOut}` + `Location: /projects/{id}` | `name` povinné; owner = přihlášený |

| Kde | Co napsat |
|---|---|
| `Auth.cs` | `ApiKeyHandler`: hlavička `X-Api-Key` → claims `NameIdentifier` + `Name`; chybí → `NoResult`, neznámý → `Fail`; challenge = **401** + `WWW-Authenticate: ApiKey`. `ToUser(this ClaimsPrincipal)` |
| `App.cs` — DTO | `Envelope<T>(T Data)`, `ProjectOut(Id, Name, OwnerId)` — **bez** `DeployToken`, `ProjectCreate([Required] string Name)`; všechno `public` |
| `App.cs` — chyby | `IExceptionHandler`: `NotFoundException` → 404, `AccessDeniedException` → 403, ProblemDetails s `detail` a extension `code`; neznámá výjimka → default 500 bez textu |
| `App.cs` — request id | `X-Request-Id` převezmi nebo vygeneruj, ulož do `HttpContext.Items`, vrať v hlavičce **každé** odpovědi (i 401, 404, 500) |
| `App.cs` — ProblemDetails | **každý** ProblemDetails (doménový, validační, 401, 404 z routingu, 500) nese `requestId` |
| `App.cs` — routy | `/health` veřejná, ostatní ve skupině s `RequireAuthorization()` na **jednom** místě |

Všechny chyby jsou `application/problem+json`. Validace je `AddValidation()` (400 s `errors.Name`),
rozbitý JSON nebo `{"name":7}` je 400 z bindingu.

## Co interviewer sleduje

- Autentizace je **`AuthenticationHandler`**, ne `if` v každém handleru; 401 je
  **challenge** schématu (s `WWW-Authenticate`), 403 tu vzniká v doméně jako
  `AccessDeniedException`, ne v auth vrstvě.
- `/health` je veřejná tím, **kam** jsi `RequireAuthorization` pověsil (skupina).
  Kdo zapne fallback policy, musí ji otevřít `AllowAnonymous()`.
- Service hází doménové výjimky bez HTTP; status přiřazuje **jedno místo**
  (`IExceptionHandler`). Žádný `try/catch` v handlerech.
- Request id je **vnější** middleware a hlavičku nastavuje v `Response.OnStarting`:
  `UseExceptionHandler` před zápisem 500 vyčistí hlavičky nastavené dřív.
- `requestId` v těle přidává `CustomizeProblemDetails` — jedno místo pro
  výjimky, validaci i prázdné 401/404 doplněné `UseStatusCodePages`.
- `ProjectOut` ořízne `DeployToken`; serializovat doménový `Project` by ho vyneslo ven.
- `IProjectService` je singleton registrovaný v `App.Build` (čerstvá appka =
  čerstvý stav) a test ho umí nahradit, protože `configure` se volá až po
  defaultních registracích.

Doplňující otázky, na které si připrav odpověď nahlas:

1. Proč nepřihlášený s prázdným tělem dostane 401, a ne 400? (autorizace je
   middleware před endpointem; validace je endpoint filtr)
2. Co uvidí klient, když service hodí `InvalidOperationException`, a ponese ta
   odpověď `X-Request-Id`? (500 ProblemDetails bez textu výjimky; hlavičku jen
   když ji nastavuješ v `OnStarting`)
3. Jak bys místo API klíče ověřoval JWT? (`AddJwtBearer` — authority, audience,
   validace podpisu; handler i 401/403 zůstanou stejné, mění se jen schéma)
4. Kam bys dal rate limit per API klíč? (`AddRateLimiter` s partition podle
   `ctx.User.Identity.Name`, `UseRateLimiter` za autentizací; víc instancí →
   sdílený stav v Redisu nebo na gateway)

Vzorové řešení: `solution/` — **až po pokusu**:

```bash
dotnet test lessons/G5-aspnet-pipeline/exercise/solution
```
