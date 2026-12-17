import pytest

from payments import (
    Authorized,
    AuthorizedState,
    Captured,
    CapturedState,
    Failed,
    FailedState,
    Initial,
    InvalidTransitionError,
    PaymentEvent,
    PaymentState,
    Refunded,
    RefundedState,
    apply,
    describe,
    format_amount,
    net_amount,
    net_by_payment,
    replay,
)

AUTH = Authorized("p1", 1250, "CZK")
CAPTURE_ALL = Captured("p1")


# --- format_amount ---


@pytest.mark.parametrize(
    ("cents", "expected"),
    [(1250, "12.50"), (500, "5.00"), (5, "0.05"), (0, "0.00"), (123456, "1234.56")],
)
def test_format_amount(cents: int, expected: str) -> None:
    assert format_amount(cents) == expected


def test_format_amount_uses_integer_math() -> None:
    # int v Pythonu nemá horní mez; float64 ano. `cents / 100` tady o haléř přijde.
    assert format_amount(10**18 + 1) == "10000000000000000.01"


# --- describe ---


@pytest.mark.parametrize(
    ("event", "expected"),
    [
        (AUTH, "authorized 12.50 CZK"),
        (Captured("p1", 1250), "captured 12.50"),
        (Captured("p1"), "captured in full"),
        (Captured("p1", 0), "captured 0.00"),  # 0 není None
        (Refunded("p1", 500, "customer request"), "refunded 5.00 (customer request)"),
        (Refunded("p1", 500), "refunded 5.00"),
        (Failed("p1", "card_declined"), "failed: card_declined"),
    ],
)
def test_describe(event: PaymentEvent, expected: str) -> None:
    assert describe(event) == expected


# --- apply ---


def test_apply_happy_path_authorize_capture_partial_refund_full_refund() -> None:
    state = apply(Initial(), AUTH)
    assert state == AuthorizedState(1250, "CZK")
    state = apply(state, Captured("p1", 1250))
    assert state == CapturedState(captured=1250, refunded=0, currency="CZK")
    state = apply(state, Refunded("p1", 250))
    assert state == CapturedState(captured=1250, refunded=250, currency="CZK")
    state = apply(state, Refunded("p1", 1000, "customer request"))
    assert state == RefundedState(1250, "CZK")


def test_apply_partial_capture() -> None:
    state = apply(apply(Initial(), AUTH), Captured("p1", 1000))
    assert state == CapturedState(captured=1000, refunded=0, currency="CZK")


def test_apply_capture_without_amount_takes_the_whole_authorization() -> None:
    assert apply(AuthorizedState(1250, "EUR"), CAPTURE_ALL) == CapturedState(1250, 0, "EUR")


def test_apply_capture_of_zero_is_zero_not_the_whole_authorization() -> None:
    # `event.amount or state.amount` by tady strhl 12.50 místo 0.00
    assert apply(AuthorizedState(1250, "CZK"), Captured("p1", 0)) == CapturedState(0, 0, "CZK")


def test_apply_failed_from_initial_and_from_authorized() -> None:
    failed = Failed("p1", "fraud_suspected")
    assert apply(Initial(), failed) == FailedState("fraud_suspected")
    assert apply(AuthorizedState(1250, "CZK"), failed) == FailedState("fraud_suspected")


@pytest.mark.parametrize(
    ("state", "event"),
    [
        (Initial(), CAPTURE_ALL),
        (Initial(), Refunded("p1", 100)),
        (AuthorizedState(1250, "CZK"), AUTH),
        (AuthorizedState(1250, "CZK"), Refunded("p1", 100)),
        (CapturedState(1250, 0, "CZK"), AUTH),
        (CapturedState(1250, 0, "CZK"), CAPTURE_ALL),
        (CapturedState(1250, 0, "CZK"), Failed("p1", "card_declined")),
        (RefundedState(1250, "CZK"), Refunded("p1", 1)),
        (FailedState("card_declined"), AUTH),
    ],
)
def test_apply_invalid_transition_raises(state: PaymentState, event: PaymentEvent) -> None:
    with pytest.raises(InvalidTransitionError):
        apply(state, event)


