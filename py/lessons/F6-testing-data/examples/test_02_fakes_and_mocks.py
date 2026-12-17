# EXAMPLE 02 — fake vs mock: service otestovaná ručním fakem i AsyncMockem, retry a timeout bez
#              čekání, past „patchuj tam, kde se jméno hledá", injektované hodiny
#
#   uv run pytest lessons/F6-testing-data/examples/test_02_fakes_and_mocks.py
#
# Vše v jednom souboru, aby se to dalo číst naráz. V projektu: signup.py + test_signup.py.
# `async def test_...` nepotřebuje dekorátor (asyncio_mode = auto v pyproject.toml).

import asyncio
import secrets
import sys
from collections.abc import Awaitable, Callable
from dataclasses import dataclass
from datetime import UTC, datetime, timedelta
from typing import Protocol
from unittest.mock import AsyncMock, Mock, call, create_autospec

import pytest

# --- kód pod testem -----------------------------------------------------------


@dataclass(frozen=True)
class User:
    id: int
    email: str


class EmailTakenError(Exception):
    pass


class UserRepository(Protocol):  # port: co service potřebuje (≈ malý Go interface u konzumenta)
    async def get_by_email(self, email: str) -> User | None: ...
    async def add(self, email: str) -> User: ...


class Mailer(Protocol):
    async def send(self, to: str, subject: str) -> None: ...


class SignupService:
    def __init__(self, repo: UserRepository, mailer: Mailer) -> None:
        self._repo = repo
        self._mailer = mailer

    async def register(self, email: str) -> User:
        email = email.strip().lower()
        if await self._repo.get_by_email(email) is not None:
            raise EmailTakenError(email)
        user = await self._repo.add(email)
        await self._mailer.send(user.email, "Welcome")
        return user


# --- A) ruční fakes: pár řádků, opravdové chování, test se ptá na STAV ---------


class InMemoryUserRepository:  # z UserRepository nedědí; stačí, že má stejné metody
    def __init__(self) -> None:
        self._rows: dict[int, User] = {}

    async def get_by_email(self, email: str) -> User | None:
        return next((u for u in self._rows.values() if u.email == email), None)

    async def add(self, email: str) -> User:
        user = User(id=len(self._rows) + 1, email=email)
        self._rows[user.id] = user
        return user


class RecordingMailer:
    def __init__(self) -> None:
        self.sent: list[tuple[str, str]] = []

    async def send(self, to: str, subject: str) -> None:
        self.sent.append((to, subject))


async def test_register_with_fakes_checks_the_resulting_state() -> None:
    repo, mailer = InMemoryUserRepository(), RecordingMailer()
    service = SignupService(repo, mailer)

    user = await service.register("  Eva@X.cz ")

    assert user == User(id=1, email="eva@x.cz")
    assert await repo.get_by_email("eva@x.cz") == user  # co je uložené, ne „kdo koho zavolal"
    assert mailer.sent == [("eva@x.cz", "Welcome")]


async def test_register_taken_email_sends_nothing() -> None:
    repo, mailer = InMemoryUserRepository(), RecordingMailer()
    service = SignupService(repo, mailer)
    await service.register("eva@x.cz")

    with pytest.raises(EmailTakenError):
        await service.register("EVA@x.cz")

    assert len(mailer.sent) == 1  # jen první registrace


# --- B) totéž s mocky: test se ptá na VOLÁNÍ --------------------------------------


@pytest.fixture
def repo() -> Mock:
    # create_autospec: mock, který zná metody i signatury portu; async metody jsou AsyncMock
    mock: Mock = create_autospec(UserRepository, instance=True)
    return mock


@pytest.fixture
def mailer() -> Mock:
    mock: Mock = create_autospec(Mailer, instance=True)
    return mock


async def test_register_with_mocks_checks_the_calls(repo: Mock, mailer: Mock) -> None:
    repo.get_by_email.return_value = None  # ⚠️ bez toho `await` vrátí další mock, a ten není None
    repo.add.return_value = User(id=5, email="eva@x.cz")
    service = SignupService(repo, mailer)

    user = await service.register("  Eva@X.cz ")

    assert user.id == 5
    repo.get_by_email.assert_awaited_once_with("eva@x.cz")
    repo.add.assert_awaited_once_with("eva@x.cz")
    mailer.send.assert_awaited_once_with("eva@x.cz", "Welcome")


async def test_register_taken_email_with_mocks(repo: Mock, mailer: Mock) -> None:
    repo.get_by_email.return_value = User(id=1, email="eva@x.cz")
    service = SignupService(repo, mailer)

    with pytest.raises(EmailTakenError):
        await service.register("eva@x.cz")

    repo.add.assert_not_awaited()  # vedlejší efekt se NEstal
    mailer.send.assert_not_awaited()


def test_mock_without_spec_swallows_typos(repo: Mock) -> None:
    loose = Mock()
    loose.get_by_emial("x")  # překlep? Mock bez spec ochotně vyrobí cokoli 🧨

    with pytest.raises(AttributeError):
        repo.get_by_emial("x")  # se spec je neznámá metoda chyba
    with pytest.raises(TypeError):
        repo.add()  # autospec hlídá i argumenty


async def test_asyncmock_called_does_not_mean_awaited() -> None:
    send = AsyncMock()

    pending = send("eva@x.cz")  # zapomenutý await: vznikla jen korutina
    send.assert_called_once_with("eva@x.cz")  # projde, „zavoláno" bylo 🧨
    send.assert_not_awaited()  # …ale nic se neodeslalo

    await pending
    send.assert_awaited_once_with("eva@x.cz")  # u AsyncMock proto vždy assert_awaited_*


