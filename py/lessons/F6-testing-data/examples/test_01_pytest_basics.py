# EXAMPLE 01 — pytest základy: assert, raises, parametrize, fixtures s úklidem, tmp_path, monkeypatch
#
#   uv run pytest lessons/F6-testing-data/examples/test_01_pytest_basics.py
#   uv run pytest lessons/F6-testing-data/examples -k parse_age -v      # jen testy se jménem *parse_age*
#
# Čti odshora dolů. Každý test ukazuje jednu věc, kterou potřebuješ na pohovoru.
# Kód pod testem je schválně ve stejném souboru; v projektu by ležel vedle
# (parsing.py + test_parsing.py).

import itertools
import logging
import os
from collections.abc import Callable, Iterator
from dataclasses import dataclass
from pathlib import Path

import pytest

log = logging.getLogger("billing")


# --- kód pod testem -----------------------------------------------------------


def parse_age(raw: str) -> int:
    try:
        age = int(raw)
    except ValueError:
        raise ValueError(f"invalid age: {raw!r}") from None
    if not 0 <= age <= 150:
        raise ValueError(f"age out of range: {age}")
    return age


def load_config(path: Path) -> dict[str, str]:
    """KEY=VALUE na řádek; prázdné řádky a # komentáře přeskočí."""
    config: dict[str, str] = {}
    for line in path.read_text(encoding="utf-8").splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        key, _, value = line.partition("=")
        config[key.strip()] = value.strip()
    return config


def greeting() -> str:
    return "Ahoj" if os.environ.get("APP_LANG") == "cs" else "Hello"


@dataclass
class Settings:
    max_items: int = 100


settings = Settings()


def clamp(n: int) -> int:
    return min(n, settings.max_items)


@dataclass(frozen=True)
class User:
    id: int
    name: str
    role: str = "member"


class FakeConnection:
    """Stojí za čímkoli, co se musí zavřít: DB spojení, soubor, HTTP klient."""

    def __init__(self) -> None:
        self.closed = False
        self.queries: list[str] = []

    def execute(self, sql: str) -> None:
        if self.closed:
            raise RuntimeError("connection is closed")
        self.queries.append(sql)

    def close(self) -> None:
        self.closed = True


# --- 1) assert: obyčejný výraz; pytest ho přepíše a při pádu ukáže obě strany ---


def test_assert_compares_values_deeply() -> None:
    got = {"tags": ["a", "b"], "roles": ["admin"]}
    same, copy = got, {"tags": ["a", "b"], "roles": ["admin"]}

    assert got == copy  # == porovnává hodnoty do hloubky (≈ reflect.DeepEqual, Jest toEqual)
    assert got is same  # `is` porovnává identitu (≈ Jest toBe)…
    assert got is not copy  # …takže dva stejné slovníky nejsou `is`
    assert "a" in got["tags"]  # žádné matchery: jakýkoli výraz, který dá bool


def test_floats_are_compared_with_approx() -> None:
    assert 0.1 + 0.2 != 0.3
    assert 0.1 + 0.2 == pytest.approx(0.3)


# --- 2) pytest.raises ------------------------------------------------------------


def test_raises_checks_type_and_message() -> None:
    with pytest.raises(ValueError, match="invalid age"):  # match = re.search nad str(výjimky)
        parse_age("abc")


def test_raises_hands_you_the_exception() -> None:
    with pytest.raises(ValueError) as excinfo:
        parse_age("200")
        # ⚠️ sem se kód už nedostane: výjimka blok ukončila. Asserty patří ZA blok.
    assert str(excinfo.value) == "age out of range: 200"


# --- 3) parametrize = table-driven test -----------------------------------------


@pytest.mark.parametrize(
    ("raw", "want"),
    [
        ("0", 0),
        ("42", 42),
        ("007", 7),
        pytest.param(" 7 ", 7, id="int-ignores-whitespace"),  # id = jméno řádku tabulky (≈ t.Run(name))
    ],
)
def test_parse_age_valid(raw: str, want: int) -> None:
    assert parse_age(raw) == want


@pytest.mark.parametrize(
    "raw",
    ["", "abc", "1.5", "-1", "151"],
    ids=["empty", "letters", "float", "negative", "too-old"],
)
def test_parse_age_invalid(raw: str) -> None:
    with pytest.raises(ValueError):
        parse_age(raw)


