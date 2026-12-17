# Exercise F1 — platební události jako union dataclass + `match`

**Časový limit: 30 minut.** Typy jsou dané v `payments.py`, ty píšeš šest funkcí.
Kostra se naimportuje a hází `NotImplementedError("TODO")`.

Platební brána posílá události. Částky jsou v **haléřích/centech** (celá čísla) —
nikdy nepočítej peníze ve floatech. Je to Python verze exercise z Tracku D:
místo discriminated union s `kind` máš **union frozen dataclass**, místo
`switch (e.kind)` **`match`**.

| Události (`PaymentEvent`) | Stavy (`PaymentState`) |
|---|---|
| `Authorized(payment_id, amount, currency)` | `Initial()` |
| `Captured(payment_id, amount=None)` | `AuthorizedState(amount, currency)` |
| `Refunded(payment_id, amount, reason=None)` | `CapturedState(captured, refunded, currency)` |
| `Failed(payment_id, code)` | `RefundedState(amount, currency)` |
| | `FailedState(code)` |

## Zadání

1. `format_amount(cents: int) -> str` — `1250` → `"12.50"`, `5` → `"0.05"`.
   Celočíselně (`//`, `%`, format spec `:02d`), bez dělení `/`.

2. `describe(event: PaymentEvent) -> str`
   - `Authorized` → `"authorized 12.50 CZK"`
   - `Captured` → `"captured 12.50"`; s `amount=None` → `"captured in full"`
   - `Refunded` → `"refunded 5.00 (customer request)"`, bez `reason` jen `"refunded 5.00"`
   - `Failed` → `"failed: card_declined"`

3. `apply(state, event) -> PaymentState` — stavový automat:

   | Stav | Událost | Nový stav |
   |---|---|---|
   | `Initial` | `Authorized` | `AuthorizedState(amount, currency)` |
   | `AuthorizedState` | `Captured` (částka ≤ autorizovaná) | `CapturedState(captured=částka, refunded=0, currency)` |
   | `CapturedState` | `Refunded` (`refunded + amount` ≤ `captured`) | `CapturedState` s navýšeným `refunded`; když se vrátí vše → `RefundedState(captured, currency)` |
   | `Initial` / `AuthorizedState` | `Failed` | `FailedState(code)` |
   | cokoli jiného | | `raise InvalidTransitionError(state, event)` |

   ⚠️ `Captured.amount is None` znamená „strhni celou autorizovanou částku".
   `amount=0` je **platná** částka (strhne se nula) — tady se pozná `is None` od `or`.

   Stavy jsou `frozen`: nový stav vždy **vytvoř**, vstupní neměň.
   Tip: `match state, event:` umí rozhodovat podle dvojice.

4. `replay(events, initial=None) -> dict[str, PaymentState]` — seskup podle
   `payment_id`, události aplikuj v pořadí. Platba, kterou ještě neznáš, začíná na
   `Initial()`. `initial` je snapshot známých stavů, od kterého se pokračuje;
   funkce vrací **nový** dict a `events` ani `initial` nemění.

5. `net_amount(state) -> int` — `captured − refunded` pro `CapturedState`, jinak `0`.

6. `net_by_payment(states) -> dict[str, int]` — `payment_id → net_amount`, jen
   platby s kladnou částkou, v pořadí vstupu. Jedna dict comprehension.

7. **Bonus (teaser na F2):** dej do `describe` a `net_amount` poslední větev
   `case _: assert_never(event)` (`from typing import assert_never`). Pak přidej do
   `PaymentEvent` variantu `Disputed`, pusť `uv run bin/typecheck lessons/F1-py-basics/exercise`
   a podívej se, kde mypy zahlásí chybějící větev. Pak ji vrať.

```bash
uv run pytest lessons/F1-py-basics/exercise              # tvoje řešení
uv run pytest lessons/F1-py-basics/exercise/solution     # vzorové (až po pokusu)
```

## Co interviewer sleduje

- `match` s class patterny (`case Captured(amount=amount):`) místo řetězu
  `isinstance` + ruční čtení atributů.
- `is None`, ne `or` a ne `if not amount` — a umíš říct proč (0 je falsy).
- Žádná mutace vstupu: nový stav, nový dict (`dict(initial)`), žádný mutable default.
- Neplatný přechod = vlastní výjimka s kontextem, ne `return None` a ne holé `Exception`.
- Peníze v celých číslech; víš, že Python `int` nemá horní mez a `float` ano.
- Comprehension tam, kde se hodí, a obyčejná smyčka tam, kde je čitelnější (`replay`).
