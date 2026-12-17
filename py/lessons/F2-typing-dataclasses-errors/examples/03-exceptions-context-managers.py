# Výjimky: vlastní chyba s poli, `raise … from` (= Go %w), řetěz příčin,
# pořadí try / except / else / finally, co `except Exception` pustí dál,
# ExceptionGroup; context managery: třída, @contextmanager, suppress, ExitStack.
#   uv run python lessons/F2-typing-dataclasses-errors/examples/03-exceptions-context-managers.py

import asyncio
import os
import traceback
from collections.abc import Iterator
from contextlib import ExitStack, contextmanager, suppress
from types import TracebackType


# 1) Vlastní chyby: jeden kořen na aplikaci, data v atributech ---------------
class AppError(Exception):
    """Kořen doménových chyb: `except AppError` chytí všechny naše, ale žádný bug."""


class NotFoundError(AppError):
    def __init__(self, entity: str, id: str) -> None:
        super().__init__(f"{entity} {id} not found")  # bez super().__init__ je str(e) jen tuple argumentů
        self.entity = entity
        self.id = id


class StorageError(AppError):
    pass


DB = {"o1": "100"}


def load_total(order_id: str) -> int:
    try:
        raw = DB[order_id]
    except KeyError as e:
        raise NotFoundError("order", order_id) from e  # ≈ fmt.Errorf("…: %w", err)
    return int(raw)


def invoice(order_id: str) -> str:
    try:
        return f"invoice for {order_id}: {load_total(order_id)}"
    except NotFoundError as e:
        raise StorageError(f"cannot build invoice for {order_id}") from e


def find_cause[E: BaseException](e: BaseException, kind: type[E]) -> E | None:
    """≈ errors.As: projdi řetěz __cause__ a vrať první chybu daného typu."""
    cur: BaseException | None = e
    while cur is not None:
        if isinstance(cur, kind):
            return cur
        cur = cur.__cause__
    return None


print("1) raise … from")
try:
    invoice("o42")
except AppError as e:  # chytám kořen hierarchie
    print("  top:", type(e).__name__, "-", e)
    print("  __cause__:", repr(e.__cause__))
    print("  __cause__.__cause__:", repr(e.__cause__.__cause__ if e.__cause__ else None))
    nf = find_cause(e, NotFoundError)
    print("  find_cause(NotFoundError):", nf.entity if nf else None, nf.id if nf else None)
    here = os.path.dirname(os.path.abspath(__file__)) + os.sep
    print("  --- traceback, jak ho uvidíš v logu (bez absolutní cesty):")
    for line in "".join(traceback.format_exception(e)).replace(here, "").splitlines():
        print("  | " + line)

try:
    invoice("o42")
except NotFoundError:
    print("  tohle se nevypíše")
except StorageError:
    print("  🧨 `except NotFoundError` nezabral: except vidí jen vrchní typ (Go errors.As prochází řetěz)")


# 2) Bez `from`: implicitní __context__ a jiná věta v tracebacku --------------
def linking_sentence(e: BaseException) -> str:
    lines = "".join(traceback.format_exception(e)).splitlines()
    links = [ln for ln in lines if ln.startswith(("The above", "During handling"))]
    return links[0] if links else "(žádná, řetěz je skrytý)"


print("2) raise bez from")
try:
    try:
        int("abc")
    except ValueError:
        raise RuntimeError("config is broken")  # noqa: B904  # schválně bez `from`; ruff B904 to jinak nepustí
except RuntimeError as e:
    print("  __cause__:", e.__cause__, "| __context__:", repr(e.__context__))
    print("  věta v tracebacku:", linking_sentence(e))

try:
    try:
        int("abc")
    except ValueError:
        raise RuntimeError("config is broken") from None  # příčinu záměrně skryj
except RuntimeError as e:
    print("  from None → __suppress_context__:", e.__suppress_context__, "| věta:", linking_sentence(e))


# 3) Pořadí: try → except / else → finally ------------------------------------
def parse(raw: str) -> int | None:
    steps = ["try"]
    try:
        value = int(raw)
    except ValueError:
        steps.append("except")
        return None  # finally proběhne i přes return
    else:
        steps.append("else")  # jen když try nehodilo; chyby odsud už `except` výše nechytá
        return value
    finally:
        steps.append("finally")
        print(f"  parse({raw!r}):", " → ".join(steps))


print("3) try / except / else / finally")
parse("42")
parse("x")


def port(settings: dict[str, str]) -> str:
    try:
        return settings["port"]
    except KeyError:
        print("  zaloguju a pošlu dál holým `raise` (stejná výjimka, původní traceback)")
        raise


try:
    port({})
except KeyError as e:
    print("  dorazilo:", repr(e), "| str(KeyError) má uvozovky navíc:", str(e))


# 4) Co `except Exception` NEchytí -------------------------------------------
print("4) BaseException")
print("  přímí potomci:", ", ".join(sorted(c.__name__ for c in BaseException.__subclasses__())))
print("  CancelledError je Exception?", issubclass(asyncio.CancelledError, Exception))
try:
    try:
        raise asyncio.CancelledError()  # zrušení tasku (F3)
    except Exception:
        print("  tohle se nevypíše")
except BaseException as e:  # jen pro ukázku; v normálním kódu BaseException nechytej
    print("  proletělo skrz `except Exception`:", type(e).__name__)

# 5) ExceptionGroup + except* (používá TaskGroup v F3) -----------------------
print("5) ExceptionGroup")
try:
    raise ExceptionGroup("batch failed", [ValueError("bad row 3"), KeyError("id"), ValueError("bad row 7")])
