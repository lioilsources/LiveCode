# EXAMPLE 04 — repository nad sqlite3: port jako Protocol, dvě implementace, transakce s rollbackem
#
#   uv run python lessons/F6-testing-data/examples/04-sqlite-repository.py
#
# Skript, ne test. `sqlite3` je ve stdlib a databáze ":memory:" žije jen po dobu spojení, takže
# stejný kód poslouží i jako rychlý integrační test repozitáře proti skutečnému SQL.
# Se SQLAlchemy vypadá repozitář stejně, jen místo `conn.execute(sql)` píšeš `session.scalars(select(...))`.

import sqlite3
from dataclasses import dataclass
from typing import Literal, Protocol

SCHEMA = """
CREATE TABLE users (
    id    INTEGER PRIMARY KEY,
    email TEXT NOT NULL UNIQUE,   -- unikátnost hlídá databáze, ne kód
    name  TEXT NOT NULL
);
"""


@dataclass(frozen=True)
class User:
    id: int
    email: str
    name: str


class DuplicateEmailError(Exception):
    pass


type SortKey = Literal["id", "name", "-name"]

# Whitelist. Jméno sloupce nejde předat jako parametr `?`, musí do textu SQL, takže ho klient
# nikdy nesmí poslat přímo. `id` na konci je tie-breaker: bez něj není pořadí shodných jmen stabilní.
ORDER_BY: dict[SortKey, str] = {
    "id": "id ASC",
    "name": "name ASC, id ASC",
    "-name": "name DESC, id ASC",
}


class UserRepository(Protocol):  # port: tohle zná service
    def add(self, email: str, name: str) -> User: ...
    def get_by_email(self, email: str) -> User | None: ...
    def find_page(self, *, sort: SortKey, offset: int, limit: int) -> tuple[list[User], int]: ...
    def find_after(self, *, after_id: int, limit: int) -> list[User]: ...


class SqliteUserRepository:
    """Produkční tvar: jen SQL a mapování řádek → User. NIKDY necommituje, to je věc volajícího."""

    def __init__(self, conn: sqlite3.Connection) -> None:
        self._conn = conn

    def add(self, email: str, name: str) -> User:
        try:
            cur = self._conn.execute("INSERT INTO users (email, name) VALUES (?, ?)", (email, name))
        except sqlite3.IntegrityError as exc:
            raise DuplicateEmailError(email) from exc  # chyba úložiště → doménová chyba
        assert cur.lastrowid is not None
        return User(id=cur.lastrowid, email=email, name=name)

    def get_by_email(self, email: str) -> User | None:
        row = self._conn.execute("SELECT id, email, name FROM users WHERE email = ?", (email,)).fetchone()
        return None if row is None else User(**row)

    def find_page(self, *, sort: SortKey, offset: int, limit: int) -> tuple[list[User], int]:
        rows = self._conn.execute(
            f"SELECT id, email, name FROM users ORDER BY {ORDER_BY[sort]} LIMIT ? OFFSET ?",  # jen z whitelistu
            (limit, offset),
        ).fetchall()
        total: int = self._conn.execute("SELECT COUNT(*) FROM users").fetchone()[0]
        return [User(**row) for row in rows], total

    def find_after(self, *, after_id: int, limit: int) -> list[User]:
        rows = self._conn.execute(
            "SELECT id, email, name FROM users WHERE id > ? ORDER BY id LIMIT ?", (after_id, limit)
        ).fetchall()
        return [User(**row) for row in rows]


class InMemoryUserRepository:
    """Testovací tvar téhož portu: slovník. Service ani její testy rozdíl nepoznají."""

    def __init__(self) -> None:
        self._rows: dict[int, User] = {}

    def add(self, email: str, name: str) -> User:
        if self.get_by_email(email) is not None:
            raise DuplicateEmailError(email)
        user = User(id=len(self._rows) + 1, email=email, name=name)
        self._rows[user.id] = user
        return user

    def get_by_email(self, email: str) -> User | None:
        return next((u for u in self._rows.values() if u.email == email), None)

    def find_page(self, *, sort: SortKey, offset: int, limit: int) -> tuple[list[User], int]:
        rows = sorted(self._rows.values(), key=lambda u: u.id)
        if sort != "id":  # sort je stabilní i s reverse=True → shodná jména zůstanou podle id
            rows.sort(key=lambda u: u.name, reverse=sort == "-name")
        return rows[offset : offset + limit], len(rows)

    def find_after(self, *, after_id: int, limit: int) -> list[User]:
        return [u for u in sorted(self._rows.values(), key=lambda u: u.id) if u.id > after_id][:limit]


def scenario(repo: UserRepository) -> list[str]:
    """Scénář psaný proti PORTU. Pustíš ho na každou implementaci a čekáš stejný výsledek (contract test)."""
    out: list[str] = []
    for email, name in [("zed@x.cz", "Zed"), ("amy@x.cz", "Amy"), ("amy2@x.cz", "Amy")]:
        repo.add(email, name)
    try:
        repo.add("zed@x.cz", "Zed again")
    except DuplicateEmailError as exc:
        out.append(f"duplicate: {exc}")
    for sort in ORDER_BY:
        items, total = repo.find_page(sort=sort, offset=0, limit=2)
        out.append(f"{sort}: {[f'{u.name}#{u.id}' for u in items]} of {total}")
    out.append(f"after 1: {[u.id for u in repo.find_after(after_id=1, limit=5)]}")
    return out


