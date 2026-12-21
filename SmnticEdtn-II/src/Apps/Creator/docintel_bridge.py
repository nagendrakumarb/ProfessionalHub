"""Thin CSnakes bridge into the separately maintained docintel package."""

from __future__ import annotations

import sys
from pathlib import Path


def configure_package_root(package_root: str) -> bool:
    """Add the packaged Python Document Intelligence source to sys.path."""
    root = Path(package_root).expanduser().resolve()
    if not root.is_dir():
        raise FileNotFoundError(f"Document Intelligence package folder is missing: {root}")
    resolved = str(root)
    if resolved not in sys.path:
        sys.path.insert(0, resolved)
    return True


def get_capabilities_json() -> str:
    """Return the Python core's advertised capabilities."""
    from docintel.csnakes_adapter import get_capabilities_json as get_capabilities

    return get_capabilities()


def extract_document_json(source_path: str) -> str:
    """Call the shared Python core and return its structured JSON result."""
    from docintel.csnakes_adapter import extract_document_json as extract_document

    return extract_document(source_path)


def extract_document_json_with_progress(
    source_path: str,
    progress_path: str,
    stop_path: str,
    checkpoint_path: str,
) -> str:
    """Run extraction with local progress, safe stop and durable resume checkpoint."""
    from docintel.csnakes_adapter import (
        extract_document_json_with_progress as extract_with_progress,
    )

    return extract_with_progress(source_path, progress_path, stop_path, checkpoint_path)



def extract_questions_jsonl_with_progress(
    source_path: str,
    progress_path: str,
    stop_path: str,
    checkpoint_path: str,
) -> str:
    """Stream completed question records and progress as JSONL events."""
    from docintel.csnakes_adapter import (
        extract_questions_jsonl_with_progress as extract_questions,
    )

    return extract_questions(source_path, progress_path, stop_path, checkpoint_path)
