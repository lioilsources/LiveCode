from typing import List


def count_pairs(arr: List[int], k: int) -> int:
    """Vrátí počet dvojic (a, b) prvků z arr, pro které a - b == k.

    Prvky arr jsou navzájem různé, k > 0.
    """
    seen = set(arr)  # `x in set` je O(1); `x in arr` (list) je O(n) → celé O(n²)
    return sum(1 for x in arr if x + k in seen)  # int nepřeteče, žádný int64 jako v Go
