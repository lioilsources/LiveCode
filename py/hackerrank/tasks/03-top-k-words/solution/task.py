from collections import Counter
from typing import List


def top_k_words(text: str, k: int) -> List[str]:
    """Vrátí k nejčastějších slov textu (lowercase), seřazených podle četnosti
    sestupně a při shodě abecedně."""
    cnt = Counter(text.lower().split())  # split() bez argumentu: mezery, taby, \n, žádné prázdné tokeny
    # iterace přes Counter dává klíče; klíč řazení (-četnost, slovo) = četnost sestupně, slovo vzestupně
    return sorted(cnt, key=lambda w: (-cnt[w], w))[:k]  # [:k] s k > len nevadí, slice se ořízne sám
