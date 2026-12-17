import time

import pytest

from task import top_k_words


@pytest.mark.parametrize(
    ("text", "k", "want"),
    [
        pytest.param("the cat and The dog and the bird", 2, ["the", "and"], id="sample"),
        pytest.param("b a c b a c", 3, ["a", "b", "c"], id="tie-alphabetical"),
        # most_common(2) vrátí b, a — při shodě drží pořadí prvního výskytu
        pytest.param("b a c b a c", 2, ["a", "b"], id="tie-cut-by-k"),
        pytest.param("x y x", 10, ["x", "y"], id="k-bigger-than-distinct-words"),
        pytest.param("  go\tgo\n\ngo  rust \t", 2, ["go", "rust"], id="all-kinds-of-whitespace"),
        pytest.param("Go GO go gO Rust", 1, ["go"], id="case-insensitive"),
        pytest.param("", 3, [], id="empty-text"),
    ],
)
def test_top_k_words(text: str, k: int, want: list[str]) -> None:
    assert top_k_words(text, k) == want


def test_large() -> None:
    distinct = 50_000
    words = [f"w{i:05d}" for i in range(distinct - 1, -1, -1)]  # w49999 … w00000, každé 2×
    text = " ".join(words + words + ["Zzz", "zzz", "ZZZ"])  # a jedno slovo 3×

    start = time.perf_counter()
    got = top_k_words(text, 3)
    elapsed = time.perf_counter() - start

    assert got == ["zzz", "w00000", "w00001"]
    assert elapsed < 2.0, f"10^5 slov trvalo {elapsed:.1f} s — `words.count(w)` v cyklu je O(n²), použij Counter"
