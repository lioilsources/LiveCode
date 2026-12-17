# GOTCHAS — „co to vypíše?" (Python / asyncio)

> Mini programy, které se dávají na pohovoru ústně nebo jako „najdi bug".
> Nejdřív si odpověz nahlas, pak rozklikni. Každý snippet je ověřený na
> Pythonu 3.13 — zkopíruj do souboru a pusť sám (z adresáře `py/`):
>
> ```bash
> mkdir -p run/scratch            # run/ je v .gitignore
> uv run python run/scratch/g.py
> ```
>
> Go analogie jsou u každého — tam, kde Go dělá něco jinak, je past největší.
> Pořadí: 1–9 jazyk, 10–15 asyncio.

---

## 1. Mutable default argument

```python
def add_tag(tag: str, tags: list[str] = []) -> list[str]:
    tags.append(tag)
    return tags


print(add_tag("a"))
print(add_tag("b"))
print(add_tag("c", []))
print(add_tag.__defaults__)
```

<details><summary>Odpověď</summary>

```
['a']
['a', 'b']
['c']
(['a', 'b'],)
```

Default se vyhodnotí **jednou — ve chvíli, kdy se vykoná `def`**, ne při každém
volání. Ten jeden list žije na funkci (`__defaults__`) a každé volání bez
`tags` do něj připisuje. Stejná past bez mutace: `def log(msg, ts=datetime.now())`
— `ts` je čas importu modulu, ne čas volání.

Fix: default `None` a nový objekt až uvnitř:
`def add_tag(tag: str, tags: list[str] | None = None)` + `if tags is None: tags = []`.
V dataclass `field(default_factory=list)` — tam `tags: list[str] = []` spadne
už při definici třídy (`ValueError: mutable default <class 'list'> for field
tags is not allowed: use default_factory`). Lint: ruff `B006`.

Go: default argumenty nemá. Nejblíž je package-level slice, do kterého funkce
appenduje — sdílený stav mezi voláními, jen tady není v kódu vidět.
</details>

---

## 2. Closures: late binding a `nonlocal`

```python
fns = [lambda: i for i in range(3)]
print([f() for f in fns])


def make_counter():
    count = 0

    def inc() -> int:
        count += 1
        return count

    return inc


inc = make_counter()
print(inc())
```

<details><summary>Odpověď</summary>

```
[2, 2, 2]
UnboundLocalError: cannot access local variable 'count' where it is not associated with a value
```

(Z tracebacku je jen poslední řádek.)

1. Closure si pamatuje **proměnnou, ne hodnotu**. `i` se hledá až při volání
   lambdy — a to už smyčka doběhla, `i == 2`. Všechny tři lambdy sdílí jedno `i`.
   Fix: zmrazit hodnotu defaultem `lambda i=i: i` (→ `[0, 1, 2]`) nebo
   `functools.partial`. Typicky: callbacky a tasky vyráběné ve smyčce. Lint: ruff `B023`.
2. Přiřazení **kdekoli** ve funkci dělá ze jména lokální proměnnou pro celou
   funkci. `count += 1` tedy čte lokální `count`, která ještě nemá hodnotu.
   Číst vnější proměnnou closure smí, přiřadit do ní jen s `nonlocal count`
   (na úrovni modulu `global`).

Go: (1) je loop variable capture před Go 1.22 — jenže Python „novou proměnnou
na iteraci" nemá v žádné verzi (v TS `var` vs `let`). (2) V Go closure
zachycenou proměnnou normálně mění; tady bez `nonlocal` ne — narazíš na to
u sdíleného indexu ve worker poolu.
</details>

---

## 3. `is` vs `==`

```python
a = [1, 2, 3]
b = [1, 2, 3]
print(a == b, a is b)

x = 256
y = int("256")
print(x == y, x is y)

x = 257
y = int("257")
print(x == y, x is y)

s = "python"
t = "".join(["py", "thon"])
print(s == t, s is t)
```

<details><summary>Odpověď</summary>

```
True False
True True
True False
True False
```

`==` porovnává **hodnotu** (`__eq__`), `is` **identitu** — jestli obě jména
ukazují na tentýž objekt. Dva stejné listy jsou dva objekty.

