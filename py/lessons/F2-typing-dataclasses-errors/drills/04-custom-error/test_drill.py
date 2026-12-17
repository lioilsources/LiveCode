import pytest

from drill import AppError, ConfigError, read_port


def test_config_error_carries_fields_and_message() -> None:
    e = ConfigError("PORT", "missing")
    assert isinstance(e, AppError)
    assert isinstance(e, Exception)
    assert (e.key, e.reason) == ("PORT", "missing")
    # bez super().__init__(message) vrátí str(e) "('PORT', 'missing')"
    assert str(e) == "config PORT: missing"


def test_app_error_is_a_plain_exception_root() -> None:
    assert issubclass(AppError, Exception)
    # doménová chyba nemá být zároveň vestavěná: `except ValueError` by ji pak chytal omylem
    assert not issubclass(ConfigError, (KeyError, ValueError))


def test_read_port_ok() -> None:
    assert read_port({"PORT": "8080"}) == 8080
    assert read_port({"PORT": "1"}) == 1
    assert read_port({"PORT": "65535"}) == 65535
    assert read_port({"PORT": "80", "ADMIN_PORT": "9000"}, "ADMIN_PORT") == 9000


def test_missing_key_is_wrapped_with_cause() -> None:
    with pytest.raises(ConfigError) as info:
        read_port({})
    e = info.value
    assert (e.key, e.reason) == ("PORT", "missing")
    assert str(e) == "config PORT: missing"
    # `raise ConfigError(...)` bez `from e` nastaví jen __context__; __cause__ zůstane None
    assert isinstance(e.__cause__, KeyError)


def test_non_integer_is_wrapped_with_cause() -> None:
    with pytest.raises(ConfigError) as info:
        read_port({"DB_PORT": "abc"}, "DB_PORT")
    e = info.value
    assert (e.key, e.reason) == ("DB_PORT", "not an integer")
    assert isinstance(e.__cause__, ValueError)
    assert "abc" in str(e.__cause__)


@pytest.mark.parametrize("raw", ["0", "65536", "-1", "70000"])
def test_out_of_range_has_no_cause(raw: str) -> None:
    with pytest.raises(ConfigError) as info:
        read_port({"PORT": raw})
    e = info.value
    assert e.reason == "out of range"
    assert e.__cause__ is None


def test_all_failures_are_catchable_as_app_error() -> None:
    for env in ({}, {"PORT": "abc"}, {"PORT": "0"}):
        with pytest.raises(AppError):
            read_port(env)
