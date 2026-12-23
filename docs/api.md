# API Reference

All responses (except downloads and health probes) use a consistent JSON envelope:
```json
{ "data": ..., "meta": null, "error": null }
```
Errors return RFC 7807 `application/problem+json` with `status`, `title`, `detail`, optional `errors`, and `traceId`.

Interactive OpenAPI documentation is available at `/swagger` when running `DataLens.Api`.

## Authentication (`/api/auth`)
- `POST /api/auth/register` — Public. Creates user, organization, default workspace, and Owner membership.
- `POST /api/auth/login` — Public. Returns access JWT + refresh token (also sets HttpOnly `dl_refresh` cookie).
- `POST /api/auth/refresh` — Public. Rotates refresh token and issues new access JWT.
- `POST /api/auth/logout` — Public. Revokes refresh token.
- `GET /api/auth/me` — Auth required. Returns current session, active org, org list, and workspaces.
- `POST /api/auth/switch-organization` — Auth required. Issues JWT scoped to another org where the user holds active membership.

## Organization & Governance (`/api/organization`)
- `GET /api/organization`
- `PUT /api/organization` (`Admin`/`Owner`; retention days requires `Owner`)
- `GET /api/organization/workspaces` / `POST /api/organization/workspaces` (`Admin`+)
- `GET /api/organization/members`
- `POST /api/organization/invitations` (`Admin`+)
- `PUT /api/organization/members/{memberId}/role` (`Admin`+)
- `DELETE /api/organization/members/{memberId}` (`Admin`+)
- `GET /api/organization/audit-logs?page=1&pageSize=25&action=` (`Admin`+)

## Datasets & Explorer (`/api/datasets`, `/api/jobs`)
- `POST /api/datasets/upload` — Multipart (`file`, `name`, `description`, `workspaceId`). `Analyst`+. Returns `202 Accepted`.
- `GET /api/datasets?page=1&pageSize=20&search=&status=`
- `GET /api/datasets/{id}` / `DELETE /api/datasets/{id}` (`Admin`+)
- `GET /api/datasets/{id}/quality`
- `GET /api/datasets/{id}/preview?page=1&pageSize=25&search=&sortBy=&sortDir=&filterColumn=&filterValue=&includeStats=true`
- `GET /api/datasets/{id}/export` — Streams filtered CSV.
- `GET /api/jobs/{id}` — Poll async job state.

## Analytics (`/api/analytics`)
- `GET /api/analytics/overview?datasetId=&from=&to=`
- `GET /api/analytics/sales?datasetId=&granularity=daily|weekly|monthly&from=&to=&storeId=&category=`
- `GET /api/analytics/products?datasetId=&from=&to=&limit=25`
- `GET /api/analytics/trends?datasetId=&storeId=&category=`

## Forecasting, Anomalies & Reports
- `POST /api/forecasts` (`Analyst`+) → `202 Accepted`
- `GET /api/forecasts?datasetId=` / `GET /api/forecasts/{id}`
- `POST /api/anomalies/detect` (`Analyst`+) → `202 Accepted`
- `GET /api/anomalies?datasetId=&severity=&status=` / `GET /api/anomalies/{id}` / `PATCH /api/anomalies/{id}/status` (`Analyst`+)
- `POST /api/reports` (`Analyst`+) → `202 Accepted`
- `GET /api/reports` / `GET /api/reports/{id}` / `GET /api/reports/{id}/download`

## Health Probes
- `GET /health/live`
- `GET /health/ready`
