from __future__ import annotations

from pathlib import Path

from fastapi import HTTPException, status

from app.core.config import Settings


def resolve_storage_path(storage_key: str, settings: Settings, must_exist: bool = True) -> Path:
    """Resolve a tenant-scoped relative storage key safely inside storage_root."""
    if not storage_key or storage_key.startswith(("/", "\\")) or ":" in storage_key:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="Invalid storage key format.",
        )

    root = settings.storage_root_path
    root.mkdir(parents=True, exist_ok=True)
    candidate = (root / storage_key).resolve()

    try:
        candidate.relative_to(root)
    except ValueError as exc:
        raise HTTPException(
            status_code=status.HTTP_400_BAD_REQUEST,
            detail="Storage key escapes configured storage root.",
        ) from exc

    if must_exist and not candidate.is_file():
        raise HTTPException(
            status_code=status.HTTP_404_NOT_FOUND,
            detail=f"Dataset artifact not found for key '{storage_key}'.",
        )

    return candidate
