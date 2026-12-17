import sys
from typing import List, TextIO


def run(inp: TextIO, out: TextIO) -> None:
    """Přečte vstup dle zadání z inp a vypíše odpovědi na dotazy do out."""
    tokens = iter(inp.read().split())  # celý vstup naráz, token po tokenu (≈ ScanWords)
    n = int(next(tokens))
    pre = [0] * (n + 1)  # pre[i] = součet prvních i čísel → dotaz 1-based [l, r] = pre[r] - pre[l-1]
    for i in range(n):
        pre[i + 1] = pre[i] + int(next(tokens))

    q = int(next(tokens))
    answers: List[str] = []
    for _ in range(q):
        left, right = int(next(tokens)), int(next(tokens))
        answers.append(str(pre[right] - pre[left - 1]))
    out.write("\n".join(answers) + "\n")  # JEDEN zápis místo q× print


if __name__ == "__main__":
    run(sys.stdin, sys.stdout)
