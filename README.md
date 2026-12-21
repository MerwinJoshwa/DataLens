# DataLens — Business Intelligence & Predictive Analytics SaaS Platform

> **Turn business data into decisions before problems happen.**

DataLens is a multi-tenant B2B SaaS analytics platform built with a clean separation of concerns:

- **Primary Backend (`backend/`):** C# / ASP.NET Core 8 Web API, Entity Framework Core, FluentValidation, JWT + refresh token rotation, RBAC (`Owner`, `Admin`, `Analyst`, `Viewer`), background `Worker`, Swagger/OpenAPI, and xUnit tests.
- **Analytics & ML Service (`services/analytics/`):** Stateless Python FastAPI microservice using Pandas, NumPy, scikit-learn, and `fpdf2` for data profiling/quality, interactive exploration, causal leakage-free forecasting (`Baseline`, `RandomForest`, `GradientBoosting`), anomaly detection (`IsolationForest` & robust MAD Z-score), and PDF/CSV report rendering.
- **Frontend (`apps/web/`):** React 18, TypeScript, Tailwind CSS, React Router, Recharts, and Vitest — warm-white light enterprise SaaS UI.
- **Database:** PostgreSQL 16 (production / Docker) with EF Core tenant-scoped query filters + SQLite dev fallback provider.
- **BI Deliverables (`bi/`):** Star-schema export pipeline, Power BI DAX measures, and Tableau Public setup specs.

## Architecture Overview

```mermaid
flowchart LR
    Web["React + TS + Tailwind\n(apps/web)"] -->|JWT REST| Api["ASP.NET Core Web API\n(DataLens.Api)"]
    Api --> App["DataLens.Application"]
    App --> Dom["DataLens.Domain"]
    Infra["DataLens.Infrastructure"] --> App
    Worker["DataLens.Worker"] --> App
    Worker --> Infra
    Infra --> Db[("PostgreSQL / SQLite")]
    Infra --> Store["Tenant-Isolated Storage"]
    Worker -->|X-Service-Key HTTP| Py["FastAPI Analytics & ML\n(services/analytics)"]
    Api -->|Explorer Queries| Py
    Py --> Store
    BI["Power BI / Tableau\n(bi/)"] --> Prepared["Star-Schema CSV / SQL"]
```

## Quick Start (Docker Compose)

```powershell
cp .env.example .env
# Edit .env and replace all CHANGE_ME secrets
docker compose up --build
```

- Web UI: `http://localhost:5173`
- C# API & Swagger: `http://localhost:5000/swagger`
- Python Analytics Health: `http://localhost:8000/health`

## Documentation Index

- [Architecture Guide](docs/architecture.md)
- [Database Design](docs/database-design.md)
- [API Reference](docs/api.md)
- [Local Setup Guide (Windows / D: Drive Friendly)](docs/local-setup.md)
- [Environment Variable Reference](docs/env-reference.md)
- [ML Pipeline & Evaluation Methodology](docs/ml-evaluation.md)
- [Deployment Guide](docs/deployment.md)
- [Power BI Deliverable](bi/powerbi/README.md)
- [Tableau Public Deliverable](bi/tableau/README.md)
- [Sample Dataset Documentation](data/sample/README.md)
