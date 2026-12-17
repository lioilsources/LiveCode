import io
import time

import pytest

from drill import read_ints


def test_basic() -> None:
    assert read_ints(io.StringIO("5\n3 1 4 1 5\n")) == [3, 1, 4, 1, 5]


@pytest.mark.parametrize(
    "text",
    [
        pytest.param("4\r\n-1 2\r\n3 -4\r\n", id="windows-line-endings"),
        pytest.param("4 -1 2 3 -4", id="one-line-no-trailing-newline"),
        pytest.param("\n\n4\n-1\n2\n3\n-4\n\n", id="one-number-per-line-and-blank-lines"),
    ],
)
def test_layout_does_not_matter(text: str) -> None:
    assert read_ints(io.StringIO(text)) == [-1, 2, 3, -4], "rozděluj na tokeny, ne na řádky"


def test_zero_gives_empty_list() -> None:
    assert read_ints(io.StringIO("0\n")) == []


def test_takes_exactly_n_numbers() -> None:
    # za polem vstup běžně pokračuje (počet dotazů, další pole…) — to už není tvoje
    assert read_ints(io.StringIO("2\n10 20\n99\n")) == [10, 20]


@pytest.mark.parametrize(
    "text",
    [
        pytest.param("3\n1 2\n", id="fewer-numbers-than-n"),
        pytest.param("2\n1 x\n", id="token-is-not-a-number"),
        pytest.param("", id="empty-input"),  # tokens[0] na prázdném listu je IndexError, ne ValueError
    ],
)
def test_errors(text: str) -> None:
    with pytest.raises(ValueError):
        read_ints(io.StringIO(text))


def test_is_fast() -> None:
    n = 500_000
    text = f"{n}\n" + " ".join(map(str, range(n)))

    start = time.perf_counter()
    got = read_ints(io.StringIO(text))
    elapsed = time.perf_counter() - start

    assert len(got) == n
    assert got[-1] == n - 1
    assert elapsed < 2.0, (
        f"5·10^5 čísel trvalo {elapsed:.1f} s — to je timeout. `tokens.pop(0)` v cyklu? "
        "Každý pop(0) posune celý zbytek listu."
    )
