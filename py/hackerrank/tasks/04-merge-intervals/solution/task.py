from typing import List


def merge_intervals(intervals: List[List[int]]) -> List[List[int]]:
    """Sloučí překrývající se nebo dotýkající se uzavřené intervaly a vrátí
    výsledek seřazený podle začátku. Vstup nemění (ani pořadí, ani vnitřní listy)."""
    merged: List[List[int]] = []
    for start, end in sorted(intervals):  # sorted() = nový list; listy se řadí lexikograficky
        if merged and start <= merged[-1][1]:  # `<=`: dotýkající se intervaly se slučují
            merged[-1][1] = max(merged[-1][1], end)  # max: vnořený interval nesmí end zmenšit
        else:
            merged.append([start, end])  # NOVÝ vnitřní list, ne ten volajícího (aliasing)
    return merged
