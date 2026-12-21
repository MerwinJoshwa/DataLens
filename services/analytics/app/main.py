from __future__ import annotations

import io
import logging
from contextlib import asynccontextmanager

from fastapi import Depends, FastAPI, HTTPException, Request, status
from fastapi.responses import JSONResponse, StreamingResponse

from app.core.config import Settings, get_settings
from app.core.logging import configure_logging
from app.core.security import verify_service_key
from app.schemas.contracts import (
    AnomalyDetectRequest,
    AnomalyDetectResponse,
    ExploreRequest,
    ExploreResponse,
    ExportFilteredRequest,
    ForecastRequest,
    ForecastResponse,
    ProfileRequest,
    ProfileResponse,
    ReportRenderRequest,
    ReportRenderResponse,
)
from app.services.anomalies import detect_anomalies
from app.services.explorer import apply_filters_and_search, explore_dataset
from app.services.forecasting import run_forecast
from app.services.profiling import load_dataframe, profile_and_normalize
from app.services.reporting import render_report
from app.services.storage import resolve_storage_path

logger = logging.getLogger(__name__)


@asynccontextmanager
async def lifespan(_: FastAPI):
    settings = get_settings()
    configure_logging(settings.log_level)
    settings.storage_root_path.mkdir(parents=True, exist_ok=True)
    logger.info("DataLens analytics service started (storage=%s)", settings.storage_root_path)
    yield


app = FastAPI(
    title="DataLens Analytics Service",
    version="0.1.0",
    description="Internal stateless FastAPI microservice for data profiling, exploration, forecasting, anomaly detection, and report rendering.",
    lifespan=lifespan,
)


@app.exception_handler(Exception)
async def unhandled_exception_handler(request: Request, exc: Exception) -> JSONResponse:
    if isinstance(exc, HTTPException):
        return JSONResponse(status_code=exc.status_code, content={"detail": exc.detail})
    logger.exception("Unhandled exception on %s %s", request.method, request.url.path)
    return JSONResponse(
        status_code=status.HTTP_500_INTERNAL_SERVER_ERROR,
        content={"detail": "An unexpected analytics processing error occurred."},
    )


@app.get("/health")
async def health(settings: Settings = Depends(get_settings)) -> dict[str, str]:
    return {
        "status": "ok",
        "service": settings.service_name,
        "version": settings.service_version,
    }


@app.post(
    "/internal/v1/datasets/profile",
    response_model=ProfileResponse,
    dependencies=[Depends(verify_service_key)],
)
async def profile_dataset_endpoint(
    payload: ProfileRequest,
    settings: Settings = Depends(get_settings),
) -> ProfileResponse:
    raw_path = resolve_storage_path(payload.storage_key, settings, must_exist=True)
    norm_path = resolve_storage_path(payload.normalized_storage_key, settings, must_exist=False)
    return profile_and_normalize(
        raw_path=raw_path,
        normalized_path=norm_path,
        request=payload,
        max_sales_rows=settings.max_sales_records_return,
    )


@app.post(
    "/internal/v1/datasets/explore",
    response_model=ExploreResponse,
    dependencies=[Depends(verify_service_key)],
)
async def explore_dataset_endpoint(
    payload: ExploreRequest,
    settings: Settings = Depends(get_settings),
) -> ExploreResponse:
    path = resolve_storage_path(payload.storage_key, settings, must_exist=True)
    return explore_dataset(path, payload)


@app.post(
    "/internal/v1/datasets/export-csv",
    dependencies=[Depends(verify_service_key)],
)
async def export_filtered_csv_endpoint(
    payload: ExportFilteredRequest,
    settings: Settings = Depends(get_settings),
) -> StreamingResponse:
    path = resolve_storage_path(payload.storage_key, settings, must_exist=True)
    df = load_dataframe(path)
    filtered = apply_filters_and_search(
        df,
        search=payload.search,
        filters=payload.filters,
        sort_by=payload.sort_by,
        sort_dir=payload.sort_dir,
    )
    buffer = io.StringIO()
    filtered.to_csv(buffer, index=False)
    buffer.seek(0)
    return StreamingResponse(
        iter([buffer.getvalue()]),
        media_type="text/csv",
        headers={"Content-Disposition": 'attachment; filename="filtered_dataset.csv"'},
    )


@app.post(
    "/internal/v1/forecasts/run",
    response_model=ForecastResponse,
    dependencies=[Depends(verify_service_key)],
)
async def run_forecast_endpoint(
    payload: ForecastRequest,
    settings: Settings = Depends(get_settings),
) -> ForecastResponse:
    path = resolve_storage_path(payload.storage_key, settings, must_exist=True)
    return run_forecast(path, payload)


@app.post(
    "/internal/v1/anomalies/detect",
    response_model=AnomalyDetectResponse,
    dependencies=[Depends(verify_service_key)],
)
async def detect_anomalies_endpoint(
    payload: AnomalyDetectRequest,
    settings: Settings = Depends(get_settings),
) -> AnomalyDetectResponse:
    path = resolve_storage_path(payload.storage_key, settings, must_exist=True)
    return detect_anomalies(path, payload)


@app.post(
    "/internal/v1/reports/render",
    response_model=ReportRenderResponse,
    dependencies=[Depends(verify_service_key)],
)
async def render_report_endpoint(
    payload: ReportRenderRequest,
    settings: Settings = Depends(get_settings),
) -> ReportRenderResponse:
    output_path = resolve_storage_path(payload.output_storage_key, settings, must_exist=False)
    return render_report(output_path, payload)
