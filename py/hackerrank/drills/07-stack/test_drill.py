import time

import pytest

from drill import balanced


@pytest.mark.parametrize(
    ("s", "want"),
    [
        ("", True),
        ("()", True),
        ("([]{})", True),
        ("{[()()]}", True),
        ("([)]", False),
        ("((", False),  # na konci musí být stack prázdný
        (")", False),  # pop z prázdného stacku — nesmí spadnout na IndexError
        ("())", False),
        ("{", False),
        ("[]]", False),
    ],
)
def test_balanced(s: str, want: bool) -> None:
    assert balanced(s) is want


def test_deep_nesting_is_linear() -> None:
    depth = 50_000
    opened = "(" * depth + "[" * depth
    good = opened + "]" * depth + ")" * depth
    bad = opened + "]" * depth + ")" * (depth - 1)

    start = time.perf_counter()
    got_good = balanced(good)
    got_bad = balanced(bad)
    elapsed = time.perf_counter() - start

    assert got_good is True
    assert got_bad is False
    assert elapsed < 2.0, f"hloubka 10^5 trvala {elapsed:.1f} s — `s.replace('()', '')` v cyklu je O(n²)"
