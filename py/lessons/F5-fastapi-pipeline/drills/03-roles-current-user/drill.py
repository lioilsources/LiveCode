# DRILL 03 — get_current_user (401) + require_role (403)
#            (≈ Nest AuthGuard + RolesGuard + @CurrentUser())
#
# Uživatelé natvrdo, token → uživatel (hlavička "Authorization: Bearer t-alice"):
#
#   TOKENS = {
#       "t-alice": User(name="alice", roles=["admin"]),
#       "t-bob":   User(name="bob",   roles=["user"]),
#   }
#
# Napiš:
#
#  1. class User(BaseModel): name: str; roles: list[str]
#  2. get_current_user — přes HTTPBearer(auto_error=False):
#     chybějící hlavička, jiné schéma (Basic) nebo neznámý token → 401
#     s hlavičkou WWW-Authenticate: Bearer; jinak vrátí User
#  3. CurrentUser = Annotated[User, Depends(get_current_user)]
#  4. require_role(role) — TOVÁRNA: vrátí dependency, která si vezme CurrentUser
#     a bez dané role hodí 403
#  5. `app = FastAPI()`:
#     - GET    /me                     → celý user
#     - GET    /me/name                → {"name": ...}
#     - GET    /reports                → {"reports": []}    jen role "user"
#     - DELETE /admin/users/{user_id}  → 204                jen role "admin"
#       (dependencies=[Depends(require_role("admin"))] — návratovou hodnotu nepotřebuješ)
#
#  401 = nevím, kdo jsi. 403 = vím, kdo jsi, ale tohle nesmíš.
#  Nepřihlášený na admin routě je 401, ne 403.
#
# Sval: def require_role(role: str) -> Callable[[User], User]:
#           def checker(user: CurrentUser) -> User: ...
#           return checker
#
#   uv run pytest lessons/F5-fastapi-pipeline/drills/03-roles-current-user
