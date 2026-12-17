import pytest

from drill import ids_by_status, ranked, top_k_words

TEXT = "the cat and the hat and the bat"


def test_top_k_words_counts() -> None:
    assert top_k_words(TEXT, 2) == [("the", 3), ("and", 2)]
    assert top_k_words("The the THE dog", 1) == [("the", 3)]


def test_top_k_words_breaks_ties_alphabetically() -> None:
    # Counter.most_common(3) vrací shody v pořadí prvního výskytu: třetí by byl "cat"
    assert top_k_words(TEXT, 3) == [("the", 3), ("and", 2), ("bat", 1)]
    assert top_k_words("b a c b a c", 3) == [("a", 2), ("b", 2), ("c", 2)]


def test_top_k_words_edges() -> None:
    assert top_k_words(TEXT, 10) == [("the", 3), ("and", 2), ("bat", 1), ("cat", 1), ("hat", 1)]
    assert top_k_words(TEXT, 0) == []
    assert top_k_words("", 3) == []
    assert top_k_words("   \n  ", 3) == []


def test_ranked_score_desc_then_name_asc() -> None:
    scores = [("cyril", 7), ("ann", 9), ("dan", 7), ("bob", 7)]
    # `sorted(..., reverse=True)` nad (score, name) by otočilo i jména: ann, dan, cyril, bob
    assert ranked(scores) == [("ann", 9), ("bob", 7), ("cyril", 7), ("dan", 7)]


def test_ranked_does_not_mutate_input() -> None:
    scores = [("cyril", 7), ("ann", 9), ("bob", 7)]
    result = ranked(scores)
    # past: `scores.sort(...)` řadí na místě a vrací None
    assert result is not None
    assert result is not scores
    assert scores == [("cyril", 7), ("ann", 9), ("bob", 7)]


def test_ranked_accepts_any_sequence() -> None:
    assert ranked((("b", 1), ("a", 1))) == [("a", 1), ("b", 1)]
    assert ranked([]) == []


def test_ids_by_status_groups_in_input_order() -> None:
    orders = [("o1", "paid"), ("o2", "open"), ("o3", "paid"), ("o4", "cancelled"), ("o5", "open")]
    groups = ids_by_status(orders)
    assert groups == {"paid": ["o1", "o3"], "open": ["o2", "o5"], "cancelled": ["o4"]}
    assert list(groups) == ["paid", "open", "cancelled"]


def test_ids_by_status_reads_a_generator_once() -> None:
    assert ids_by_status((f"o{i}", "open") for i in range(3)) == {"open": ["o0", "o1", "o2"]}
    assert ids_by_status([]) == {}


def test_ids_by_status_returns_a_plain_dict() -> None:
    groups = ids_by_status([("o1", "paid")])
    # vrácený defaultdict by tu klíč tiše založil místo KeyError
    with pytest.raises(KeyError):
        groups["shipped"]
    assert "shipped" not in groups
