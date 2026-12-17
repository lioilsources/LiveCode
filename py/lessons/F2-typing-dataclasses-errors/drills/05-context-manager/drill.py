# DRILL 05 — @contextmanager: transakce (commit při úspěchu, rollback při chybě)
#
# Napiš:
#
#   class Connection(Protocol)       — begin(), commit(), rollback(), close(); všechny -> None
#
#   @contextmanager
#   def transaction(conn: Connection) -> Iterator[Connection]
#
#  - na vstupu zavolá conn.begin()
#  - `with transaction(conn) as tx:` → tx je TEN SAMÝ conn
#  - tělo `with` doběhne       → conn.commit()
#  - tělo hodí výjimku         → conn.rollback() a výjimka letí DÁL (nespolknout)
#      platí i pro BaseException: zrušený task (CancelledError) musí taky udělat rollback
#  - conn.close() vždycky a jako poslední, i když selže commit
#
# Sval: tvar `try: yield x / except BaseException: …; raise / else: … / finally: …`
# (≈ Go `defer tx.Rollback()` + `tx.Commit()` na konci).
#
#   uv run pytest lessons/F2-typing-dataclasses-errors/drills/05-context-manager
#   uv run mypy lessons/F2-typing-dataclasses-errors/drills/05-context-manager
