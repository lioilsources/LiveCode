using System.Globalization;

public class PaymentsTests
{
    private static readonly Authorized Auth = new("p1", 1250, Currency.CZK);
    private static readonly Captured CaptureAll = new("p1");

    // --- FormatAmount ---

    [Theory]
    [InlineData(1250L, "12.50")]
    [InlineData(500L, "5.00")]
    [InlineData(5L, "0.05")]
    [InlineData(0L, "0.00")]
    [InlineData(123456L, "1234.56")]
    public void FormatAmount_FormatsCents(long cents, string expected)
    {
        Assert.Equal(expected, Payments.FormatAmount(cents));
    }

    [Fact]
    public void FormatAmount_UsesIntegerMath()
    {
        // double má 53 bitů mantisy: (cents / 100.0).ToString("F2") tady o haléř přijde
        Assert.Equal("10000000000000000.01", Payments.FormatAmount(1_000_000_000_000_000_001));
        Assert.Equal("92233720368547758.07", Payments.FormatAmount(long.MaxValue));
    }

    [Fact]
    public void FormatAmount_DoesNotDependOnCulture()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("cs-CZ");   // desetinná čárka
            Assert.Equal("12.50", Payments.FormatAmount(1250));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void FormatAmount_Negative_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Payments.FormatAmount(-1));
    }

    // --- Describe ---

    public static TheoryData<PaymentEvent, string> DescribeCases => new()
    {
        { Auth, "authorized 12.50 CZK" },
        { new Captured("p1", 1250), "captured 12.50" },
        { new Captured("p1"), "captured in full" },
        { new Captured("p1", 0), "captured 0.00" },   // 0 není null
        { new Refunded("p1", 500, "customer request"), "refunded 5.00 (customer request)" },
        { new Refunded("p1", 500), "refunded 5.00" },
        { new Failed("p1", FailureCode.CardDeclined), "failed: CardDeclined" },
    };

    [Theory]
    [MemberData(nameof(DescribeCases))]
    public void Describe_RendersEachEvent(PaymentEvent paymentEvent, string expected)
    {
        Assert.Equal(expected, Payments.Describe(paymentEvent));
    }

    // --- Apply ---

    [Fact]
    public void Apply_HappyPath_AuthorizeCapturePartialRefundFullRefund()
    {
        PaymentState state = new Initial();
        state = Payments.Apply(state, Auth);
        Assert.Equal(new AuthorizedState(1250, Currency.CZK), state);
        state = Payments.Apply(state, new Captured("p1", 1250));
        Assert.Equal(new CapturedState(1250, 0, Currency.CZK), state);
        state = Payments.Apply(state, new Refunded("p1", 250));
        Assert.Equal(new CapturedState(1250, 250, Currency.CZK), state);
        state = Payments.Apply(state, new Refunded("p1", 1000, "customer request"));
        Assert.Equal(new RefundedState(1250, Currency.CZK), state);
    }

    [Fact]
    public void Apply_PartialCapture()
    {
        var state = Payments.Apply(Payments.Apply(new Initial(), Auth), new Captured("p1", 1000));
        Assert.Equal(new CapturedState(1000, 0, Currency.CZK), state);
    }

    [Fact]
    public void Apply_CaptureWithoutAmount_TakesTheWholeAuthorization()
    {
        Assert.Equal(new CapturedState(1250, 0, Currency.EUR),
            Payments.Apply(new AuthorizedState(1250, Currency.EUR), CaptureAll));
    }

    [Fact]
    public void Apply_CaptureOfZero_IsZero_NotTheWholeAuthorization()
    {
        // `Amount > 0 ? Amount : held` nebo `GetValueOrDefault()` by tady strhly špatnou částku
        Assert.Equal(new CapturedState(0, 0, Currency.CZK),
            Payments.Apply(new AuthorizedState(1250, Currency.CZK), new Captured("p1", 0)));
    }

    [Fact]
    public void Apply_Failed_FromInitialAndFromAuthorized()
    {
        var failed = new Failed("p1", FailureCode.FraudSuspected);
        Assert.Equal(new FailedState(FailureCode.FraudSuspected), Payments.Apply(new Initial(), failed));
        Assert.Equal(new FailedState(FailureCode.FraudSuspected),
            Payments.Apply(new AuthorizedState(1250, Currency.CZK), failed));
    }

    public static TheoryData<PaymentState, PaymentEvent> InvalidTransitions => new()
    {
        { new Initial(), CaptureAll },
        { new Initial(), new Refunded("p1", 100) },
        { new AuthorizedState(1250, Currency.CZK), Auth },
        { new AuthorizedState(1250, Currency.CZK), new Refunded("p1", 100) },
        { new CapturedState(1250, 0, Currency.CZK), Auth },
        { new CapturedState(1250, 0, Currency.CZK), CaptureAll },
        { new CapturedState(1250, 0, Currency.CZK), new Failed("p1", FailureCode.CardDeclined) },
        { new RefundedState(1250, Currency.CZK), new Refunded("p1", 1) },
        { new FailedState(FailureCode.CardDeclined), Auth },
    };

    [Theory]
    [MemberData(nameof(InvalidTransitions))]
    public void Apply_InvalidTransition_Throws(PaymentState state, PaymentEvent paymentEvent)
    {
        Assert.Throws<InvalidTransitionException>(() => Payments.Apply(state, paymentEvent));
    }

    [Fact]
    public void Apply_CaptureAboveAuthorized_AndRefundAboveCaptured_Throw()
    {
        Assert.Throws<InvalidTransitionException>(
            () => Payments.Apply(new AuthorizedState(1250, Currency.CZK), new Captured("p1", 1251)));
        Assert.Throws<InvalidTransitionException>(
            () => Payments.Apply(new CapturedState(1250, 0, Currency.CZK), new Refunded("p1", 1251)));
        Assert.Throws<InvalidTransitionException>(
            () => Payments.Apply(new CapturedState(1250, 1000, Currency.CZK), new Refunded("p1", 251)));
    }

    [Fact]
    public void InvalidTransitionException_CarriesStateAndEvent()
    {
        var captured = new CapturedState(1250, 0, Currency.CZK);

        var ex = Assert.Throws<InvalidTransitionException>(() => Payments.Apply(captured, Auth));

        Assert.Equal("invalid transition: CapturedState -> Authorized", ex.Message);
        Assert.Equal(captured, ex.State);
        Assert.Equal(Auth, ex.Event);
    }

    [Fact]
    public void Apply_ReturnsANewState_AndKeepsTheInput()
    {
        var captured = new CapturedState(1250, 0, Currency.CZK);

        var after = Payments.Apply(captured, new Refunded("p1", 100));

        Assert.Equal(new CapturedState(1250, 100, Currency.CZK), after);
        Assert.NotSame(captured, after);
        Assert.Equal(new CapturedState(1250, 0, Currency.CZK), captured);
    }

    // --- Replay ---

    private static readonly PaymentEvent[] Events =
    [
        new Authorized("a", 1000, Currency.EUR),
        new Authorized("b", 500, Currency.USD),
        new Captured("a"),
        new Failed("b", FailureCode.InsufficientFunds),
        new Refunded("a", 300),
        new Authorized("c", 700, Currency.CZK),
    ];

    [Fact]
    public void Replay_GroupsByPaymentId()
    {
        var states = Payments.Replay(Events);

        // Assert.Equal na slovnících porovná klíče a hodnoty, pořadí ne (Dictionary ho negarantuje)
        Assert.Equal(new Dictionary<string, PaymentState>
        {
            ["a"] = new CapturedState(1000, 300, Currency.EUR),
            ["b"] = new FailedState(FailureCode.InsufficientFunds),
            ["c"] = new AuthorizedState(700, Currency.CZK),
        }, states);
    }

    [Fact]
    public void Replay_OfNothing_IsEmpty()
    {
        Assert.Empty(Payments.Replay([]));
    }

    [Fact]
    public void Replay_DoesNotMutateTheEvents()
    {
        var events = Events.ToList();
        Payments.Replay(events);
        Assert.Equal(Events, events);
    }

    [Fact]
    public void Replay_ContinuesFromASnapshot_WithoutMutatingIt()
    {
        var snapshot = new Dictionary<string, PaymentState> { ["a"] = new AuthorizedState(1000, Currency.EUR) };

        var states = Payments.Replay([new Captured("a", 400), new Authorized("b", 500, Currency.USD)], snapshot);

        Assert.Equal(new Dictionary<string, PaymentState>
        {
            ["a"] = new CapturedState(400, 0, Currency.EUR),
            ["b"] = new AuthorizedState(500, Currency.USD),
        }, states);
        Assert.Equal(new Dictionary<string, PaymentState> { ["a"] = new AuthorizedState(1000, Currency.EUR) }, snapshot);
        Assert.NotSame(snapshot, states);   // Replay vrací nový slovník: new Dictionary<…>(initial)
    }

    [Fact]
    public void Replay_CallsDoNotShareState()
    {
        // `static` slovník ve třídě Payments by si pamatoval první volání
        Assert.Equal(new Dictionary<string, PaymentState> { ["a"] = new AuthorizedState(1000, Currency.EUR) },
            Payments.Replay([new Authorized("a", 1000, Currency.EUR)]));
        Assert.Equal(new Dictionary<string, PaymentState> { ["b"] = new AuthorizedState(500, Currency.USD) },
            Payments.Replay([new Authorized("b", 500, Currency.USD)]));
    }

    [Fact]
    public void Replay_PropagatesInvalidTransition()
    {
        Assert.Throws<InvalidTransitionException>(() => Payments.Replay(
            [new Authorized("a", 1000, Currency.EUR), new Authorized("a", 1000, Currency.EUR)]));
    }

    // --- NetAmount, NetByPayment ---

    public static TheoryData<PaymentState, long> NetAmountCases => new()
    {
        { new CapturedState(1000, 300, Currency.EUR), 700 },
        { new CapturedState(1000, 0, Currency.EUR), 1000 },
        { new Initial(), 0 },
        { new AuthorizedState(1000, Currency.EUR), 0 },
        { new RefundedState(1000, Currency.EUR), 0 },
        { new FailedState(FailureCode.CardDeclined), 0 },
    };

    [Theory]
    [MemberData(nameof(NetAmountCases))]
    public void NetAmount_PerState(PaymentState state, long expected)
    {
        Assert.Equal(expected, Payments.NetAmount(state));
    }

    [Fact]
    public void NetByPayment_KeepsOnlyPositiveAmounts()
    {
        Assert.Equal(new Dictionary<string, long> { ["a"] = 700 }, Payments.NetByPayment(Payments.Replay(Events)));
        Assert.Empty(Payments.NetByPayment(new Dictionary<string, PaymentState>()));
    }

    [Fact]
    public void NetByPayment_DoesNotMutateInput()
    {
        var states = new Dictionary<string, PaymentState>
        {
            ["z"] = new CapturedState(500, 0, Currency.CZK),
            ["m"] = new FailedState(FailureCode.CardDeclined),
            ["a"] = new CapturedState(900, 100, Currency.CZK),
            ["k"] = new CapturedState(0, 0, Currency.CZK),
        };
        var before = new Dictionary<string, PaymentState>(states);

        var net = Payments.NetByPayment(states);

        Assert.Equal(new Dictionary<string, long> { ["z"] = 500, ["a"] = 800 }, net);
        Assert.Equal(before, states);
    }
}
