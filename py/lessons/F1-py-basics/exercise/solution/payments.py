"""Platební události a stavový automat platby. Částky jsou v minor units (haléře / centy)."""

from dataclasses import dataclass
from typing import Literal, assert_never

type Currency = Literal["CZK", "EUR", "USD"]
type FailureCode = Literal["card_declined", "insufficient_funds", "fraud_suspected"]


# --- události: co poslala platební brána ---


@dataclass(frozen=True)
class Authorized:
    payment_id: str
    amount: int
    currency: Currency


@dataclass(frozen=True)
class Captured:
    payment_id: str
    amount: int | None = None  # None = strhnout celou autorizovanou částku; 0 je platná částka


@dataclass(frozen=True)
class Refunded:
    payment_id: str
    amount: int
    reason: str | None = None


@dataclass(frozen=True)
class Failed:
    payment_id: str
    code: FailureCode


type PaymentEvent = Authorized | Captured | Refunded | Failed


# --- stavy platby ---


@dataclass(frozen=True)
class Initial:
    pass


@dataclass(frozen=True)
class AuthorizedState:
    amount: int
    currency: Currency


@dataclass(frozen=True)
class CapturedState:
    captured: int
    refunded: int
    currency: Currency


@dataclass(frozen=True)
class RefundedState:
    amount: int
    currency: Currency


@dataclass(frozen=True)
class FailedState:
    code: FailureCode


type PaymentState = Initial | AuthorizedState | CapturedState | RefundedState | FailedState


class InvalidTransitionError(Exception):
    def __init__(self, state: PaymentState, event: PaymentEvent) -> None:
        super().__init__(f"invalid transition: {type(state).__name__} -> {type(event).__name__}")
        self.state = state
        self.event = event


def format_amount(cents: int) -> str:
    # celočíselně: `cents / 100` je float a u velkých částek ztratí haléře
    return f"{cents // 100}.{cents % 100:02d}"


def describe(event: PaymentEvent) -> str:
    match event:
        case Authorized(amount=amount, currency=currency):
            return f"authorized {format_amount(amount)} {currency}"
        case Captured(amount=requested):
            if requested is None:  # ne `if not requested`: 0 je platná částka
                return "captured in full"
            return f"captured {format_amount(requested)}"
        case Refunded(amount=amount, reason=reason):
            suffix = "" if reason is None else f" ({reason})"
            return f"refunded {format_amount(amount)}{suffix}"
        case Failed(code=code):
            return f"failed: {code}"
        case _:
            assert_never(event)  # nová varianta bez větve → chyba v mypy (F2)


def apply(state: PaymentState, event: PaymentEvent) -> PaymentState:
    # `match` nad dvojicí: jeden řádek tabulky přechodů = jeden `case`
    match state, event:
        case Initial(), Authorized(amount=amount, currency=currency):
            return AuthorizedState(amount, currency)

        case AuthorizedState(amount=held, currency=currency), Captured(amount=requested):
            to_capture = held if requested is None else requested  # ne `requested or held`: 0 je platná
            if to_capture > held:
                raise InvalidTransitionError(state, event)
            return CapturedState(captured=to_capture, refunded=0, currency=currency)

        case CapturedState(captured=captured, refunded=refunded, currency=currency), Refunded(amount=amount):
            total = refunded + amount
            if total > captured:
                raise InvalidTransitionError(state, event)
            if total == captured:
                return RefundedState(captured, currency)
            return CapturedState(captured, total, currency)  # nový objekt; vstupní stav je frozen

        case Initial() | AuthorizedState(), Failed(code=code):  # (Initial nebo Authorized), Failed
            return FailedState(code)

        case _:
            raise InvalidTransitionError(state, event)


def replay(
    events: list[PaymentEvent],
    initial: dict[str, PaymentState] | None = None,
) -> dict[str, PaymentState]:
    states = {} if initial is None else dict(initial)  # kopie: snapshot volajícího zůstane, jak byl
    for event in events:
        current = states.get(event.payment_id, Initial())
        states[event.payment_id] = apply(current, event)
    return states


def net_amount(state: PaymentState) -> int:
    match state:
        case CapturedState(captured=captured, refunded=refunded):
            return captured - refunded
        case Initial() | AuthorizedState() | RefundedState() | FailedState():
            return 0
        case _:
            assert_never(state)


def net_by_payment(states: dict[str, PaymentState]) -> dict[str, int]:
    return {payment_id: net for payment_id, state in states.items() if (net := net_amount(state)) > 0}
