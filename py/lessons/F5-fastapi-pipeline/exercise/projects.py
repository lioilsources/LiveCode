"""Service nad projekty — čistá doména: žádný FastAPI, žádný Pydantic.

Tenhle soubor NEMĚŇ.
"""

from dataclasses import dataclass

from errors import AccessDeniedError, NotFoundError


@dataclass(frozen=True)
class Project:
    id: str
    name: str
    owner_id: str
    deploy_token: str  # interní údaj — z API nesmí nikdy odejít


class ProjectService:
    def __init__(self) -> None:
        self._projects: dict[str, Project] = {
            "p1": Project(id="p1", name="Apollo", owner_id="u1", deploy_token="tok-apollo"),
            "p2": Project(id="p2", name="Gemini", owner_id="u2", deploy_token="tok-gemini"),
        }
        self._next_id = 3

    def list_for(self, owner_id: str) -> list[Project]:
        return [p for p in self._projects.values() if p.owner_id == owner_id]

    def get_for(self, owner_id: str, project_id: str) -> Project:
        project = self._projects.get(project_id)
        if project is None:
            raise NotFoundError("project", project_id)
        if project.owner_id != owner_id:
            raise AccessDeniedError(f"project {project_id} belongs to someone else")
        return project

    def create(self, owner_id: str, name: str) -> Project:
        project_id = f"p{self._next_id}"
        self._next_id += 1
        project = Project(id=project_id, name=name, owner_id=owner_id, deploy_token=f"tok-{project_id}")
        self._projects[project_id] = project
        return project
