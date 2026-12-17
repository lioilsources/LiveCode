# DRILL 06 — Counter, řazení podle víc klíčů, defaultdict (vzory pro „rychlé" úlohy)
#
# Napiš:
#
#   def top_k_words(text: str, k: int) -> list[tuple[str, int]]
#     - slova = text.lower().split()
#     - k nejčastějších jako (slovo, počet): počet sestupně, při shodě slovo abecedně
#
#   def ranked(scores: Sequence[tuple[str, int]]) -> list[tuple[str, int]]
#     - dvojice (name, score): score sestupně, při shodě name vzestupně
#     - vstup NEMĚŇ, vrať nový list
#
#   def ids_by_status(orders: Iterable[tuple[str, str]]) -> dict[str, list[str]]
#     - dvojice (order_id, status) → {status: [order_id, …]}, všechno v pořadí vstupu
#     - vrať obyčejný dict: čtení neznámého statusu musí hodit KeyError
#
# Sval: `Counter(words)`, `sorted(xs, key=lambda kv: (-kv[1], kv[0]))[:k]`,
# `defaultdict(list)` + `groups[k].append(v)` + `return dict(groups)`.
#
#   uv run pytest lessons/F2-typing-dataclasses-errors/drills/06-collections
#   uv run mypy lessons/F2-typing-dataclasses-errors/drills/06-collections
