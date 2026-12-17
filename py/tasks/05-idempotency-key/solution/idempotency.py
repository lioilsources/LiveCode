"""Úložiště idempotency klíčů a otisk těla requestu.

Hotové, neměň.
"""

import hashlib
from dataclasses import dataclass
from typing import Any

from pydantic import BaseModel


@dataclass(frozen=True)
class InProgress:
    """První request s tímhle klíčem ještě běží."""

    fingerprint: str


@dataclass(frozen=True)
class Done:
    """První request doběhl úspěšně. Tohle se bude přehrávat."""

    fingerprint: str
    status_code: int
    body: dict[str, Any]  # JSON odpovědi, např. `payment.model_dump(mode="json")`


type Entry = InProgress | Done


class IdempotencyStore:
    """In-memory úložiště, jedna instance na aplikaci.

    Produkce: Redis nebo tabulka s UNIQUE(key) a TTL (typicky 24 h). Zápis
    `InProgress` tam musí být atomický: `SET key … NX PX` / `INSERT … ON CONFLICT DO NOTHING`.
    """

    def __init__(self) -> None:
        self._entries: dict[str, Entry] = {}

    def get(self, key: str) -> Entry | None:
        return self._entries.get(key)

    def set(self, key: str, entry: Entry) -> None:
        self._entries[key] = entry

    def delete(self, key: str) -> None:
        self._entries.pop(key, None)


def fingerprint(body: BaseModel) -> str:
    """Otisk validovaného těla.

    Pořadí klíčů v příchozím JSONu roli nehraje: model se serializuje vždy
    v pořadí svých polí. Hash místo celého těla = pevná délka a žádná citlivá
    data v úložišti.
    """
    return hashlib.sha256(body.model_dump_json().encode()).hexdigest()
