import io
from dataclasses import dataclass
from typing import NamedTuple, is_protocol

from drill import Closer, HasId, close_all, index_by_id


@dataclass(frozen=True)
class User:  # nedědí z HasId: protokol splňuje tvarem, jako typ v Go splňuje interface
    id: str
    name: str


class Tag(NamedTuple):
    id: str
    label: str


class Session:
    def __init__(self, token: str) -> None:
        self._token = token

    @property
    def id(self) -> str:  # id spočítané za běhu taky stačí
        return f"s-{self._token}"


class Connection:  # nedědí z Closer
    def __init__(self) -> None:
        self.closed = 0

    def close(self) -> None:
        self.closed += 1


def test_has_id_and_closer_are_protocols() -> None:
    # s ABC by testy chování prošly taky (za běhu je všechno duck typing),
    # jenže mypy by pak User odmítl: nedědí
    assert is_protocol(HasId), "class HasId(Protocol): ..."
    assert is_protocol(Closer), "class Closer(Protocol): ..."
    assert HasId not in User.__mro__


def test_has_id_declares_a_read_only_id() -> None:
    # `id: str` v protokolu znamená „jde číst i ZAPSAT"; frozen dataclass ani NamedTuple
    # zapsat nejde, takže by je mypy odmítl. Čtení stačí → @property.
    assert isinstance(vars(HasId).get("id"), property), "@property def id(self) -> str: ..."


def test_index_by_id_accepts_anything_with_an_id() -> None:
    ann, bob = User("u1", "Ann"), User("u2", "Bob")
    users = index_by_id([ann, bob])
    assert users == {"u1": ann, "u2": bob}
    assert users["u2"].name == "Bob"  # vrací celé T, ne jen „něco s id"
    assert index_by_id([Tag("t1", "python")]) == {"t1": Tag("t1", "python")}
    assert list(index_by_id([Session("abc")])) == ["s-abc"]


def test_index_by_id_edges() -> None:
    assert index_by_id([]) == {}
    assert index_by_id(u for u in [User("u1", "Ann")]) == {"u1": User("u1", "Ann")}
    # stejné id: poslední vyhrává, pořadí klíčů podle prvního výskytu
    index = index_by_id([User("u1", "old"), User("u2", "Bob"), User("u1", "new")])
    assert index["u1"].name == "new"
    assert list(index) == ["u1", "u2"]


def test_index_by_id_is_generic_with_a_protocol_bound() -> None:
    params = index_by_id.__type_params__
    assert len(params) == 1, "def index_by_id[T: HasId](...)"
    assert params[0].__bound__ is HasId, "bound typového parametru má být protokol HasId"


def test_close_all_closes_only_closers() -> None:
    a, b = Connection(), Connection()
    buffer = io.StringIO()  # stdlib o tvém protokolu neví, a přesto ho splňuje
    assert close_all([a, "text", 42, None, buffer, b]) == 3
    assert (a.closed, b.closed, buffer.closed) == (1, 1, True)


def test_close_all_with_nothing_to_close() -> None:
    assert close_all([]) == 0
    assert close_all([1, "x", object()]) == 0
    assert close_all(iter([Connection()])) == 1


def test_closer_is_runtime_checkable() -> None:
    # bez @runtime_checkable hodí isinstance TypeError
    assert isinstance(Connection(), Closer)
    assert not isinstance("text", Closer)
