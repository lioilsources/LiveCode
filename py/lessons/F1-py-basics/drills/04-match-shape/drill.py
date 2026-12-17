# DRILL 04 — match: type switch nad dataclassami a nad dictem
#
# Napiš:
#
#   @dataclass(frozen=True)
#   class Circle:     r: float
#   class Rect:       w: float, h: float
#   class Triangle:   base: float, height: float
#
#   type Shape = Circle | Rect | Triangle
#
#   def area(shape: Shape) -> float
#       match shape: case Circle(r=r): …
#       cokoli jiného → v `case _` raise TypeError
#
#   def describe(event: dict[str, object]) -> str
#       {"type": "click", "x": 10, "y": 20}   → "click at (10, 20)"   (x i y musí být int)
#       {"type": "key", "key": "q"}           → "quit"
#       {"type": "key", "key": <jiný str>}    → "key <key>"
#       cokoli jiného                         → "unknown"
#       klíče navíc nevadí
#
# Sval: `match x:`, `case Circle(r=r):`, `case {"type": "click", "x": int(x)}:`, `case _:`.
#
#   uv run pytest lessons/F1-py-basics/drills/04-match-shape
