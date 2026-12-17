"""Pytest glue for the whole track. You do not need to read this to do the drills.

Every drill / exercise / task directory is a self-contained mini-project: the
test sits next to the code and imports it the way you would in an interview
(`from drill import sleep`, `from main import app`). Dozens of directories
therefore contain a module called `drill` or `main`. Python caches imports by
name in `sys.modules`, so without help the second directory would get the
first directory's module.

This file isolates the directories from each other:

* before a test file is imported, and again before each test runs, only the
  modules of that test's own directory are visible (`_activate`);
* `solution/` directories are skipped unless you point pytest at one, or pass
  `--solutions` to run only the reference solutions.
"""

from __future__ import annotations

import os
import sys
from collections.abc import Generator
from pathlib import Path
from types import ModuleType

import pytest

ROOT = Path(__file__).resolve().parent
_ROOT_PREFIX = str(ROOT) + os.sep
_VENV_PREFIX = str(ROOT / ".venv") + os.sep
_SELF = str(ROOT / "conftest.py")

# directory -> modules imported from it (kept so a test sees the same module
# objects at run time as it did at import time)
_snapshots: dict[Path, dict[str, ModuleType]] = {}


def pytest_addoption(parser: pytest.Parser) -> None:
    parser.addoption(
        "--solutions",
        action="store_true",
        default=False,
        help="run only the tests inside solution/ directories (reference solutions)",
    )


def _is_local(path: str | None) -> bool:
    return bool(
        path
        and path.startswith(_ROOT_PREFIX)
        and not path.startswith(_VENV_PREFIX)
        and path != _SELF
    )


def _local_modules() -> dict[str, ModuleType]:
    return {
        name: mod
        for name, mod in list(sys.modules.items())
        if _is_local(getattr(mod, "__file__", None))
    }


def _activate(directory: Path) -> None:
    """Make `directory` the only mini-project that imports can see."""
    keep = _snapshots.get(directory, {})
    for name, mod in _local_modules().items():
        if keep.get(name) is not mod:
            del sys.modules[name]
    sys.modules.update(keep)
    sys.path[:] = [p for p in sys.path if not _is_local(p + os.sep)]
    sys.path.insert(0, str(directory))


@pytest.hookimpl(wrapper=True)
def pytest_make_collect_report(
    collector: pytest.Collector,
) -> Generator[None, pytest.CollectReport, pytest.CollectReport]:
    if not isinstance(collector, pytest.Module):
        return (yield)
    directory = collector.path.parent
    _activate(directory)
    try:
        return (yield)
    finally:
        _snapshots[directory] = _local_modules()


@pytest.hookimpl(tryfirst=True)
def pytest_runtest_setup(item: pytest.Item) -> None:
    _activate(item.path.parent)


def _explicitly_requested(directory: Path, config: pytest.Config) -> bool:
    for arg in config.args:
        target = Path(arg.split("::")[0]).resolve()
        if target == directory or directory in target.parents:
            return True
    return False


def pytest_ignore_collect(collection_path: Path, config: pytest.Config) -> bool | None:
    in_solution = "solution" in collection_path.parts[len(ROOT.parts) :]
    if config.getoption("solutions"):
        # keep walking directories, but only collect files that live in solution/
        return True if collection_path.is_file() and not in_solution else None
    if collection_path.name == "solution" and collection_path.is_dir():
        return None if _explicitly_requested(collection_path, config) else True
    return None