Že `256` vyjde `True`, je implementační detail CPythonu: malá celá čísla
(na 3.13 −5 až 256) existují v procesu jen jednou, `257` už vznikne nové.
U stringů podobně — literály se internují, string složený za běhu ne.
⚠️ Dva stejné **literály** v jednom souboru navíc sloučí kompilátor
(`a = 257; b = 257; a is b` → `True`), proto snippet vyrábí hodnoty za běhu.
Na nic z toho se nedá spolehnout.

Pravidlo: `is` jen pro `None` (`x is None`) a sentinely, všechno ostatní `==`.
`x is 5` hlásí `SyntaxWarning: "is" with 'int' literal`; lint: ruff `F632`.

Go: `is` je porovnání pointerů (`p == q`), `==` porovnání hodnot (`*p == *q`).
V Go se nespleteš, protože pointer vidíš v typu — v Pythonu je „pointer" každé jméno.
</details>

---

## 4. Sdílený atribut třídy

```python
class Cart:
    items: list[str] = []

    def add(self, item: str) -> None:
        self.items.append(item)


a = Cart()
b = Cart()
a.add("book")
print(b.items, a.items is Cart.items)


class Counter:
    count = 0


c1 = Counter()
c2 = Counter()
c1.count += 1
print(c1.count, c2.count, Counter.count)
```

<details><summary>Odpověď</summary>

```
['book'] True
1 0 0
```

Hodnota přiřazená v těle třídy patří **třídě**, ne instanci — je jedna pro
všechny (jako `static`). `self.items.append(...)` nic nepřiřazuje: najde
`items` na třídě a zmutuje ho, takže knihu vidí oba košíky.

`c1.count += 1` je naopak **přiřazení**: přečte `Counter.count` (0) a výsledek
uloží jako nový atribut **instance** `c1`. Třída i `c2` zůstanou na nule.
Dvě různá chování pro „stejný" zápis.

Fix: stav instance zakládej v `__init__` (`self.items: list[str] = []`), nebo
`@dataclass` s `field(default_factory=list)`. Výjimka, kterou uvidíš denně:
Pydantic `BaseModel` si default pro každou instanci zkopíruje, tam
`tags: list[str] = []` projde.

Go: package-level proměnná vs pole structu. Python ti dovolí napsat něco, co
vypadá jako pole structu, a je to globál.
</details>

---

## 5. `[[0] * 3] * 3`

```python
grid = [[0] * 3] * 3
grid[0][0] = 1
print(grid)

ok = [[0] * 3 for _ in range(3)]
ok[0][0] = 1
print(ok)
```

<details><summary>Odpověď</summary>

```
[[1, 0, 0], [1, 0, 0], [1, 0, 0]]
[[1, 0, 0], [0, 0, 0], [0, 0, 0]]
```

`* 3` kopíruje **reference**, ne objekty: vnější list obsahuje třikrát
**tentýž** řádek. Vnitřní `[0] * 3` nevadí — `int` je immutable, `row[0] = 1`
jen přepíše odkaz v jednom políčku.

Fix: comprehension, která řádek vytvoří pokaždé znovu —
`[[0] * cols for _ in range(rows)]`. Past číslo jedna u DP tabulek a matic
na HackerRanku.

Go: `row := make([]int, 3); grid := [][]int{row, row, row}` — tři hlavičky
slice nad jedním polem.
</details>

---

## 6. Seznam: mazání při iteraci a `sort()`

```python
nums = [1, 2, 2, 3, 4, 4, 5]
for n in nums:
    if n % 2 == 0:
        nums.remove(n)
print(nums)

result = [3, 1, 2].sort()
print(result)
```

<details><summary>Odpověď</summary>

```
[1, 2, 3, 4, 5]
None
```

`for` nad listem jede podle **indexu**. Když prvek smažeš, zbytek se posune
doleva a další krok jeden prvek **přeskočí** — tady druhou dvojku a druhou
čtyřku. Žádná chyba, jen špatný výsledek (u `dict` aspoň dostaneš
`RuntimeError: dictionary changed size during iteration`).

Fix: postav nový list — `nums = [n for n in nums if n % 2]`. Musíš-li mutovat
ten samý objekt: `nums[:] = [...]`, nebo iteruj přes kopii (`for n in nums[:]`).

