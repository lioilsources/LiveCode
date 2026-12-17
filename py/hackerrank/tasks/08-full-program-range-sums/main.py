import sys
from typing import TextIO

# Na HackerRanku bys psal rovnou sys.stdin / sys.stdout. Tady je logika v run(),
# aby ji test mohl nakrmit přes io.StringIO.


def run(inp: TextIO, out: TextIO) -> None:
    """Přečte vstup dle zadání z inp a vypíše odpovědi na dotazy do out."""
    raise NotImplementedError("TODO")


if __name__ == "__main__":
    run(sys.stdin, sys.stdout)
