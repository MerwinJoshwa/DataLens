from __future__ import annotations

from functools import lru_cache
from pathlib import Path

from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    model_config = SettingsConfigDict(
        env_prefix="ANALYTICS_",
        env_file=".env",
        extra="ignore",
    )

    service_name: str = "datalens-analytics"
    service_version: str = "0.1.0"
    service_key: str = "dev_internal_service_key_change_me"
    storage_root: str = "./storage"
    log_level: str = "INFO"
    max_rows_preview: int = 500
    max_sales_records_return: int = 50000
    require_service_key: bool = True

    @property
    def storage_root_path(self) -> Path:
        return Path(self.storage_root).resolve()


@lru_cache(maxsize=1)
def get_settings() -> Settings:
    return Settings()