`list.sort()` řadí **na místě a vrací `None`** — konvence Pythonu: metoda,
která mutuje, nic nevrací (`append`, `extend`, `reverse`). Seřazenou kopii
vrací `sorted(xs)`. `return items.sort()` je klasický bug.

Go: `slices.Sort` taky řadí na místě — jenže nic nevrací, takže
`x := slices.Sort(s)` kompilátor odmítne. Python `None` mlčky přiřadí.
</details>

---

## 7. Vyčerpaný generátor

```python
squares = (n * n for n in range(4))
print(sum(squares))
print(sum(squares))
print(list(squares))

evens = filter(lambda n: n % 2 == 0, range(6))
print(2 in evens, list(evens))
```

<details><summary>Odpověď</summary>

```
14
0
[]
True [4]
```

Generátor je **iterátor na jedno použití**: drží jen pozici, ne data. Po
prvním průchodu je prázdný — a **nehlásí chybu**; druhý `sum` dostane prázdnou
sekvenci a vrátí 0. `2 in evens` iterátor **spotřebuje** až po první shodu
(0 a 2), na `list` zbyde jen `[4]`.

Stejně se chová `map`, `filter`, `zip`, `enumerate` i otevřený soubor — jsou
to iterátory, ne listy. Naopak `list`, `dict`, `range` jsou *iterable*: `for`
si z nich pokaždé vyrobí nový iterátor.

Fix: potřebuješ-li data dvakrát, zmaterializuj je (`rows = list(gen)`), nebo
předávej funkci, která generátor vyrobí znovu. Typický bug: `len(list(rows))`
do logu a pak prázdný `for row in rows`.

Go: channel — co jednou přečteš, je pryč. Jen channel se ozve blokováním,
generátor mlčí.
</details>

---

## 8. `or` jako default

```python
def page_size(limit: int | None = None) -> int:
    return limit or 20


def page_size_ok(limit: int | None = None) -> int:
    return 20 if limit is None else limit


print(page_size(), page_size(50), page_size(0))
print(page_size_ok(), page_size_ok(50), page_size_ok(0))
print([] or "empty", "" or "anon", 0.0 or 1.5)
```

<details><summary>Odpověď</summary>

```
20 50 20
20 50 0
empty anon 1.5
```

`a or b` vrátí `a`, když je **truthy**, jinak `b`. Falsy je `None`, `False`,
`0`, `0.0`, `""`, `[]`, `{}`, `set()`. `limit or 20` tedy z legitimní nuly
udělá 20.

Python nemá `??`. „Jen když chybí" se píše `x if x is not None else default`.
Klasický bug: `discount = payload.discount or 10` — sleva 0 % se změní na 10 %.
Totéž v podmínkách: `if not items:` platí pro `None` i pro prázdný list,
`if value:` zahodí nulu.

