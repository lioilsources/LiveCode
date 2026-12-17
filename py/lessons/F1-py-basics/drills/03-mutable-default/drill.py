# DRILL 03 — mutable default a sdílený stav (past, kterou Go nemá)
#
# Napiš:
#
#   def add_tag(tag: str, tags: list[str] | None = None) -> list[str]
#       - vrátí NOVÝ list: původní tagy + tag na konci
#       - bez `tags` začíná od prázdného listu; dvě volání spolu nic nesdílí
#       - list volajícího se nesmí změnit
#
#   class Basket:
#       def __init__(self, items: list[str] | None = None) -> None
#       def add(self, item: str) -> None
#       atribut `items: list[str]`
#       - každý košík má VLASTNÍ list: nesdílí ho s jiným košíkem
#         ani s listem, který dostal v konstruktoru (udělej si kopii)
#
# Sval: `xs: list[str] | None = None`, `if xs is None: xs = []`, `[*xs, item]`, `list(xs)`,
#       `self.items = …` v `__init__` (ne atribut na úrovni třídy).
#
#   uv run pytest lessons/F1-py-basics/drills/03-mutable-default