except* ValueError as eg:
    print("  except* ValueError:", [str(x) for x in eg.exceptions])
except* KeyError as eg:
    print("  except* KeyError:", [repr(x) for x in eg.exceptions], "← proběhly OBĚ větve")


# 6) Context manager jako třída: __enter__ / __exit__ ------------------------
class Resource:
    def __init__(self, name: str, log: list[str]) -> None:
        self.name = name
        self.log = log

    def __enter__(self) -> "Resource":
        self.log.append(f"open {self.name}")
        return self  # tohle je hodnota za `as`

    def __exit__(
        self, exc_type: type[BaseException] | None, exc: BaseException | None, tb: TracebackType | None
    ) -> None:  # vrátit None / False = výjimka letí dál; `return True` by ji spolkl
        self.log.append(f"close {self.name}" + (f" (kvůli {exc_type.__name__})" if exc_type else ""))


print("6) with = defer")
log: list[str] = []
try:
    with Resource("db", log) as db, Resource("file", log):  # zavírá se v opačném pořadí, jako defer
        log.append(f"work with {db.name}")
        raise ValueError("boom")
except ValueError:
    log.append("caught")
print("  " + " | ".join(log))


# 7) @contextmanager: tvar try / yield / finally -----------------------------
@contextmanager
def span(name: str, out: list[str]) -> Iterator[str]:
    out.append(f"start {name}")  # ≈ __enter__
    try:
        yield name.upper()  # hodnota za `as`; tělo `with` běží TADY
    except ValueError as e:
        out.append(f"error in {name}: {e}")
        raise  # bez raise by se chyba spolkla
    else:
        out.append(f"ok {name}")
    finally:
        out.append(f"end {name}")  # ≈ __exit__, proběhne vždy


print("7) @contextmanager")
out: list[str] = []
with span("load", out) as label:
    out.append(f"body {label}")
try:
    with span("save", out):
        raise ValueError("disk full")
except ValueError:
    pass
print("  " + " | ".join(out))

# 8) suppress a ExitStack ----------------------------------------------------
print("8) suppress / ExitStack")
with suppress(FileNotFoundError):  # „když to nejde, nevadí" bez try/except/pass
    os.remove("this-file-does-not-exist.tmp")
print("  suppress: pokračuju dál")

log = []
with ExitStack() as stack:  # počet zdrojů známý až za běhu
    for name in ("a", "b", "c"):
        stack.enter_context(Resource(name, log))
    stack.callback(lambda: log.append("callback (jako defer func)"))
print("  " + " | ".join(log))

# Výstup:
# 1) raise … from
#   top: StorageError - cannot build invoice for o42
#   __cause__: NotFoundError('order o42 not found')
#   __cause__.__cause__: KeyError('o42')
#   find_cause(NotFoundError): order o42
#   --- traceback, jak ho uvidíš v logu (bez absolutní cesty):
#   | Traceback (most recent call last):
#   |   File "03-exceptions-context-managers.py", line 35, in load_total
#   |     raw = DB[order_id]
#   |           ~~^^^^^^^^^^
#   | KeyError: 'o42'
#   |
#   | The above exception was the direct cause of the following exception:
#   |
#   | Traceback (most recent call last):
#   |   File "03-exceptions-context-managers.py", line 43, in invoice
#   |     return f"invoice for {order_id}: {load_total(order_id)}"
#   |                                       ~~~~~~~~~~^^^^^^^^^^
#   |   File "03-exceptions-context-managers.py", line 37, in load_total
#   |     raise NotFoundError("order", order_id) from e  # ≈ fmt.Errorf("…: %w", err)
#   |     ^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^^
#   | NotFoundError: order o42 not found
#   |
#   | The above exception was the direct cause of the following exception:
#   |
#   | Traceback (most recent call last):
#   |   File "03-exceptions-context-managers.py", line 60, in <module>
#   |     invoice("o42")
#   |     ~~~~~~~^^^^^^^
#   |   File "03-exceptions-context-managers.py", line 45, in invoice
#   |     raise StorageError(f"cannot build invoice for {order_id}") from e
#   | StorageError: cannot build invoice for o42
#   🧨 `except NotFoundError` nezabral: except vidí jen vrchní typ (Go errors.As prochází řetěz)
# 2) raise bez from
#   __cause__: None | __context__: ValueError("invalid literal for int() with base 10: 'abc'")
#   věta v tracebacku: During handling of the above exception, another exception occurred:
#   from None → __suppress_context__: True | věta: (žádná, řetěz je skrytý)
# 3) try / except / else / finally
#   parse('42'): try → else → finally
#   parse('x'): try → except → finally
#   zaloguju a pošlu dál holým `raise` (stejná výjimka, původní traceback)
#   dorazilo: KeyError('port') | str(KeyError) má uvozovky navíc: 'port'
# 4) BaseException
#   přímí potomci: BaseExceptionGroup, CancelledError, Exception, GeneratorExit, KeyboardInterrupt, SystemExit
#   CancelledError je Exception? False
#   proletělo skrz `except Exception`: CancelledError
# 5) ExceptionGroup
#   except* ValueError: ['bad row 3', 'bad row 7']
#   except* KeyError: ["KeyError('id')"] ← proběhly OBĚ větve
# 6) with = defer
#   open db | open file | work with db | close file (kvůli ValueError) | close db (kvůli ValueError) | caught
# 7) @contextmanager
#   start load | body LOAD | ok load | end load | start save | error in save: disk full | end save
# 8) suppress / ExitStack
#   suppress: pokračuju dál
#   open a | open b | open c | callback (jako defer func) | close c | close b | close a