def open_db() -> sqlite3.Connection:
    conn = sqlite3.connect(":memory:")  # jedno spojení = jedna čerstvá databáze v paměti
    conn.row_factory = sqlite3.Row  # řádek se chová jako mapping → User(**row)
    conn.executescript(SCHEMA)
    return conn


def main() -> None:
    conn = open_db()
    repo: UserRepository = SqliteUserRepository(conn)  # tady mypy ověří, že třída port splňuje

    print("== 1) transakce: `with conn:` commitne, když blok doběhne ==")
    people = [("eva@x.cz", "Eva"), ("adam@x.cz", "Adam"), ("dana@x.cz", "Dana"), ("bob@x.cz", "Bob")]
    with conn:
        for email, name in people + [("adam2@x.cz", "Adam")]:
            repo.add(email, name)
    print("  uloženo:", repo.find_page(sort="id", offset=0, limit=10)[1])

    print("== 2) rollback: druhý insert spadne a první zmizí s ním ==")
    try:
        with conn:  # výjimka uvnitř → ROLLBACK celého bloku (unit of work)
            repo.add("frank@x.cz", "Frank")
            print("  uvnitř transakce:", repo.get_by_email("frank@x.cz"))
            repo.add("eva@x.cz", "Eva podruhé")
    except DuplicateEmailError as exc:
        print(f"  DuplicateEmailError: {exc}  ← příčina: {exc.__cause__}")
    print("  po rollbacku:", repo.get_by_email("frank@x.cz"))

    print("== 3) offset stránkování: LIMIT/OFFSET + COUNT(*), řazení z whitelistu ==")
    pages: list[tuple[SortKey, int]] = [("name", 1), ("name", 2), ("name", 3), ("-name", 1)]
    for sort, page in pages:
        items, total = repo.find_page(sort=sort, offset=(page - 1) * 2, limit=2)
        print(f"  sort={sort} page={page}: {[f'{u.name}#{u.id}' for u in items]} total={total}")

    print("== 4) past: `ORDER BY ?` je hodnota, ne sloupec ==")
    rows = conn.execute("SELECT name FROM users ORDER BY ? LIMIT 3", ("name",)).fetchall()
    print("  ORDER BY ? →", [row["name"] for row in rows], "(řadí podle konstanty 'name', tedy nijak)")

    print("== 5) cursor stránkování: WHERE id > ? ORDER BY id LIMIT ? ==")
    cursor = 0
    while batch := repo.find_after(after_id=cursor, limit=2):
        print(f"  after={cursor}: {[u.id for u in batch]}")
        cursor = batch[-1].id

    print("== 6) hodnoty vždy přes `?`: injection je jen divný e-mail ==")
    print("  ", repo.get_by_email("' OR 1=1 --"))
    conn.close()

    print("== 7) stejný scénář proti oběma implementacím portu ==")
    sql_conn = open_db()
    from_sql, from_memory = scenario(SqliteUserRepository(sql_conn)), scenario(InMemoryUserRepository())
    sql_conn.close()
    for line in from_sql:
        print("  ", line)
    print("  in-memory dává totéž:", from_memory == from_sql)


if __name__ == "__main__":
    main()

# Výstup:
#
#   == 1) transakce: `with conn:` commitne, když blok doběhne ==
#     uloženo: 5
#   == 2) rollback: druhý insert spadne a první zmizí s ním ==
#     uvnitř transakce: User(id=6, email='frank@x.cz', name='Frank')
#     DuplicateEmailError: eva@x.cz  ← příčina: UNIQUE constraint failed: users.email
#     po rollbacku: None
#   == 3) offset stránkování: LIMIT/OFFSET + COUNT(*), řazení z whitelistu ==
#     sort=name page=1: ['Adam#2', 'Adam#5'] total=5
#     sort=name page=2: ['Bob#4', 'Dana#3'] total=5
#     sort=name page=3: ['Eva#1'] total=5
#     sort=-name page=1: ['Eva#1', 'Dana#3'] total=5
#   == 4) past: `ORDER BY ?` je hodnota, ne sloupec ==
#     ORDER BY ? → ['Eva', 'Adam', 'Dana'] (řadí podle konstanty 'name', tedy nijak)
#   == 5) cursor stránkování: WHERE id > ? ORDER BY id LIMIT ? ==
#     after=0: [1, 2]
#     after=2: [3, 4]
#     after=4: [5]
#   == 6) hodnoty vždy přes `?`: injection je jen divný e-mail ==
#      None
#   == 7) stejný scénář proti oběma implementacím portu ==
#      duplicate: zed@x.cz
#      id: ['Zed#1', 'Amy#2'] of 3
#      name: ['Amy#2', 'Amy#3'] of 3
#      -name: ['Zed#1', 'Amy#2'] of 3
#      after 1: [2, 3]
#     in-memory dává totéž: True