# --- C) retry a timeout bez čekání: `sleep` je parametr -----------------------------


async def retry[T](
    fn: Callable[[], Awaitable[T]],
    *,
    attempts: int = 3,
    base_delay: float = 0.5,
    sleep: Callable[[float], Awaitable[None]] = asyncio.sleep,  # produkce: skutečný sleep
) -> T:
    for attempt in range(attempts - 1):
        try:
            return await fn()
        except TimeoutError:
            await sleep(base_delay * 2**attempt)
    return await fn()  # poslední pokus: chyba propadne volajícímu


async def test_retry_backs_off_without_really_sleeping() -> None:
    fetch = AsyncMock(side_effect=[TimeoutError(), TimeoutError(), "ok"])  # 2× chyba, pak hodnota
    sleep = AsyncMock()

    assert await retry(fetch, sleep=sleep) == "ok"

    assert fetch.await_count == 3
    assert sleep.await_args_list == [call(0.5), call(1.0)]  # backoff ověřený za 0 ms


async def test_retry_gives_up_with_the_last_error() -> None:
    fetch = AsyncMock(side_effect=TimeoutError("upstream"))  # výjimka jako side_effect = hází pořád
    sleep = AsyncMock()

    with pytest.raises(TimeoutError, match="upstream"):
        await retry(fetch, attempts=3, sleep=sleep)

    assert fetch.await_count == 3
    assert sleep.await_count == 2


async def fetch_or_none(fetch: Callable[[], Awaitable[str]], timeout_s: float) -> str | None:
    try:
        async with asyncio.timeout(timeout_s):
            return await fetch()
    except TimeoutError:
        return None


async def test_timeout_cancels_the_slow_call_and_leaks_no_task() -> None:
    was_cancelled = False

    async def hangs() -> str:
        nonlocal was_cancelled
        try:
            await asyncio.Event().wait()  # „visí navždy": žádné sleep(999), nikdo ten Event nenastaví
        except asyncio.CancelledError:
            was_cancelled = True
            raise  # zrušení se nepolyká (viz F3)
        return "never"

    tasks_before = asyncio.all_tasks()

    assert await fetch_or_none(hangs, timeout_s=0.01) is None

    assert was_cancelled  # timeout práci opravdu zrušil, nejen přestal čekat
    assert asyncio.all_tasks() == tasks_before  # po volání nic neběží na pozadí


# --- D) past: patchuj tam, kde se jméno HLEDÁ, ne kde je definované 🧨 ----------------
#
# Představ si dva soubory:
#   rates.py      def fetch_rate(currency) -> float        (v produkci volá cizí API)
#   checkout.py   from rates import fetch_rate
#                 def total_in(currency, amount): return amount * fetch_rate(currency)
#
# Tady je to v jednom souboru: třída `rates` hraje modul rates.py a tenhle soubor hraje checkout.py.


class rates:  # malé písmeno schválně: zastupuje modul
    @staticmethod
    def fetch_rate(currency: str) -> float:
        raise RuntimeError("skutečná síť, tu v testu nechceme")


fetch_rate = rates.fetch_rate  # přesně tohle dělá `from rates import fetch_rate`: NOVÉ jméno tady


def total_in(currency: str, amount: float) -> float:
    return amount * fetch_rate(currency)  # jméno se hledá v globals TOHOTO modulu


def total_in_via_module(currency: str, amount: float) -> float:
    return amount * rates.fetch_rate(currency)  # `import rates` + tečka: hledá se v rates při každém volání


def test_patching_where_it_is_defined_misses_the_from_import(monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setattr(rates, "fetch_rate", lambda currency: 25.0)  # patch „u zdroje"

    assert total_in_via_module("EUR", 2.0) == 50.0  # tenhle kód se dívá do rates → patch vidí
    with pytest.raises(RuntimeError):
        total_in("EUR", 2.0)  # tenhle drží vlastní jméno → volá originál 🧨


def test_patching_where_it_is_used_works(monkeypatch: pytest.MonkeyPatch) -> None:
    checkout = sys.modules[__name__]  # v projektu: `import checkout` nahoře v testu
    monkeypatch.setattr(checkout, "fetch_rate", lambda currency: 25.0)

    assert total_in("EUR", 2.0) == 50.0


# --- E) lepší než patch: hodiny a náhoda jako parametr ---------------------------------


@dataclass(frozen=True)
class Session:
    token: str
    expires_at: datetime


def new_session(
    *,
    now: Callable[[], datetime] = lambda: datetime.now(UTC),
    make_token: Callable[[], str] = lambda: secrets.token_hex(16),
    ttl: timedelta = timedelta(minutes=30),
) -> Session:
    return Session(token=make_token(), expires_at=now() + ttl)


def test_injected_clock_and_randomness_make_it_deterministic() -> None:
    noon = datetime(2026, 1, 1, 12, 0, tzinfo=UTC)

    session = new_session(now=lambda: noon, make_token=lambda: "t0k3n")

    assert session == Session(token="t0k3n", expires_at=datetime(2026, 1, 1, 12, 30, tzinfo=UTC))


def test_defaults_are_the_real_clock_and_randomness() -> None:
    session = new_session()

    assert len(session.token) == 32
    assert session.expires_at > datetime.now(UTC)