Go: „nezadáno" vs zero value řešíš pointerem (`*int`: `nil` vs `0`). Tady je to
`None` vs `0` a rozliší je jen `is None`. V TS `??` vs `||` (Track D, GOTCHAS #6).
</details>

---

## 9. Čísla: `bool`, float, `round`, `//`

```python
print(True + True, isinstance(True, int), sum([True, False, True]))
print(0.1 + 0.2 == 0.3, 0.1 + 0.2)
print(round(0.5), round(1.5), round(2.5))
print(7 // 2, -7 // 2, -7 % 2, 2**64)
print({1: "int", 1.0: "float", True: "bool"})
```

<details><summary>Odpověď</summary>

```
2 True 2
False 0.30000000000000004
0 2 2
3 -4 1 18446744073709551616
{1: 'bool'}
```

- `bool` je **podtřída `int`**: `True == 1`, `False == 0`. `sum(flags)` je idiom
  pro „kolik jich platí"; ale `isinstance(x, int)` pustí i `True` — při ruční
  kontrole „je to číslo?" vyluč bool zvlášť.
- `float` je IEEE 754 double (jako `float64`). Peníze v **centech jako `int`**
  nebo `decimal.Decimal`; porovnání přes `math.isclose`.
- `round` zaokrouhluje půlky **k sudému** (banker's rounding): `round(2.5) == 2`.
- `//` zaokrouhluje **dolů**, ne k nule: `-7 // 2 == -4`, `-7 % 2 == 1`.
  `/` vrací vždy float.
- `int` nemá omezenou velikost — `2**64` nepřeteče.
- Klíče dictu se porovnávají přes `==` a `hash`: `1 == 1.0 == True`, takže je
  to **jeden klíč**. Zůstane první klíč (`1`) a poslední hodnota (`'bool'`).

Go: `-7 / 2 == -3` a `-7 % 2 == -1`, `math.Round(2.5) == 3`, `int64` přeteče
a `bool` není číslo — čtyři místa, kde algoritmus přepsaný z Go 1:1 dá jiný výsledek.
</details>

---

## 10. Korutina bez `await`

```python
import asyncio


async def save() -> None:
    raise RuntimeError("db down")


async def handler() -> None:
    try:
        save()  # chybí await
        print("saved!")
    except RuntimeError as e:
        print("caught", e)


asyncio.run(handler())
print("still alive")
```

<details><summary>Odpověď</summary>

```
…/run/scratch/g.py:10: RuntimeWarning: coroutine 'save' was never awaited
saved!
still alive
```

(Varování jde na stderr; vynechán je opis řádku 10 a rada
`Enable tracemalloc to get the object allocation traceback`.)

Zavolání `async def` funkce **nic nespustí** — jen vyrobí objekt korutiny.
Tělo `save()` vůbec neběželo, takže nevznikla ani výjimka, `except` nemá co
chytit a handler hlásí `saved!`. Jediná stopa je `RuntimeWarning` ve chvíli,
kdy interpret nepoužitou korutinu zahodí. Proces běží dál, exit code 0.

Fix: `await save()`. Ochrana: mypy hlásí
`Value of type "Coroutine[Any, Any, None]" must be used [unused-coroutine]`.

Go: `go save()` práci spustí hned, stejně jako `save()` v TS (Promise je eager).
Python korutina je lazy — bez `await` / `create_task` se nestane vůbec nic.
V Node by zápis aspoň proběhl a chyba shodila proces; tady ticho.
</details>

---

## 11. `time.sleep` v `async def`

```python
import asyncio
import time


async def ticker() -> None:
    for i in range(3):
        print("tick", i)
        await asyncio.sleep(0.1)


async def handler() -> None:
    print("handler start")
    time.sleep(0.5)  # blokující volání
    print("handler done")


async def main() -> None:
    await asyncio.gather(ticker(), handler())


asyncio.run(main())
```

<details><summary>Odpověď</summary>

```
tick 0
handler start
handler done
tick 1
tick 2
```

Event loop je **jedno vlákno** a tasky se střídají jen na `await`.
`time.sleep(0.5)` žádný `await` není — drží vlákno, takže `ticker` půl vteřiny
nedostane slovo a `tick 1` přijde až po `handler done`. Na serveru: jeden
takový handler a všechny ostatní requesty stojí. Stejně blokuje `requests.get`,
synchronní DB driver nebo CPU smyčka.

Fix: async varianta (`await asyncio.sleep`, `httpx2.AsyncClient`, async
driver), nebo blokující volání poslat do vlákna:
`await asyncio.to_thread(time.sleep, 0.5)` → `tick 0, handler start, tick 1,
tick 2, handler done`. Ve FastAPI stačí napsat endpoint jako obyčejné `def`
— poběží v thread poolu.

Detekce: `asyncio.run(main(), debug=True)` vypíše např.
`Executing <Task …> took 0.503 seconds`; lint: ruff `ASYNC251`.

Go: `time.Sleep` uspí jednu goroutinu a scheduler je preemptivní. V asynciu
preempce není — stejný model jako Node (Track D, lekce D3).
</details>

---

## 12. `gather` při chybě

```python
import asyncio


async def job(name: str, delay: float, fail: bool = False) -> str:
    await asyncio.sleep(delay)
    if fail:
        raise RuntimeError(f"{name} failed")
    print(name, "finished")
    return name


async def main() -> None:
    try:
        await asyncio.gather(job("a", 0.05, fail=True), job("b", 0.1), job("c", 0.15))
    except RuntimeError as e:
        print("caught:", e)
    await asyncio.sleep(0.2)  # server běží dál


asyncio.run(main())
```

<details><summary>Odpověď</summary>

```
caught: a failed
b finished
c finished
```

`gather` při první chybě **přestane čekat** a vyhodí ji, ale ostatní tasky
**neruší** — `b` a `c` doběhnou i se svými vedlejšími efekty (zápis do DB,
odeslaná zpráva), jen jejich výsledek už nikdo nečte.

⚠️ `sleep(0.2)` na konci zastupuje server, který žije dál. Bez něj `main`
skončí hned a `asyncio.run` při úklidu zbylé tasky **zruší** — `b finished`
se nevypíše. Node naopak na rozdělanou práci počká.

Fix: `asyncio.TaskGroup` — při první chybě zruší sourozence, počká na ně
a chybu vyhodí jako `ExceptionGroup`:

```python
    try:
        async with asyncio.TaskGroup() as tg:
            tg.create_task(job("a", 0.05, fail=True))
            tg.create_task(job("b", 0.1))
            tg.create_task(job("c", 0.15))
    except* RuntimeError as eg:
        print("caught:", eg.exceptions)  # caught: (RuntimeError('a failed'),)
```

Chceš všechny výsledky včetně chyb? `gather(..., return_exceptions=True)`
→ `[RuntimeError('a failed'), 'b', 'c']`. `TaskGroup` a `except*` jsou od 3.11.

Go: `gather` ≈ `errgroup` **bez** `WithContext`, `TaskGroup` ≈
`errgroup.WithContext` — jen zrušení nemusíš číst z `ctx.Done()`, přijde samo
jako `CancelledError` v nejbližším `await`.
</details>

---

## 13. Spolknutý `CancelledError`

```python
import asyncio
import time


async def fetch_with_retry() -> str:
    for attempt in range(3):
        try:
            await asyncio.sleep(0.3)  # pomalý downstream
            return "data"
        except:  # holé except — stejně dopadne `except BaseException:`
            print(f"attempt {attempt} failed, retrying")
    return "fallback"


async def main() -> None:
    start = time.perf_counter()
    try:
        async with asyncio.timeout(0.1):
            print(await fetch_with_retry())
    except TimeoutError:
        print("timeout")
    print(f"elapsed {time.perf_counter() - start:.1f}s")


asyncio.run(main())
```

<details><summary>Odpověď</summary>

```
attempt 0 failed, retrying
data
elapsed 0.4s
```

Timeout v asynciu **je zrušení**: `asyncio.timeout(0.1)` po 100 ms zruší task
a zrušení se projeví jako výjimka `CancelledError` vyhozená tam, kde task
zrovna čeká na `await`. Holé `except:` ji chytí jako „další chybu", smyčka jede
dál a druhý pokus v klidu doběhne. Výsledek: žádný `TimeoutError` a volání
s limitem 0,1 s trvalo 0,4 s. Stejně dopadne `task.cancel()` — vrátí `True`,
a task přesto doběhne (`task.cancelled()` → `False`).

Fix: `except Exception:` → `timeout` / `elapsed 0.1s`. `CancelledError` dědí
z `BaseException` právě proto, aby ji `except Exception` nechytil. Chytáš-li
ji kvůli úklidu, vždy ji pošli dál (`raise`); na úklid je lepší `try…finally`
nebo `async with`. Lint: ruff `E722`.

`asyncio.timeout` je od 3.11; starší kód používá `asyncio.wait_for`.

Go: context je taky kooperativní — goroutina, která nečte `ctx.Done()`, se
nezruší. V Go zrušení ignoruješ opomenutím, v Pythonu příliš širokým `except`.
</details>

---

## 14. `create_task` bez vlastníka

```python
import asyncio


async def send_email(user_id: int) -> None:
    await asyncio.sleep(0.01)
    raise RuntimeError(f"smtp down (user {user_id})")


async def handler() -> str:
    asyncio.create_task(send_email(7))  # fire-and-forget
    return "201 Created"


async def main() -> None:
    print(await handler())
    await asyncio.sleep(0.05)
    print("still alive")


asyncio.run(main())
```

<details><summary>Odpověď</summary>

```
201 Created
Task exception was never retrieved
future: <Task finished name='Task-2' coro=<send_email() done, defined at …/g.py:4> exception=RuntimeError('smtp down (user 7)')>
RuntimeError: smtp down (user 7)
still alive
```

(Prostřední tři řádky jdou na stderr; vynechán je traceback mezi nimi.)

Task běží na pozadí a jeho výjimku si **nikdo nevyzvedl** (`await task`,
`task.result()`), takže ji asyncio jen **zaloguje**, když se task uklízí.
Proces nespadne, klient dostal `201` a o chybě se dozvíš jedině z logu.

Druhá past: event loop drží na tasky jen **slabé reference**. Task, na který
si neuložíš odkaz, může garbage collector zahodit **uprostřed práce**.

Fix: task musí mít vlastníka. Buď `TaskGroup`, nebo si odkaz ulož a výsledek
zpracuj v callbacku:

```python
background: set[asyncio.Task[None]] = set()

task = asyncio.create_task(send_email(7))
background.add(task)
task.add_done_callback(background.discard)  # + zalogovat task.exception()
```

Ve FastAPI na „až po odpovědi" `BackgroundTasks`, na cokoli důležitého fronta.
Lint: ruff `RUF006`.

Go: `go sendEmail()` bez `WaitGroup` a bez kanálu na chybu. V Node by unhandled
rejection shodila proces (Track D, GOTCHAS #15); tady služba běží dál a mlčí.
</details>

---

## 15. Check-then-act přes `await`

```python
import asyncio

cache: dict[str, str] = {}
loads = 0


async def load(key: str) -> str:
    global loads
    loads += 1
    await asyncio.sleep(0.01)  # DB / HTTP
    return key.upper()


async def get(key: str) -> str:
    if key not in cache:  # check
        cache[key] = await load(key)  # act — až po await
    return cache[key]


async def main() -> None:
    results = await asyncio.gather(get("user:1"), get("user:1"), get("user:1"))
    print(results, "loads:", loads)


asyncio.run(main())
```

<details><summary>Odpověď</summary>

```
['USER:1', 'USER:1', 'USER:1'] loads: 3
```

V asynciu nejsou data races na úrovni instrukcí — mezi dvěma `await` běží tvůj
kód sám, proto je `loads += 1` bezpečné bez zámku. Jenže `await` je místo, kde
se tasky střídají: první projde `if`, na `await load()` pustí další, a ten
projde **stejným** `if`, protože cache je pořád prázdná. Tři dotazy místo
jednoho (cache stampede).

Fix: mezi kontrolou a zápisem nesmí být `await` — do cache ulož **task**, ne hodnotu:

```python
inflight: dict[str, asyncio.Task[str]] = {}


async def get(key: str) -> str:
    if key not in inflight:
        inflight[key] = asyncio.create_task(load(key))  # check i set bez await
    return await inflight[key]
```

→ `loads: 1`. (Selhaný task z cache vyhoď, jinak cachuješ chybu.) Alternativa:
`asyncio.Lock` a kontrola znovu uvnitř zámku. Stejný tvar má
`if balance >= amount: await charge(); balance -= amount`.

Go: `singleflight.Group`. Race detector tohle nenajde ani v Go — je to logický
race, ne data race.
</details>

---

## Tahák: co si zapamatovat

| # | Pravidlo |
|---|---|
| 1 | default argument se vyhodnotí jednou → default `None`, nový objekt uvnitř |
| 2 | closure vidí proměnnou, ne hodnotu (`lambda i=i:`); přiřazení ven jen s `nonlocal` |
| 3 | `==` na hodnoty, `is` jen na `None` |
| 4 | stav instance do `__init__`, ne do těla třídy |
| 5 | `[[0] * n for _ in range(m)]`, nikdy `[[0] * n] * m` |
| 6 | nemaž z listu, přes který iteruješ; `sort()` vrací `None`, `sorted()` nový list |
| 7 | generátor jde projít jen jednou |
| 8 | defaulty přes `is None`, ne `or` |
| 9 | `bool` je `int`; `//` zaokrouhluje dolů, `round` k sudému; peníze v centech |
| 10 | zavolání `async def` nic nespustí — `await` nebo `create_task` |
| 11 | v `async def` nic blokujícího → `to_thread` nebo `def` endpoint |
| 12 | `gather` nic neruší — `TaskGroup` ano |
| 13 | `CancelledError` nepolykej: `except Exception`, nikdy holé `except` |
| 14 | každý task má vlastníka: ulož si odkaz a vyzvedni chybu |
| 15 | check-then-act přes `await` není atomický → cachuj task, nebo `Lock` |