# --- 4) fixtures: setup + úklid, závislosti, továrna, scope ---------------------


@pytest.fixture
def opened() -> Iterator[list[FakeConnection]]:
    """Hlídač úniků. Vzniká PRVNÍ (`conn` na něm závisí), uklízí se POSLEDNÍ."""
    registry: list[FakeConnection] = []
    yield registry
    assert all(c.closed for c in registry), "fixture `conn` po sobě neuklidila"


@pytest.fixture
def conn(opened: list[FakeConnection]) -> Iterator[FakeConnection]:  # fixture závisí na fixture
    connection = FakeConnection()  # setup
    opened.append(connection)
    yield connection  # ← tady běží test
    connection.close()  # teardown: proběhne, i když test spadne (≈ t.Cleanup)


def test_fixture_is_injected_by_parameter_name(conn: FakeConnection) -> None:
    conn.execute("SELECT 1")
    assert conn.queries == ["SELECT 1"]
    assert not conn.closed  # zavře se až po testu; `opened` pak zkontroluje, že opravdu


def test_every_test_gets_a_fresh_fixture(conn: FakeConnection) -> None:
    assert conn.queries == []  # nic z předchozího testu: default je scope="function"


@pytest.fixture
def make_user() -> Callable[..., User]:
    """Factory fixture: test řekne jen to, co je pro něj podstatné, zbytek jsou defaulty."""
    ids = itertools.count(1)

    def _make(name: str = "Eva", role: str = "member") -> User:
        return User(id=next(ids), name=name, role=role)

    return _make


def test_factory_fixture_builds_objects_on_demand(make_user: Callable[..., User]) -> None:
    admin = make_user(role="admin")
    other = make_user("Olda")
    assert admin == User(id=1, name="Eva", role="admin")
    assert other == User(id=2, name="Olda", role="member")


CREATED = {"catalog": 0}


@pytest.fixture(scope="module")
def catalog() -> dict[str, int]:
    """scope="module": vyrobí se jednou na soubor. Jen pro drahé věci, do kterých testy NEZAPISUJÍ."""
    CREATED["catalog"] += 1
    return {"pen": 50, "book": 300}


def test_module_scoped_fixture_is_created_once(catalog: dict[str, int]) -> None:
    assert catalog["pen"] == 50
    assert CREATED["catalog"] == 1


def test_module_scoped_fixture_is_shared(catalog: dict[str, int]) -> None:
    assert catalog["book"] == 300
    assert CREATED["catalog"] == 1  # pořád 1: druhý test dostal tentýž objekt


# --- 5) vestavěné fixtures --------------------------------------------------------


def test_tmp_path_is_a_fresh_directory(tmp_path: Path) -> None:
    file = tmp_path / "app.env"  # pathlib.Path, pro každý test jiný adresář (≈ t.TempDir())
    file.write_text("PORT=8080\n\n# comment\nDEBUG = true\n", encoding="utf-8")
    assert load_config(file) == {"PORT": "8080", "DEBUG": "true"}


def test_monkeypatch_env_is_undone_after_the_test(monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setenv("APP_LANG", "cs")  # ≈ t.Setenv
    assert greeting() == "Ahoj"
    monkeypatch.delenv("APP_LANG")
    assert greeting() == "Hello"


def test_monkeypatch_sets_an_attribute_on_an_object(monkeypatch: pytest.MonkeyPatch) -> None:
    monkeypatch.setattr(settings, "max_items", 3)  # (objekt, jméno, hodnota); po testu zpět na 100
    assert clamp(10) == 3


def test_monkeypatch_did_not_leak() -> None:
    assert settings.max_items == 100
    assert clamp(10) == 10


def test_capsys_captures_stdout(capsys: pytest.CaptureFixture[str]) -> None:
    print("order 7 shipped")
    assert capsys.readouterr().out == "order 7 shipped\n"


def test_caplog_captures_log_records(caplog: pytest.LogCaptureFixture) -> None:
    with caplog.at_level(logging.WARNING, logger="billing"):
        log.warning("retry %d of %d", 2, 3)
    assert caplog.messages == ["retry 2 of 3"]
    assert caplog.records[0].levelname == "WARNING"
