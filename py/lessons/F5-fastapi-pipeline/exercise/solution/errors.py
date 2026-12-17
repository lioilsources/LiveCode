"""Doménové chyby — záměrně bez importu z FastAPI. O HTTP nevědí nic.

Tenhle soubor NEMĚŇ.
"""


class DomainError(Exception):
    """Společný předek: HTTP vrstvě stačí jeden exception handler."""

    code = "DOMAIN_ERROR"


class NotFoundError(DomainError):
    code = "NOT_FOUND"

    def __init__(self, entity: str, entity_id: str) -> None:
        super().__init__(f"{entity} {entity_id} not found")
        self.entity = entity
        self.entity_id = entity_id


class AccessDeniedError(DomainError):
    code = "FORBIDDEN"
