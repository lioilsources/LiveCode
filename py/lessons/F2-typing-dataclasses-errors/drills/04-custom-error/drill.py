# DRILL 04 — vlastní výjimka s poli + `raise … from` (≈ fmt.Errorf("…: %w", err))
#
# Napiš:
#
#   class AppError(Exception)              — kořen doménových chyb, bez těla
#
#   class ConfigError(AppError)
#     - __init__(self, key: str, reason: str)
#     - atributy .key a .reason
#     - str(e) == "config <key>: <reason>"
#
#   def read_port(env: Mapping[str, str], key: str = "PORT") -> int
#     - klíč v env chybí      → ConfigError(key, "missing"),        příčina = původní KeyError
#     - hodnota není int      → ConfigError(key, "not an integer"), příčina = původní ValueError
#     - číslo mimo 1..65535   → ConfigError(key, "out of range"),   bez příčiny
#     - jinak vrátí port jako int
#
# Ven nesmí utéct KeyError ani ValueError; test se dívá na `__cause__`.
#
# Sval: `class X(Exception)` + `super().__init__(message)`, `except KeyError as e:`
# + `raise ConfigError(...) from e`, víc `except` větví pod jedním `try`.
#
#   uv run pytest lessons/F2-typing-dataclasses-errors/drills/04-custom-error
#   uv run mypy lessons/F2-typing-dataclasses-errors/drills/04-custom-error
