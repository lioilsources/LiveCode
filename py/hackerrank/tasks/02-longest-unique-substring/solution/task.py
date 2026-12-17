from typing import Dict


def longest_unique_substring(s: str) -> int:
    """Vrátí délku (ve znacích) nejdelšího podřetězce s bez opakujících se znaků."""
    last: Dict[str, int] = {}  # znak → index posledního výskytu
    best = 0
    left = 0  # levý okraj okna; jde jen doprava
    for right, ch in enumerate(s):  # str se iteruje po znacích (code pointech), ne po bajtech
        if ch in last and last[ch] >= left:  # `>= left`: výskyt před oknem nás nezajímá ("abba")
            left = last[ch] + 1
        last[ch] = right
        if right - left + 1 > best:
            best = right - left + 1
    return best
