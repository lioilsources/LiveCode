import dataclasses
import math

import pytest

from drill import Circle, Rect, Triangle, area, describe


def test_area() -> None:
    assert area(Circle(1.0)) == pytest.approx(math.pi)
    assert area(Rect(2.0, 3.0)) == 6.0
    assert area(Triangle(base=4.0, height=5.0)) == 10.0


def test_shapes_are_frozen_dataclasses() -> None:
    assert Rect(2.0, 3.0) == Rect(2.0, 3.0)  # dataclass dodá __eq__
    assert repr(Circle(1.5)) == "Circle(r=1.5)"  # i __repr__
    circle = Circle(1.0)
    with pytest.raises(dataclasses.FrozenInstanceError):
        circle.r = 2.0  # type: ignore[misc]  # frozen=True


def test_area_of_unknown_type_raises() -> None:
    # bez `case _` by funkce tiše vrátila None
    # (AssertionError je tu kvůli assert_never z F2; teď stačí raise TypeError)
    with pytest.raises((TypeError, AssertionError)):
        area("hexagon")  # type: ignore[arg-type]
    with pytest.raises((TypeError, AssertionError)):
        area({"kind": "circle", "r": 1.0})  # type: ignore[arg-type]  # dict není Circle


@pytest.mark.parametrize(
    ("event", "expected"),
    [
        ({"type": "click", "x": 10, "y": 20}, "click at (10, 20)"),
        ({"type": "click", "x": 0, "y": -5, "button": "left"}, "click at (0, -5)"),  # klíče navíc nevadí
        ({"type": "key", "key": "q"}, "quit"),
        ({"type": "key", "key": "a"}, "key a"),
        ({"type": "key", "key": "q", "shift": True}, "quit"),
        ({"type": "click", "x": "10", "y": 20}, "unknown"),  # x není int → `"x": int(x)` v patternu
        ({"type": "click", "x": 10}, "unknown"),  # chybí y
        ({"type": "key", "key": 113}, "unknown"),  # key není str → `"key": str(key)`
        ({"type": "key"}, "unknown"),
        ({"type": "scroll", "dy": 3}, "unknown"),
        ({}, "unknown"),
    ],
)
def test_describe(event: dict[str, object], expected: str) -> None:
    assert describe(event) == expected
