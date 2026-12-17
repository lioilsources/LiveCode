import asyncio

import pytest

from drill import transaction


class FakeConnection:
    """Zapisuje, co se s ním dělo. Z Connection nedědí: stačí tvar."""

    def __init__(self, *, fail_commit: bool = False) -> None:
        self.calls: list[str] = []
        self._fail_commit = fail_commit

    def begin(self) -> None:
        self.calls.append("begin")

    def commit(self) -> None:
        self.calls.append("commit")
        if self._fail_commit:
            raise ConnectionError("commit failed")

    def rollback(self) -> None:
        self.calls.append("rollback")

    def close(self) -> None:
        self.calls.append("close")

    def execute(self, sql: str) -> None:
        self.calls.append(sql)


def test_commit_on_success() -> None:
    conn = FakeConnection()
    with transaction(conn):
        conn.execute("INSERT 1")
    assert conn.calls == ["begin", "INSERT 1", "commit", "close"]


def test_yields_the_same_connection() -> None:
    conn = FakeConnection()
    with transaction(conn) as tx:
        assert tx is conn
        assert conn.calls == ["begin"], "begin se volá při vstupu, commit až po těle"


def test_rollback_on_error_and_error_propagates() -> None:
    conn = FakeConnection()
    # past: `except Exception: conn.rollback()` bez `raise` chybu spolkne
    with pytest.raises(ValueError, match="bad row"):
        with transaction(conn):
            conn.execute("INSERT 1")
            raise ValueError("bad row")
    # past: commit ve `finally` by se zavolal i tady
    assert conn.calls == ["begin", "INSERT 1", "rollback", "close"]


def test_rollback_on_cancellation() -> None:
    # CancelledError dědí z BaseException: `except Exception` ho nechytí a rollback by neproběhl
    conn = FakeConnection()
    with pytest.raises(asyncio.CancelledError):
        with transaction(conn):
            raise asyncio.CancelledError()
    assert conn.calls == ["begin", "rollback", "close"]


def test_close_even_when_commit_fails() -> None:
    conn = FakeConnection(fail_commit=True)
    with pytest.raises(ConnectionError, match="commit failed"):
        with transaction(conn):
            conn.execute("INSERT 1")
    assert conn.calls[:3] == ["begin", "INSERT 1", "commit"]
    assert conn.calls[-1] == "close", "close patří do finally"


def test_each_with_block_is_a_separate_transaction() -> None:
    conn = FakeConnection()
    with transaction(conn):
        pass
    with pytest.raises(KeyError):
        with transaction(conn):
            raise KeyError("x")
    assert conn.calls == ["begin", "commit", "close", "begin", "rollback", "close"]
