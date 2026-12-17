"""Platební události a stavový automat platby. Částky jsou v minor units (haléře / centy)."""

from dataclasses import dataclass
from typing import Literal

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
    raise NotImplementedError("TODO")


def describe(event: PaymentEvent) -> str:
    raise NotImplementedError("TODO")


def apply(state: PaymentState, event: PaymentEvent) -> PaymentState:
    raise NotImplementedError("TODO")


def replay(
    events: list[PaymentEvent],
    initial: dict[str, PaymentState] | None = None,
) -> dict[str, PaymentState]:
    raise NotImplementedError("TODO")


def net_amount(state: PaymentState) -> int:
    raise NotImplementedError("TODO")


def net_by_payment(states: dict[str, PaymentState]) -> dict[str, int]:
    raise NotImplementedError("TODO")
