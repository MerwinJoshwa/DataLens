# Deployment Guide

## Docker Compose Production Checklist
1. Copy `.env.example` to `.env` and supply cryptographically random values for:
   - `POSTGRES_PASSWORD`
   - `Jwt__SecretKey` (>= 32 bytes)
   - `ANALYTICS_SERVICE_KEY` / `AnalyticsService__ServiceKey`
2. Ensure `datalens_storage` is mounted to the same shared volume across `api`, `worker`, and `analytics` (for cloud deployments, replace `LocalFileStorageService` with S3/Azure Blob + presigned URIs).
3. Terminate TLS at a reverse proxy (Caddy / Nginx / Cloudflare / ALB) so cookies (`dl_refresh`) transmit with `Secure`.
4. Run PostgreSQL migrations before shifting traffic:
   - `DataLens.Api` automatically runs pending migrations on startup for `PostgreSQL`.
5. Monitor `/health/live`, `/health/ready`, and structured Serilog / Python JSON logs.
6. Scale `DataLens.Worker` horizontally only after adding `FOR UPDATE SKIP LOCKED` row-level leasing for concurrent job polling on PostgreSQL.
