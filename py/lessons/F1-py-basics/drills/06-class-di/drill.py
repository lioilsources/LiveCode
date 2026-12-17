# DRILL 06 — služba se závislostí v konstruktoru (≈ Go interface + NewService(clock))
#
# Tenhle tvar bude mít každá služba ve FastAPI: závislost přijde zvenku,
# test podstrčí fake.
#
#   class Clock(Protocol):                    # ≈ type Clock interface { Now() time.Time }
#       def now(self) -> datetime: ...
#
#   class SystemClock:                        # NEDĚDÍ z Clock, stačí stejný tvar
#       def now(self) -> datetime             → datetime.now(UTC)  (aware, ne naivní čas)
#
#   class SessionService:
#       def __init__(self, clock: Clock, ttl: timedelta) -> None
#       def start(self, user_id: str) -> datetime
#           zapamatuje si a vrátí čas vypršení = clock.now() + ttl
#       def is_active(self, user_id: str) -> bool
#           True, dokud clock.now() < čas vypršení; neznámý uživatel → False
#
#   Stav (dict user_id → čas vypršení) patří instanci: založ ho v __init__.
#
# Sval: `class X(Protocol):` + `...`, `def __init__(self, dep: Dep) -> None: self._dep = dep`,
#       `self._items: dict[str, datetime] = {}`, `d.get(key)` + `is not None`.
#
#   uv run pytest lessons/F1-py-basics/drills/06-class-di
