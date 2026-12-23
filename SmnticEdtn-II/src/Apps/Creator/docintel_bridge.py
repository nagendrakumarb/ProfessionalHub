"""Thin CSnakes bridge into the separately maintained docintel package."""

from __future__ import annotations

import importlib
import sys
from pathlib import Path

_package_root = None


def _verify_module_location(module, root):
    location = getattr(module, "__file__", None)
    if not location or not Path(location).resolve().is_relative_to(root / "docintel"):
        raise RuntimeError(
            f"Creator requires docintel from {root / 'docintel'}, "
            f"but {module.__name__} loaded from {location!r}. Restart Creator with the current build."
        )


def _verified_adapter():
    if _package_root is None:
        raise RuntimeError("Creator's packaged Python runtime has not been configured.")
    for name in ("docintel", "docintel.csnakes_adapter", "docintel.source_units"):
        if name in sys.modules:
            _verify_module_location(sys.modules[name], _package_root)
    adapter = importlib.import_module("docintel.csnakes_adapter")
    source_units = importlib.import_module("docintel.source_units")
    for module in (sys.modules["docintel"], adapter, source_units):
        _verify_module_location(module, _package_root)
        if module is not sys.modules["docintel"] and getattr(
            module, "PDF_RAW_DIAGNOSTIC_PROTOCOL", None
        ) != 1:
            raise RuntimeError(
                f"Outdated Creator Python module {module.__name__} at {module.__file__}. "
                "Install the current Creator build with its matching PythonRuntime folder."
            )
    if getattr(source_units, "PDF_SOURCE_ORDER_PROTOCOL", None) != 1:
        raise RuntimeError(
            f"Outdated Creator PDF source ordering runtime at {source_units.__file__}. "
            "Update the Python submodule and rebuild Creator."
        )
    return adapter


def configure_package_root(package_root: str) -> bool:
    """Require the packaged runtime and its raw PDF diagnostic protocol."""
    global _package_root
    root = Path(package_root).expanduser().resolve()
    if not (root / "docintel" / "__init__.py").is_file():
        raise FileNotFoundError(f"Packaged Document Intelligence is missing: {root}")
    resolved = str(root)
    sys.path[:] = [resolved, *(entry for entry in sys.path if entry != resolved)]
    _package_root = root
    _verified_adapter()
    return True


def get_capabilities_json() -> str:
    return _verified_adapter().get_capabilities_json()


def extract_document_json(source_path: str) -> str:
    return _verified_adapter().extract_document_json(source_path)


def extract_document_json_with_progress(
    source_path: str,
    progress_path: str,
    stop_path: str,
    checkpoint_path: str,
) -> str:
    return _verified_adapter().extract_document_json_with_progress(
        source_path, progress_path, stop_path, checkpoint_path
    )


def extract_questions_jsonl_with_progress(
    source_path: str,
    progress_path: str,
    stop_path: str,
    checkpoint_path: str,
) -> str:
    return _verified_adapter().extract_questions_jsonl_with_progress(
        source_path, progress_path, stop_path, checkpoint_path
    )
