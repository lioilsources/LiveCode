"""HTTP vrstva: obálka, request id, mapování chyb, routy a jejich zapojení.

Všechno označené TODO píšeš ty. `errors.py` a `projects.py` jsou hotové a nemění se,
v `auth.py` chybí `get_current_user`.
"""

from fastapi import FastAPI

from projects import ProjectService

# TODO 1 — tvar odpovědí
#   class Envelope[T](BaseModel): data: T
#   class ProjectOut(BaseModel): id, name, owner_id       (BEZ deploy_token)
#   class ProjectCreate(BaseModel): name — aspoň 1 znak
#
# TODO 2 — dependency, která handleru podá ProjectService z app.state.projects
#
# TODO 3 — routy; veřejný router a router chráněný JEDNOU dependency get_current_user
#   GET  /health                 → {"status": "ok"}              veřejné, bez obálky
#   GET  /me                     → {"data": User}
#   GET  /projects               → {"data": [ProjectOut, ...]}   jen projekty přihlášeného
#   GET  /projects/{project_id}  → {"data": ProjectOut}
#   POST /projects               → 201 {"data": ProjectOut}      owner = přihlášený
#
# TODO 4 — v create_app():
#   - middleware request id: X-Request-ID převezmi nebo vygeneruj, ulož do
#     request.state.request_id a vrať v hlavičce odpovědi
#   - exception handler na DomainError:
#       NotFoundError → 404, AccessDeniedError → 403,
#       tělo {"error": {"code": ..., "message": ..., "request_id": ...}}
#   - exception handler na RequestValidationError → 422 ve stejném tvaru, code "VALIDATION",
#     message "<kde>: <co>" (první položka z exc.errors())
#   - zapoj oba routery


def create_app() -> FastAPI:
    app = FastAPI()
    app.state.projects = ProjectService()  # stav patří appce → čerstvá app = čerstvý stav
    # TODO 4
    return app
