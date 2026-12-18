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
    public static string FormatAmount(long cents) => throw new NotImplementedException("TODO");

    public static string Describe(PaymentEvent paymentEvent) => throw new NotImplementedException("TODO");

    public static PaymentState Apply(PaymentState state, PaymentEvent paymentEvent) =>
        throw new NotImplementedException("TODO");

    public static Dictionary<string, PaymentState> Replay(
        IEnumerable<PaymentEvent> events,
        IReadOnlyDictionary<string, PaymentState>? initial = null) =>
        throw new NotImplementedException("TODO");

    public static long NetAmount(PaymentState state) => throw new NotImplementedException("TODO");

    public static Dictionary<string, long> NetByPayment(IReadOnlyDictionary<string, PaymentState> states) =>
        throw new NotImplementedException("TODO");
}