def test_apply_capture_above_authorized_and_refund_above_captured_raise() -> None:
    with pytest.raises(InvalidTransitionError):
        apply(AuthorizedState(1250, "CZK"), Captured("p1", 1251))
    with pytest.raises(InvalidTransitionError):
        apply(CapturedState(1250, 0, "CZK"), Refunded("p1", 1251))
    with pytest.raises(InvalidTransitionError):
        apply(CapturedState(1250, 1000, "CZK"), Refunded("p1", 251))


def test_invalid_transition_error_carries_state_and_event() -> None:
    captured = CapturedState(1250, 0, "CZK")
    message = "invalid transition: CapturedState -> Authorized"
    with pytest.raises(InvalidTransitionError, match=message) as exc:
        apply(captured, AUTH)
    assert exc.value.state == captured
    assert exc.value.event == AUTH
    assert isinstance(exc.value, Exception)


def test_apply_returns_a_new_state_and_keeps_the_input() -> None:
    captured = CapturedState(captured=1250, refunded=0, currency="CZK")
    after = apply(captured, Refunded("p1", 100))
    assert after == CapturedState(captured=1250, refunded=100, currency="CZK")
    assert after is not captured
    assert captured == CapturedState(captured=1250, refunded=0, currency="CZK")


# --- replay ---

EVENTS: list[PaymentEvent] = [
    Authorized("a", 1000, "EUR"),
    Authorized("b", 500, "USD"),
    Captured("a"),
    Failed("b", "insufficient_funds"),
    Refunded("a", 300),
    Authorized("c", 700, "CZK"),
]


def test_replay_groups_by_payment_id() -> None:
    states = replay(EVENTS)
    assert states == {
        "a": CapturedState(captured=1000, refunded=300, currency="EUR"),
        "b": FailedState("insufficient_funds"),
        "c": AuthorizedState(700, "CZK"),
    }
    assert list(states) == ["a", "b", "c"]  # dict drží pořadí vložení


def test_replay_of_nothing_is_empty() -> None:
    assert replay([]) == {}


def test_replay_does_not_mutate_the_events() -> None:
    events = list(EVENTS)
    replay(events)
    assert events == EVENTS


def test_replay_continues_from_a_snapshot_without_mutating_it() -> None:
    snapshot: dict[str, PaymentState] = {"a": AuthorizedState(1000, "EUR")}
    states = replay([Captured("a", 400), Authorized("b", 500, "USD")], snapshot)
    assert states == {"a": CapturedState(400, 0, "EUR"), "b": AuthorizedState(500, "USD")}
    assert snapshot == {"a": AuthorizedState(1000, "EUR")}, "replay vrací nový dict; začni od dict(initial)"
    assert states is not snapshot


def test_replay_calls_do_not_share_state() -> None:
    # mutable default (`initial={}`) nebo dict na úrovni modulu by si pamatoval první volání
    assert replay([Authorized("a", 1000, "EUR")]) == {"a": AuthorizedState(1000, "EUR")}
    assert replay([Authorized("b", 500, "USD")]) == {"b": AuthorizedState(500, "USD")}


def test_replay_propagates_invalid_transition() -> None:
    with pytest.raises(InvalidTransitionError):
        replay([Authorized("a", 1000, "EUR"), Authorized("a", 1000, "EUR")])


# --- net_amount, net_by_payment ---


@pytest.mark.parametrize(
    ("state", "expected"),
    [
        (CapturedState(captured=1000, refunded=300, currency="EUR"), 700),
        (CapturedState(captured=1000, refunded=0, currency="EUR"), 1000),
        (Initial(), 0),
        (AuthorizedState(1000, "EUR"), 0),
        (RefundedState(1000, "EUR"), 0),
        (FailedState("card_declined"), 0),
    ],
)
def test_net_amount(state: PaymentState, expected: int) -> None:
    assert net_amount(state) == expected


def test_net_by_payment_keeps_only_positive_amounts() -> None:
    states = replay(EVENTS)
    assert net_by_payment(states) == {"a": 700}
    assert net_by_payment({}) == {}


def test_net_by_payment_keeps_order_and_does_not_mutate_input() -> None:
    states: dict[str, PaymentState] = {
        "z": CapturedState(500, 0, "CZK"),
        "m": FailedState("card_declined"),
        "a": CapturedState(900, 100, "CZK"),
        "k": CapturedState(0, 0, "CZK"),
    }
    before = dict(states)
    assert list(net_by_payment(states).items()) == [("z", 500), ("a", 800)]
    assert states == before
