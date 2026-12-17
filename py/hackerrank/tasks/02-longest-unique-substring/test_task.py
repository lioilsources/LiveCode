import time

import pytest

from task import longest_unique_substring


@pytest.mark.parametrize(
    ("s", "want"),
    [
        ("abcabcbb", 3),
        ("bbbbb", 1),
        ("pwwkew", 3),
        ("", 0),
        ("a", 1),
        ("abcdef", 6),
        ("abba", 2),  # levý okraj nesmí couvat: po "abb" je left = 2, 'a' na indexu 0 už je mimo okno
        ("dvdf", 3),
        ("čočka", 4),  # "očka"; v Go by bajty daly 5, Python str počítá znaky sám
        ("a\U0001f600b\U0001f600", 3),  # emoji mimo BMP je 1 znak (v JS/TS má `length` 2)
    ],
)
def test_longest_unique_substring(s: str, want: int) -> None:
    assert longest_unique_substring(s) == want


def test_large_repeating_alphabet() -> None:
    s = "abcdefghijklmnopqrstuvwxyz" * (200_000 // 26)  # nejdelší unikátní běh je 26

    start = time.perf_counter()
    got = longest_unique_substring(s)
    elapsed = time.perf_counter() - start

    assert got == 26
    assert elapsed < 2.0, f"2·10^5 znaků trvalo {elapsed:.1f} s — O(n²)?"


def test_large_all_distinct_run() -> None:
    # 15 000 různých znaků a pak totéž znovu: okno naroste na 15 000 a už se nezvětší.
    # „Pro každý začátek jdi doprava, dokud to jde" je tady O(n²).
    block = "".join(chr(0x4E00 + i) for i in range(15_000))
    s = block + block

    start = time.perf_counter()
    got = longest_unique_substring(s)
    elapsed = time.perf_counter() - start

    assert got == 15_000
    assert elapsed < 2.0, f"3·10^4 znaků trvalo {elapsed:.1f} s — okno začínáš pokaždé od nuly?"
