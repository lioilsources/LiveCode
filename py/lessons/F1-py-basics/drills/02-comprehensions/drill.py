# DRILL 02 — comprehensions: list, dict, set (≈ `for` + `append` / `m[k] = v` v Go, na jeden řádek)
#
# Napiš tři funkce, každou jako JEDEN `return` s comprehension:
#
#   def squares_of_even(nums: list[int]) -> list[int]
#       čtverce sudých čísel, v pořadí vstupu          [1, 2, 3, 4] → [4, 16]
#
#   def drop_none(params: dict[str, int | None]) -> dict[str, int]
#       jen položky, kde hodnota není None             {"page": 0, "limit": None} → {"page": 0}
#       ⚠️ 0 je platná hodnota a musí zůstat
#
#   def unique_domains(emails: list[str]) -> set[str]
#       domény (část za @) malými písmeny              ["a@Example.com", "b@example.com"] → {"example.com"}
#
# Sval: `[expr for x in xs if cond]`, `{k: v for k, v in d.items() if cond}`, `{expr for x in xs}`.
#
#   uv run pytest lessons/F1-py-basics/drills/02-comprehensions
