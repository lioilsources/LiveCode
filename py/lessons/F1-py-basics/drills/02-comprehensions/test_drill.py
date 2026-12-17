import ast
import inspect

import pytest

import drill
from drill import drop_none, squares_of_even, unique_domains


def test_squares_of_even() -> None:
    assert squares_of_even([1, 2, 3, 4]) == [4, 16]
    assert squares_of_even([-2, 0, 7]) == [4, 0]
    assert squares_of_even([]) == []


def test_drop_none_keeps_zero() -> None:
    # `if value` by zahodil i nulu; správně je `if value is not None`
    assert drop_none({"page": 0, "limit": None, "offset": 20}) == {"page": 0, "offset": 20}
    assert drop_none({}) == {}


def test_drop_none_keeps_insertion_order() -> None:
    assert list(drop_none({"b": 1, "x": None, "a": 2})) == ["b", "a"]


def test_unique_domains() -> None:
    emails = ["eva@Example.com", "adam@example.com", "iva@example.org"]
    assert unique_domains(emails) == {"example.com", "example.org"}
    assert unique_domains([]) == set()  # prázdný set je set(), `{}` je prázdný dict


def test_inputs_are_not_mutated() -> None:
    nums = [1, 2, 3, 4]
    params: dict[str, int | None] = {"page": 0, "limit": None}
    squares_of_even(nums)
    drop_none(params)
    assert nums == [1, 2, 3, 4]
    assert params == {"page": 0, "limit": None}


@pytest.mark.parametrize(
    ("function_name", "node_type", "shape"),
    [
        ("squares_of_even", ast.ListComp, "[expr for x in xs if cond]"),
        ("drop_none", ast.DictComp, "{k: v for k, v in d.items() if cond}"),
        ("unique_domains", ast.SetComp, "{expr for x in xs}"),
    ],
)
def test_written_as_a_comprehension(function_name: str, node_type: type[ast.AST], shape: str) -> None:
    # tenhle drill je o tvaru: smyčka s append / set(...) kolem listu projde ostatní testy, tenhle ne
    tree = ast.parse(inspect.getsource(drill))
    function = next(n for n in ast.walk(tree) if isinstance(n, ast.FunctionDef) and n.name == function_name)
    found = {type(node) for node in ast.walk(function)}
    assert node_type in found, f"{function_name}: napiš to jako {shape}"
