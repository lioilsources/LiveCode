from typing import Optional
from urllib.request import OpenerDirector

# Hodí se: urllib.request, urllib.parse, json.


def total_goals(base_url: str, team: str, year: int, opener: Optional[OpenerDirector] = None) -> int:
    """Sečte góly týmu team v roce year jako team1 i team2 přes všechny stránky
    API na base_url (viz README). Selhání requestu nebo odpověď 4xx/5xx nechá
    propadnout jako výjimku (urllib.error.URLError / HTTPError).

    HTTP volej přes `opener.open(url)` — chová se stejně jako
    `urllib.request.urlopen(url)`. Když opener nepřijde, vyrob si výchozí:
    `urllib.request.build_opener()`. Test ti podstrčí opener s falešným
    transportem (obdoba httptest.Server), na síť se v něm nejde.
    """
    raise NotImplementedError("TODO")
