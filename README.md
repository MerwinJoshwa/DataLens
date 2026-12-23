<div align="center">

# DataLens

**Business Intelligence & Predictive Analytics SaaS Platform**

*Turn raw business data into decisions before problems happen.*

![.NET 8](https://img.shields.io/badge/.NET-8.0-512BD4?logo=dotnet&logoColor=white)
![Python](https://img.shields.io/badge/Python-3.11%2B-3776AB?logo=python&logoColor=white)
![FastAPI](https://img.shields.io/badge/FastAPI-0.115%2B-009688?logo=fastapi&logoColor=white)
![React](https://img.shields.io/badge/React-18-61DAFB?logo=react&logoColor=black)
![TypeScript](https://img.shields.io/badge/TypeScript-5.6-3178C6?logo=typescript&logoColor=white)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-16-4169E1?logo=postgresql&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-Compose-2496ED?logo=docker&logoColor=white)
![Tests](https://img.shields.io/badge/Tests-23%20passing-2ea44f)

[Features](#key-features) • [Architecture](#architecture) • [Quick Start](#quick-start) • [API](#api-overview) • [ML Pipeline](#ml-pipeline--evaluation) • [BI Exports](#sample-dataset--bi-exports) • [Testing](#testing--ci) • [Docs](#documentation)

</div>

---

## Overview

DataLens is a multi-tenant B2B SaaS platform that unifies **dataset ingestion**, **data quality profiling**, **interactive analytics**, **leakage-free demand forecasting**, **anomaly detection**, and **Power BI / Tableau star-schema exports** behind a clean enterprise architecture.

Business state, authentication, RBAC, and orchestration live in a **C# / ASP.NET Core 8** backend, while statistical profiling, machine learning, and report rendering run inside an isolated, stateless **Python FastAPI** microservice—paired with a **React 18 + TypeScript + Recharts** web workspace.

---

## Key Features

### Multi-Tenant SaaS & Governance
- **Organization & workspace isolation** with defense-in-depth enforcement across JWT claims, middleware, EF Core Global Query Filters, and prefixed object storage keys.
- **Role-Based Access Control (RBAC)** across 4 roles: `Owner`, `Admin`, `Analyst`, and `Viewer`.
- **Secure session lifecycle** with short-lived access JWTs, refresh token rotation (SHA-256 hashed + HttpOnly `dl_refresh` cookie), and multi-organization switching.
- **Audit logging & team management** including member invitations, role updates, removal, and retention controls.

### Data Ingestion, Quality & Exploration
- **Async CSV / Excel ingestion** (`202 Accepted` + durable `data_jobs` ledger) processed by `DataLens.Worker`.
- **Automated profiling & quality scoring** covering schema detection, duplicates, missing values, and normalized storage output.
- **Interactive Data Explorer** with server-side search, column filtering, sorting, summary statistics, pagination, and filtered CSV streaming exports.

### Predictive ML & Anomaly Detection
- **Causal, leakage-free forecasting** comparing `Baseline` (seasonal-naive), `RandomForest`, and `GradientBoosting` on identical chronological holdout splits.
- **Multi-metric evaluation** reporting `MAE`, `RMSE`, `SMAPE`, and `MAPE` (explicitly tracking excluded zero-actual observations).
- **Anomaly detection** combining multivariate `IsolationForest` with a trailing 14-period robust MAD Z-score baseline and rule-based operational recommendations.
- **On-demand reporting** rendering downloadable PDF (`fpdf2`) and CSV reports asynchronously.

### BI Deliverables
- **Star-schema export pipeline** (`bi/export_bi_tables.py`) producing `fact_sales.csv`, `dim_date.csv`, `dim_store.csv`, and `dim_product.csv`.
- **Power BI** DAX measures library and recommended 4-page dashboard specification.
- **Tableau Public** relationship guide, calculated fields, and 3-dashboard layout blueprint.

---

## Architecture

```mermaid
flowchart LR
    Web["React 18 + TypeScript + Tailwind<br/>(apps/web :5173)"] -->|JWT REST| Api["ASP.NET Core 8 Web API<br/>(DataLens.Api :5000)"]
    Api --> App["DataLens.Application"]
    App --> Dom["DataLens.Domain"]
    Infra["DataLens.Infrastructure"] --> App
    Worker["DataLens.Worker<br/>(Background Job Runner)"] --> App
    Worker --> Infra
    Infra --> Db[("PostgreSQL 16<br/>(SQLite Dev Fallback)")]
    Infra --> Redis[("Redis 7<br/>(Docker Stack)")]
    Infra --> Store["Tenant-Isolated Storage<br/>{orgId}/{datasetId}/..."]
    Api -->|X-Service-Key HTTP| Py["FastAPI Analytics & ML<br/>(services/analytics :8000)"]
    Worker -->|X-Service-Key HTTP| Py
    Py --> Store
    BI["Power BI / Tableau<br/>(bi/)"] --> Prepared["Star-Schema CSVs<br/>(bi/prepared/)"]
```

### Clean Architecture Layers

| Component | Path | Responsibility |
| :--- | :--- | :--- |
| **Domain** | `backend/src/DataLens.Domain` | Entities, enums, `ITenantOwnedEntity`, domain exceptions (zero framework dependencies) |
| **Application** | `backend/src/DataLens.Application` | DTOs, service interfaces, FluentValidation rules, business services, `TenantGuard`, `JobProcessor` |
| **Infrastructure** | `backend/src/DataLens.Infrastructure` | `DataLensDbContext` (PostgreSQL / SQLite), BCrypt hashing, JWT & rotated refresh tokens, local storage, typed analytics `HttpClient` |
| **API** | `backend/src/DataLens.Api` | Thin REST controllers, RFC 7807 `ProblemDetails` middleware, `TenantResolutionMiddleware`, Serilog, Swagger/OpenAPI, health probes |
| **Worker** | `backend/src/DataLens.Worker` | Polling `BackgroundService` processing queued ingestion, ML, anomaly, and report jobs from `data_jobs` |
| **Analytics & ML** | `services/analytics` | Stateless FastAPI microservice for profiling, exploration, forecasting, anomaly detection, and PDF/CSV rendering |
| **Frontend** | `apps/web` | Marketing site, auth flows, multi-page analytics workspace, Recharts visualizations, Vitest tests |

---

## Tech Stack

| Layer | Technologies |
| :--- | :--- |
| **Backend API & Worker** | C#, .NET 8, ASP.NET Core 8, Entity Framework Core, FluentValidation, Serilog, Swagger/OpenAPI |
| **Analytics & ML** | Python 3.11+, FastAPI, Uvicorn, Pydantic v2, Pandas, NumPy, scikit-learn, SciPy, `openpyxl`, `fpdf2` |
| **Frontend** | React 18, TypeScript, Vite 5, Tailwind CSS, React Router v6, Recharts, Lucide Icons |
| **Data & Infra** | PostgreSQL 16 (production / Docker), SQLite (local dev), Redis 7 (Docker), Docker Compose, Nginx |
| **Testing & CI** | `pytest`, `xUnit`, `Vitest` + React Testing Library, GitHub Actions |
| **BI Ecosystem** | Microsoft Power BI (DAX), Tableau Public, Python star-schema exporter |

---

## Repository Structure

```text
DataLens/
├── apps/web/                     # React 18 + TypeScript + Tailwind frontend & Vitest tests
├── backend/
│   ├── DataLens.sln
│   ├── src/
│   │   ├── DataLens.Domain/      # Entities, enums, domain exceptions
│   │   ├── DataLens.Application/ # DTOs, interfaces, validators, workflows
│   │   ├── DataLens.Infrastructure/ # EF Core, auth crypto, storage, HTTP client
│   │   ├── DataLens.Api/         # ASP.NET Core 8 Web API & Swagger
│   │   └── DataLens.Worker/      # Background job processor
│   └── tests/DataLens.Tests/     # xUnit service tests
├── services/analytics/
│   ├── app/                      # FastAPI app, schemas, core security/config, ML services
│   └── tests/                    # pytest suite
├── bi/
│   ├── export_bi_tables.py       # Star-schema CSV export script
│   ├── powerbi/                  # DAX measures & Power BI guide
│   └── tableau/                  # Calculated fields & Tableau Public guide
├── data/sample/                  # Synthetic retail dataset generator & demo CSV
├── docs/                         # Architecture, DB, API, ML, deployment & setup guides
├── .github/workflows/ci.yml      # Multi-stack CI pipeline (Python, .NET, Web)
├── docker-compose.yml            # Full 6-service containerized stack
└── start.ps1                     # One-command local Windows launcher
```

---

## Quick Start

### Option 1 — Docker Compose (Recommended Full Stack)

```powershell
cp .env.example .env
# Edit .env and replace all CHANGE_ME secrets before starting
docker compose up --build
```

Docker Compose launches **PostgreSQL 16**, **Redis 7**, **Python Analytics**, **C# API**, **C# Worker**, and **Nginx + React Web** with healthchecks and shared volume storage.

### Option 2 — Local One-Command Launcher (Windows)

```powershell
cd D:\DataLens
.\start.ps1
```

Starts all 4 local services using SQLite and `D:\datalens-cache`, checks health endpoints, prints log paths on failure, and cleanly stops all services when you press **Enter**.

> See [docs/local-setup.md](docs/local-setup.md) for manual 4-terminal setup and `D:\` drive cache configuration.

### Service Endpoints

| Service | URL |
| :--- | :--- |
| **Web UI** | `http://localhost:5173` |
| **API Swagger UI** | `http://localhost:5000/swagger` |
| **API Liveness Probe** | `http://localhost:5000/health/live` |
| **API Readiness Probe** | `http://localhost:5000/health/ready` |
| **Analytics Service Health** | `http://localhost:8000/health` |

> **Tip:** Register an organization in the UI, then upload [`data/sample/retail_sales_demo.csv`](data/sample/retail_sales_demo.csv) to explore dashboards, forecasting, and anomaly detection immediately.

---

## API Overview

Standard responses use a uniform envelope (`{ "data": ..., "meta": null, "error": null }`), and errors follow RFC 7807 `application/problem+json` with `traceId`.

| Group | Base Path | Key Capabilities |
| :--- | :--- | :--- |
| **Auth** | `/api/auth` | Register, login, refresh rotation, logout, `/me`, org switching |
| **Organization** | `/api/organization` | Settings, workspaces, members, invitations, RBAC role management, audit logs |
| **Datasets & Jobs** | `/api/datasets`, `/api/jobs` | Multipart upload (`202`), listing, quality report, filtered preview/export, job polling |
| **Analytics** | `/api/analytics` | Overview KPIs, sales series (`daily`/`weekly`/`monthly`), products, trends |
| **Forecasting** | `/api/forecasts` | Queue async forecast runs (`202`), list and inspect metrics & predictions |
| **Anomalies** | `/api/anomalies` | Trigger detection (`202`), filter by severity/status, triage workflow |
| **Reports** | `/api/reports` | Generate PDF/CSV reports (`202`), list and download artifacts |
| **Health** | `/health/live`, `/health/ready` | Liveness and DB + analytics dependency readiness probes |

Full endpoint specs are documented in [docs/api.md](docs/api.md).

---

## ML Pipeline & Evaluation

Every metric shown in the UI is computed at runtime by `services/analytics/app/services/forecasting.py` and stored in `forecast_runs`—**no hardcoded or fabricated accuracy figures**.

- **Strictly causal features:** Lag features (`1, 7, 14, 28` daily; `1, 2, 4, 8` weekly), rolling mean/std computed strictly on `series.shift(1)`, and cyclical calendar encodings (`sin`/`cos` day-of-week & month).
- **Recursive multi-step forecasting:** Predictions feed back into the rolling buffer across the requested horizon.
- **Chronological model comparison (same holdout split):**
  1. `Baseline` — seasonal-naive (`t - 7` daily, `t - 4` weekly)
  2. `RandomForestRegressor` — `n_estimators=160`, `max_depth=10`, `min_samples_leaf=2`
  3. `GradientBoostingRegressor` — `n_estimators=180`, `learning_rate=0.05`, `max_depth=4`, `min_samples_leaf=2`
- **Reported metrics:** `MAE`, `RMSE`, `SMAPE`, and `MAPE` (zero-actual rows excluded and reported via `mape_excluded_zero_count`).
- **Anomaly detection:** Multivariate `IsolationForest` (`[value, residual, z_score, day_of_week]`) + trailing 14-period median / scaled MAD (`1.4826 * MAD`) baseline.

See [docs/ml-evaluation.md](docs/ml-evaluation.md) to reproduce local evaluations on the demo dataset.

---

## Sample Dataset & BI Exports

`data/sample/retail_sales_demo.csv` is an explicitly synthetic, reproducible dataset generated with seed `42` (`generate_retail_data.py`):

- **Time span:** `2024-01-01` to `2025-12-31` (`731` days)
- **Scale:** `10,983` rows across `5` stores, `4` regions, `10` SKUs, and `4` categories
- **Embedded signals:** `+18%` upward trend, weekend lift, Q4 seasonality, semi-monthly promotions, intentional duplicate rows (`18`), minor missing cells (`~0.4%`), and `6` planted spikes/drops for anomaly verification

Export star-schema tables for Power BI or Tableau:

```powershell
python bi/export_bi_tables.py
```

Outputs `dim_date.csv`, `dim_store.csv`, `dim_product.csv`, and `fact_sales.csv` to `bi/prepared/`. See [bi/powerbi/README.md](bi/powerbi/README.md) and [bi/tableau/README.md](bi/tableau/README.md).

---

## Testing & CI

All 3 stacks are validated independently and in [GitHub Actions CI](.github/workflows/ci.yml) on pushes and pull requests to `main`:

| Suite | Command | Status |
| :--- | :--- | :--- |
| **Python Analytics** | `python -m pytest -p no:langsmith -v` | 14 passed |
| **.NET Backend** | `dotnet test backend/DataLens.sln --no-restore -m:1` | 5 passed |
| **React Frontend** | `npm --prefix apps/web test` | 4 passed |
| **Frontend Build** | `npm --prefix apps/web run build` | `tsc -b && vite build` |

---

## Security & Multi-Tenancy

- **JWT authentication** with short-lived access tokens and SHA-256 hashed refresh token rotation.
- **Password security** via BCrypt hashing.
- **Tenant isolation** enforced at four layers: JWT `org_id` claim, `TenantResolutionMiddleware`, EF Core Global Query Filters, and explicit `TenantGuard` assertions.
- **Internal service boundary** authenticated via constant-time `X-Service-Key` comparison between C# and Python.
- **Storage safety** with `{organizationId}/{datasetId}/...` key prefixing and strict path-traversal rejection inside `services/analytics`.

---

## Documentation

| Document | Description |
| :--- | :--- |
| [Architecture Guide](docs/architecture.md) | Design principles, tenancy layers, and Clean Architecture breakdown |
| [Database Design](docs/database-design.md) | Schema entities, relationships, and multi-tenant indexing |
| [API Reference](docs/api.md) | Complete REST endpoint contracts, envelope, and error format |
| [ML Evaluation Methodology](docs/ml-evaluation.md) | Causal feature pipeline, models, metrics, and anomaly logic |
| [Local Setup Guide](docs/local-setup.md) | Windows / `D:` drive friendly step-by-step setup |
| [Environment Reference](docs/env-reference.md) | Configuration variables across API, Worker, Analytics, and Web |
| [Deployment Guide](docs/deployment.md) | Production deployment checklist and container guidance |
| [Power BI Deliverable](bi/powerbi/README.md) | Star-schema relationships, DAX measures, and report pages |
| [Tableau Public Deliverable](bi/tableau/README.md) | Data source joins, calculated fields, and dashboard layout |
| [Sample Dataset Guide](data/sample/README.md) | Synthetic dataset generation parameters and embedded signals |

---

## Troubleshooting Notes

- **Windows Application Control (`0x800711C7`):** On Windows 11 machines with Smart App Control / WDAC enabled, freshly compiled unsigned `.NET` DLLs (`DataLens.Worker.dll` or `DataLens.Infrastructure.dll`) may be blocked at runtime. Use **Docker Compose** or **WSL2** to run the `.NET` services cleanly in Linux containers, or adjust your local Windows policy.
- **Local SQLite vs PostgreSQL:** `Development` environment defaults to SQLite (`D:/datalens-cache/datalens-dev.db`) for zero-setup local runs; Docker Compose runs **PostgreSQL 16**.

---

<div align="center">

Built by [Merwin Joshwa](https://github.com/MerwinJoshwa) · [DataLens Repository](https://github.com/MerwinJoshwa/DataLens)

</div>
