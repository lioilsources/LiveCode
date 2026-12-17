# DRILL 04 — service nad repozitářem + doménové chyby (async)
#
# Napiš:
#
#   @dataclass(frozen=True)
#   class User:
#       id: int
#       email: str
#       name: str
#
#   class UserNotFoundError(Exception)
#   class EmailTakenError(Exception)
#
#   class UserRepository(Protocol):
#       async def get(self, user_id: int) -> User | None: ...
#       async def get_by_email(self, email: str) -> User | None: ...
#       async def add(self, email: str, name: str) -> User: ...
#
#   class UserService:
#       def __init__(self, repo: UserRepository) -> None
#
#       async def get(self, user_id: int) -> User
#           - repozitář vrátí None → UserNotFoundError se zprávou, ve které je id ("user 42 not found")
#
#       async def register(self, email: str, name: str) -> User
#           - e-mail nejdřív normalizuj: strip() + lower()
#           - už existuje → EmailTakenError a `add` se NEVOLÁ
#           - jinak vrať, co vrátí `repo.add(normalizovaný e-mail, name)`
#
# Implementaci repozitáře nepiš, test si přinese vlastní fake. Chyby jsou doménové:
# žádná HTTPException, o status kódech service neví (na HTTP je přeloží až API vrstva).
#
# Sval: port v konstruktoru (≈ Go `NewService(repo Repo)`), `if user is None: raise ...`,
#       `await` před KAŽDÝM voláním repozitáře. Bez něj držíš korutinu, a ta nikdy není None.
#
#   uv run pytest lessons/F6-testing-data/drills/04-service-errors
