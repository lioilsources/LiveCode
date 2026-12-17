import http.client
import io
import json
import socket
import urllib.error
import urllib.parse
import urllib.request
from email.message import Message
from urllib.response import addinfourl

import pytest

from task import total_goals

BASE_URL = "http://jsonmock.test"  # .test je rezervovaná doména; na síť se stejně nejde


def game(competition: str, year: int, round_: str, team1: str, team2: str, goals1: str, goals2: str) -> dict[str, object]:
    return {
        "competition": competition,
        "year": year,
        "round": round_,
        "team1": team1,
        "team2": team2,
        "team1goals": goals1,  # záměrně string — tak to vrací jsonmock
        "team2goals": goals2,
    }


CL = "UEFA Champions League"
FIXTURES = [
    game(CL, 2011, "GroupH", "Barcelona", "AC Milan", "2", "2"),
    game(CL, 2011, "GroupH", "Barcelona", "Viktoria Plzen", "2", "0"),
    game(CL, 2011, "GroupH", "BATE Borisov", "Barcelona", "0", "5"),
    game(CL, 2011, "GroupH", "AC Milan", "Barcelona", "2", "3"),
    game(CL, 2011, "GroupH", "Viktoria Plzen", "Barcelona", "0", "4"),
    game(CL, 2011, "R16", "Bayer Leverkusen", "Barcelona", "1", "3"),
    game(CL, 2011, "R16", "Barcelona", "Bayer Leverkusen", "7", "1"),
    game(CL, 2011, "QF", "AC Milan", "Barcelona", "0", "0"),
    game(CL, 2011, "QF", "Barcelona", "AC Milan", "3", "1"),
    game(CL, 2011, "SF", "Chelsea", "Barcelona", "1", "0"),
    game(CL, 2011, "SF", "Barcelona", "Chelsea", "2", "2"),
    game(CL, 2012, "GroupG", "Barcelona", "Spartak Moskva", "3", "2"),  # jiný rok
    game(CL, 2011, "GroupA", "Real Madrid", "Lyon", "4", "0"),  # jiný tým
    game("English Premier League", 2011, "R1", "Brighton & Hove Albion", "Chelsea", "1", "3"),
]

# Barcelona 2011: team1 = 2+2+7+3+2 = 16, team2 = 5+3+4+3+0+0 = 15 → 31
BARCELONA_2011 = 31


class FakeAPI(urllib.request.BaseHandler):
    """Falešný transport pro urllib: chová se jako jsonmock.hackerrank.com, bez sítě.

    Obdoba `httptest.Server` z Go verze úlohy (a `httpx2.MockTransport` z lekce F6).
    """

    def __init__(self, per_page: int, fail_on_request: int | None = None) -> None:
        self.per_page = per_page
        self.fail_on_request = fail_on_request  # kolikátý request dostane HTTP 500
        self.urls: list[str] = []

    def http_open(self, req: urllib.request.Request) -> addinfourl:
        url = req.full_url
        self.urls.append(url)
        if len(self.urls) > 50:
            raise AssertionError("přes 50 requestů — nekonečné stránkování? (total_pages může být 0)")
        if any(ch.isspace() for ch in url):
            # totéž by ti řekl skutečný http.client
            raise http.client.InvalidURL(f"URL can't contain control characters. {url!r} (found at least ' ')")
        if len(self.urls) == self.fail_on_request:
            return self._respond(url, 500, {"error": "boom"})

        parts = urllib.parse.urlsplit(url)
        if parts.path != "/api/football_matches":
            return self._respond(url, 404, {"error": "not found"})
        query = urllib.parse.parse_qs(parts.query)
        year = int(query.get("year", ["0"])[0])
        page = max(1, int(query.get("page", ["1"])[0]))
        rows = [
            m
            for m in FIXTURES
            if m["year"] == year
            and all(m[side] == query[side][0] for side in ("team1", "team2") if side in query)
        ]
        lo = (page - 1) * self.per_page
        return self._respond(
            url,
            200,
            {
                "page": page,
                "per_page": self.per_page,
                "total": len(rows),
                "total_pages": (len(rows) + self.per_page - 1) // self.per_page,
                "data": rows[lo : lo + self.per_page],
            },
        )

    https_open = http_open

    @staticmethod
    def _respond(url: str, status: int, payload: object) -> addinfourl:
        resp = addinfourl(io.BytesIO(json.dumps(payload).encode()), Message(), url, status)
        resp.msg = "OK" if status == 200 else "Internal Server Error"  # čte ho HTTPErrorProcessor
        return resp


def opener_for(api: FakeAPI) -> urllib.request.OpenerDirector:
    """Opener, který umí jen falešný transport + standardní převod 4xx/5xx na HTTPError."""
    opener = urllib.request.OpenerDirector()
    opener.add_handler(api)
    opener.add_handler(urllib.request.HTTPDefaultErrorHandler())
    opener.add_handler(urllib.request.HTTPErrorProcessor())
    return opener


@pytest.fixture(autouse=True)
def no_real_network(monkeypatch: pytest.MonkeyPatch) -> None:
    def refuse(*args: object, **kwargs: object) -> None:
        raise AssertionError("test nesmí na síť — volej `opener.open(url)`, ne `urllib.request.urlopen(url)`")

    monkeypatch.setattr(socket, "getaddrinfo", refuse)
    monkeypatch.setattr(socket, "create_connection", refuse)


def test_all_pages_for_both_sides() -> None:
    api = FakeAPI(per_page=2)

    got = total_goals(BASE_URL, "Barcelona", 2011, opener=opener_for(api))

    assert got == BARCELONA_2011, "prošel jsi VŠECHNY stránky pro team1 i team2?"
    # team1: 5 zápasů → 3 stránky; team2: 6 zápasů → 3 stránky
    assert len(api.urls) == 6, f"čekám 6 requestů (3 stránky team1 + 3 stránky team2), bylo jich {len(api.urls)}"


def test_single_page() -> None:
    api = FakeAPI(per_page=100)

    got = total_goals(BASE_URL, "Barcelona", 2011, opener=opener_for(api))

    assert got == BARCELONA_2011
    assert len(api.urls) == 2, "u total_pages = 1 nesmíš volat page=2"


def test_unknown_team_has_zero_pages() -> None:
    api = FakeAPI(per_page=2)

    got = total_goals(BASE_URL, "Sparta Praha", 2011, opener=opener_for(api))

    assert got == 0
    assert len(api.urls) == 2, "total_pages = 0: jedna stránka pro team1, jedna pro team2 a konec"


@pytest.mark.parametrize(
    ("team", "want"),
    [
        pytest.param("Real Madrid", 4, id="space"),
        pytest.param("Brighton & Hove Albion", 1, id="ampersand"),  # replace(" ", "%20") nestačí
    ],
)
def test_team_name_is_escaped(team: str, want: int) -> None:
    api = FakeAPI(per_page=2)

    assert total_goals(BASE_URL, team, 2011, opener=opener_for(api)) == want, "escapuješ jméno týmu v URL?"


@pytest.mark.parametrize(
    "fail_on_request",
    [
        pytest.param(1, id="first-request"),
        pytest.param(2, id="second-page"),  # `except: break` by tady vrátilo částečný součet
    ],
)
def test_http_500_is_an_error(fail_on_request: int) -> None:
    api = FakeAPI(per_page=2, fail_on_request=fail_on_request)

    with pytest.raises(urllib.error.URLError):  # HTTPError je její podtřída
        total_goals(BASE_URL, "Barcelona", 2011, opener=opener_for(api))
