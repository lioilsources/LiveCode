// Platební události a stavový automat platby. Částky jsou v minor units (haléře / centy) v `long`.

public enum Currency { CZK, EUR, USD }

public enum FailureCode { CardDeclined, InsufficientFunds, FraudSuspected }

// --- události: co poslala platební brána ---

public abstract record PaymentEvent(string PaymentId);

public sealed record Authorized(string PaymentId, long Amount, Currency Currency) : PaymentEvent(PaymentId);

// Amount null = strhnout celou autorizovanou částku; 0 je platná částka.
public sealed record Captured(string PaymentId, long? Amount = null) : PaymentEvent(PaymentId);

public sealed record Refunded(string PaymentId, long Amount, string? Reason = null) : PaymentEvent(PaymentId);

public sealed record Failed(string PaymentId, FailureCode Code) : PaymentEvent(PaymentId);

// --- stavy platby ---

public abstract record PaymentState;

public sealed record Initial : PaymentState;

public sealed record AuthorizedState(long Amount, Currency Currency) : PaymentState;

public sealed record CapturedState(long CapturedAmount, long RefundedAmount, Currency Currency) : PaymentState;

public sealed record RefundedState(long Amount, Currency Currency) : PaymentState;

public sealed record FailedState(FailureCode Code) : PaymentState;

public sealed class InvalidTransitionException(PaymentState state, PaymentEvent paymentEvent)
    : Exception($"invalid transition: {state.GetType().Name} -> {paymentEvent.GetType().Name}")
{
    public PaymentState State { get; } = state;
    public PaymentEvent Event { get; } = paymentEvent;
}

public static class Payments
{
    public static string FormatAmount(long cents)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(cents);
        // celočíselně: `cents / 100.0` je double a u velkých částek ztratí haléře;
        // `ToString("F2")` by navíc na českém stroji dal čárku
        return $"{cents / 100}.{cents % 100:D2}";
    }

    public static string Describe(PaymentEvent paymentEvent) => paymentEvent switch
    {
        Authorized a => $"authorized {FormatAmount(a.Amount)} {a.Currency}",
        Captured { Amount: null } => "captured in full",          // ne `Amount > 0`: 0 je platná částka
        Captured { Amount: long amount } => $"captured {FormatAmount(amount)}",
        Refunded { Reason: null } r => $"refunded {FormatAmount(r.Amount)}",
        Refunded r => $"refunded {FormatAmount(r.Amount)} ({r.Reason})",
        Failed f => $"failed: {f.Code}",
        _ => throw new ArgumentOutOfRangeException(nameof(paymentEvent), paymentEvent, "unknown event"),
    };

    // switch nad dvojicí: jeden řádek tabulky přechodů = jedna větev
    public static PaymentState Apply(PaymentState state, PaymentEvent paymentEvent) => (state, paymentEvent) switch
    {
        (Initial, Authorized a) => new AuthorizedState(a.Amount, a.Currency),

        (AuthorizedState held, Captured c) when (c.Amount ?? held.Amount) <= held.Amount =>
            new CapturedState(c.Amount ?? held.Amount, 0, held.Currency),   // ?? reaguje jen na null

        (CapturedState s, Refunded r) when s.RefundedAmount + r.Amount == s.CapturedAmount =>
            new RefundedState(s.CapturedAmount, s.Currency),

        (CapturedState s, Refunded r) when s.RefundedAmount + r.Amount < s.CapturedAmount =>
            s with { RefundedAmount = s.RefundedAmount + r.Amount },        // nový record, vstup se nemění

        (Initial or AuthorizedState, Failed f) => new FailedState(f.Code),

        _ => throw new InvalidTransitionException(state, paymentEvent),
    };

    public static Dictionary<string, PaymentState> Replay(
        IEnumerable<PaymentEvent> events,
        IReadOnlyDictionary<string, PaymentState>? initial = null)
    {
        // kopie: snapshot volajícího zůstane, jak byl
        var states = initial is null ? [] : new Dictionary<string, PaymentState>(initial);
        foreach (var paymentEvent in events)
        {
            var current = states.GetValueOrDefault(paymentEvent.PaymentId) ?? new Initial();
            states[paymentEvent.PaymentId] = Apply(current, paymentEvent);
        }
        return states;
    }

    public static long NetAmount(PaymentState state) => state switch
    {
        CapturedState s => s.CapturedAmount - s.RefundedAmount,
        _ => 0,
    };

    public static Dictionary<string, long> NetByPayment(IReadOnlyDictionary<string, PaymentState> states)
    {
        var result = new Dictionary<string, long>();
        foreach (var (paymentId, state) in states)
        {
            var net = NetAmount(state);
            if (net > 0)
                result[paymentId] = net;
        }
        return result;
    }
}
