import json
import urllib.parse
import urllib.request
from typing import Any, Dict, Optional
from urllib.request import OpenerDirector


def total_goals(base_url: str, team: str, year: int, opener: Optional[OpenerDirector] = None) -> int:
    """Sečte góly týmu team v roce year jako team1 i team2 přes všechny stránky
    API na base_url (viz README). Selhání requestu nebo odpověď 4xx/5xx nechá
    propadnout jako výjimku (urllib.error.URLError / HTTPError)."""
    if opener is None:
        opener = urllib.request.build_opener()  # výchozí opener = to, co dělá urllib.request.urlopen
    total = 0
    for side in ("team1", "team2"):
        page = 1
        while True:
            # urlencode escapuje hodnoty: "Real Madrid" → Real+Madrid, "&" → %26
            query = urllib.parse.urlencode({"year": year, side: team, "page": page})
            url = f"{base_url}/api/football_matches?{query}"
            with opener.open(url, timeout=10) as resp:  # 4xx/5xx → HTTPError samo; `with` zavře spojení
                body: Dict[str, Any] = json.load(resp)
            for match in body["data"]:
                total += int(match[side + "goals"])  # ⚠️ góly jsou v JSONu STRING
            if page >= body["total_pages"]:  # `>=`, ne `==`: neznámý tým má total_pages 0
                break
            page += 1
    return total
