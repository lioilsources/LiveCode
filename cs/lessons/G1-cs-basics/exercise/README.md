# Exercise G1 — platební události jako hierarchie recordů + `switch`

**Časový limit: 30 minut.** Typy jsou dané v `Payments.cs`, ty píšeš šest metod
statické třídy `Payments`. Kostra se zkompiluje a hází `NotImplementedException("TODO")`.

Platební brána posílá události. Částky jsou v **haléřích/centech** v `long` —
nikdy nepočítej peníze v `double`. Je to C# verze exercise z Tracků D a F:
místo discriminated union / union dataclass máš **`abstract record` a jeho
potomky**, místo `switch (e.kind)` / `match` **`switch` expression s patterny**.

| Události (`PaymentEvent`) | Stavy (`PaymentState`) |
|---|---|
| `Authorized(PaymentId, Amount, Currency)` | `Initial()` |
| `Captured(PaymentId, Amount = null)` | `AuthorizedState(Amount, Currency)` |
| `Refunded(PaymentId, Amount, Reason = null)` | `CapturedState(CapturedAmount, RefundedAmount, Currency)` |
| `Failed(PaymentId, Code)` | `RefundedState(Amount, Currency)` |
| | `FailedState(Code)` |

## Zadání

1. `FormatAmount(long cents)` — `1250` → `"12.50"`, `5` → `"0.05"`, záporná částka →
   `ArgumentOutOfRangeException`. Celočíselně (`/`, `%`, formát `:D2`), bez `double`
   a bez `ToString("F2")` (to na českém stroji vypíše `12,50`).

2. `Describe(PaymentEvent e)`
   - `Authorized` → `"authorized 12.50 CZK"`
   - `Captured` → `"captured 12.50"`; s `Amount = null` → `"captured in full"`
   - `Refunded` → `"refunded 5.00 (customer request)"`, bez `Reason` jen `"refunded 5.00"`
   - `Failed` → `"failed: CardDeclined"` (jméno hodnoty enumu)

3. `Apply(PaymentState state, PaymentEvent e)` — stavový automat:

   | Stav | Událost | Nový stav |
   |---|---|---|
   | `Initial` | `Authorized` | `AuthorizedState(Amount, Currency)` |
   | `AuthorizedState` | `Captured` (částka ≤ autorizovaná) | `CapturedState(CapturedAmount: částka, RefundedAmount: 0, Currency)` |
   | `CapturedState` | `Refunded` (`RefundedAmount + Amount` ≤ `CapturedAmount`) | `CapturedState` s navýšeným `RefundedAmount`; když se vrátí vše → `RefundedState(CapturedAmount, Currency)` |
   | `Initial` / `AuthorizedState` | `Failed` | `FailedState(Code)` |
   | cokoli jiného | | `throw new InvalidTransitionException(state, e)` |

   ⚠️ `Captured.Amount == null` znamená „strhni celou autorizovanou částku".
   `Amount = 0` je **platná** částka (strhne se nula): `??`, ne `> 0` a ne
   `GetValueOrDefault()`.

   Stavy jsou recordy: nový stav vždy **vytvoř** (`new …` nebo `s with { … }`), vstupní neměň.
   Tip: `(state, e) switch { (Initial, Authorized a) => …, … }` rozhoduje podle dvojice,
   `when` přidá podmínku na částku.

4. `Replay(events, initial = null)` — seskup podle `PaymentId`, události aplikuj
   v pořadí. Platba, kterou ještě neznáš, začíná na `new Initial()`. `initial` je
   snapshot známých stavů, od kterého se pokračuje; metoda vrací **nový**
   `Dictionary` a `initial` nemění (`new Dictionary<…>(initial)`).

5. `NetAmount(PaymentState state)` — `CapturedAmount − RefundedAmount` pro
   `CapturedState`, jinak `0`.

6. `NetByPayment(states)` — `PaymentId → NetAmount`, jen platby s kladnou částkou.
   ⚠️ Na rozdíl od Python dictu `Dictionary` pořadí negarantuje; testy ho nekontrolují.

7. **Bonus (teaser na G2):** smaž v `Describe` větev `_ => throw …` a podívej se na
   varování `CS8509`. Pak přidej potomka `Disputed` a zkus, jestli tě kompilátor
   upozorní, že `Describe` ho neumí. Neupozorní: hierarchie recordů v C# není
   uzavřená. Proč je proto `_ => throw new ArgumentOutOfRangeException(…)` povinná
   pojistka? Pak vše vrať.

```bash
cd cs
dotnet test lessons/G1-cs-basics/exercise              # tvoje řešení
dotnet test lessons/G1-cs-basics/exercise/solution     # vzorové (až po pokusu)
```

## Co interviewer sleduje

- `switch` expression s type a property patterny (`Captured { Amount: null }`,
  `(AuthorizedState held, Captured c) when …`) místo řetězu `if (e is X)` a castů.
- `long?` a `??`, ne `.Value` bez kontroly a ne `GetValueOrDefault()` — a umíš
  říct, proč `0` není „nic".
- Žádná mutace vstupu: nový record, nový `Dictionary`; žádný `static` stav ve třídě `Payments`.
- Neplatný přechod = vlastní výjimka s kontextem (`State`, `Event`), ne `return null`
  a ne holé `Exception`.
- Peníze v `long` centech (nebo `decimal`), nikdy `double`; formátování nezávislé na kultuře.
- `GetValueOrDefault` / `TryGetValue` místo indexeru na klíč, který tam být nemusí.
