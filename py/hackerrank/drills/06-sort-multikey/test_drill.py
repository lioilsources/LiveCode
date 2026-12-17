from drill import Player, rank


def players(*pairs: tuple[str, int]) -> list[Player]:
    return [Player(name=name, score=score) for name, score in pairs]


def test_rank() -> None:
    given = players(("bob", 50), ("alice", 70), ("carol", 50), ("dave", 90), ("abe", 50))
    want = players(("dave", 90), ("alice", 70), ("abe", 50), ("bob", 50), ("carol", 50))
    assert rank(given) == want, "score sestupně, při shodě name vzestupně (reverse=True otočí i jména)"


def test_rank_zero_and_negative_scores() -> None:
    given = players(("zed", 0), ("amy", -5), ("bea", 0), ("cid", 3))
    want = players(("cid", 3), ("bea", 0), ("zed", 0), ("amy", -5))
    assert rank(given) == want


def test_rank_does_not_mutate_input() -> None:
    given = players(("b", 1), ("a", 2))
    got = rank(given)
    assert given == players(("b", 1), ("a", 2)), "vstup se změnil — list.sort() řadí in place, použij sorted()"
    assert got is not given, "chci nový list, ne ten samý objekt"


def test_rank_empty() -> None:
    assert rank([]) == []
