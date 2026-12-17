from drill import coalesce, effective_limit, retries_from, search_term


def test_effective_limit_default_only_for_none() -> None:
    assert effective_limit() == 20
    assert effective_limit(None) == 20
    assert effective_limit(50) == 50


def test_effective_limit_zero_is_a_valid_value() -> None:
    assert effective_limit(0) == 0, "`limit or 20` spolkne nulu; testuj `limit is None`"


def test_effective_limit_is_capped_at_100() -> None:
    assert effective_limit(100) == 100
    assert effective_limit(500) == 100


def test_search_term() -> None:
    assert search_term() == "*"
    assert search_term(None) == "*"
    assert search_term("go") == "go"
    assert search_term("") == "", '`q or "*"` spolkne prázdný string'


def test_coalesce_returns_first_value_that_is_not_none() -> None:
    assert coalesce(None, 5, 7) == 5
    assert coalesce(3) == 3
    assert coalesce(None, 0, 5) == 0, "`a or b or c` přeskočí nulu"


def test_coalesce_without_a_value_is_none() -> None:
    assert coalesce() is None
    assert coalesce(None, None) is None


def test_retries_from() -> None:
    assert retries_from({}) == 3
    assert retries_from({"retries": None}) == 3
    assert retries_from({"retries": 5, "timeout": 30}) == 5
    assert retries_from({"retries": 0}) == 0, '`config.get("retries") or 3` z nuly udělá trojku'
