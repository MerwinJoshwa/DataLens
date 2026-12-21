# Database Design

DataLens targets **PostgreSQL 16** via `Npgsql.EntityFrameworkCore.PostgreSQL` (with a `Sqlite` config fallback for zero-Docker local development).

## Entity Relationship Overview

```mermaid
erDiagram
    organizations ||--o{ organization_members : has
    users ||--o{ organization_members : belongs_to
    users ||--o{ refresh_tokens : owns
    organizations ||--o{ workspaces : contains
    workspaces ||--o{ datasets : groups
    datasets ||--o| data_quality_results : profiled_by
    datasets ||--o{ sales_records : normalized_into
    datasets ||--o{ data_jobs : tracks
    datasets ||--o{ forecast_runs : evaluated_in
    forecast_runs ||--o{ predictions : produces
    datasets ||--o{ anomaly_events : detects
    datasets ||--o{ reports : generates
    organizations ||--o{ audit_logs : logs
```

## Tables & Indexing Highlights
- `organizations` — Tenant root (`slug` UNIQUE, `data_retention_days`, `currency`).
- `users` — Global identity (`email` UNIQUE, BCrypt `password_hash`).
- `organization_members` — UNIQUE(`organization_id`, `user_id`), `role`, `status`.
- `refresh_tokens` — Rotated token hashes (`token_hash` UNIQUE, `revoked_at`, `replaced_by_token_hash`).
- `workspaces` — UNIQUE(`organization_id`, `name`).
- `datasets` — Indexes on `(organization_id, created_at)` and `(organization_id, sha256_hash)`.
- `sales_records` — Fact table with `numeric(18,4)` money/quantity precision and composite indexes on `(organization_id, dataset_id, order_date)`, `category`, and `store_id`.
- `data_jobs` — Index on `(status, created_at)` for fast FIFO worker pickup.
- `data_quality_results` — 1:1 per dataset (`dataset_id` UNIQUE).
- `forecast_runs` & `predictions` — Stores full split dates, MAE/RMSE/MAPE/SMAPE, baseline MAE, comparison JSON, feature importances, and holdout + future points.
- `anomaly_events` — Indexed on `(organization_id, dataset_id, severity, status)`.
- `reports` — Tracks PDF/CSV outputs and storage keys.
- `audit_logs` — Indexed on `(organization_id, created_at)`.

## Creating PostgreSQL Migrations
```powershell
cd D:\DataLens\backend
dotnet ef migrations add InitialCreate --project src/DataLens.Infrastructure --startup-project src/DataLens.Api
dotnet ef database update --project src/DataLens.Infrastructure --startup-project src/DataLens.Api
```
