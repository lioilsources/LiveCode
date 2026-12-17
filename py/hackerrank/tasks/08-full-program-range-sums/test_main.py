import io
import time

from main import run


def test_sample() -> None:
    out = io.StringIO()

    run(io.StringIO("5\n1 2 3 4 5\n3\n1 5\n2 3\n4 4\n"), out)

    assert out.getvalue().splitlines() == ["15", "5", "4"]


def test_windows_line_endings_and_negatives() -> None:
    out = io.StringIO()

    run(io.StringIO("3\r\n-5 10 -5\r\n2\r\n1 3\r\n1 1\r\n"), out)

    assert out.getvalue().splitlines() == ["0", "-5"]


class CountingOut(io.StringIO):
    """Počítá volání write: `print` v cyklu jich udělá 2 na řádek, jeden join jediné."""

    def __init__(self) -> None:
        super().__init__()
        self.calls = 0

    def write(self, s: str) -> int:
        self.calls += 1
        return super().write(s)


def test_large_input_is_fast_and_written_at_once() -> None:
    n = queries = 80_000
    lines = [str(n), " ".join(["1000000000"] * n), str(queries)]
    want = []
    for i in range(queries):
        left, right = i % 1000 + 1, n - i % 777
        lines.append(f"{left} {right}")
        want.append(str((right - left + 1) * 1_000_000_000))  # až 8·10^13, v Go by int32 přetekl
    out = CountingOut()

    start = time.perf_counter()
    run(io.StringIO("\n".join(lines) + "\n"), out)
    elapsed = time.perf_counter() - start

    assert out.getvalue().splitlines() == want
    assert elapsed < 2.0, f"8·10^4 čísel + 8·10^4 dotazů trvalo {elapsed:.1f} s — sčítáš každý dotaz znovu?"
    assert out.calls <= queries // 100, (
        f"výstup zapsán {out.calls} voláními write — posbírej řádky do listu a zapiš je "
        'jedním `out.write("\\n".join(...) + "\\n")`'
    )
