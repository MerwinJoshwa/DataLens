# Environment Variable Reference

See `.env.example` at the repository root for a ready-to-copy template.

| Variable | Service | Default / Example | Description |
| :--- | :--- | :--- | :--- |
| `Database__Provider` | API, Worker | `PostgreSQL` | `PostgreSQL` (prod) or `Sqlite` (local dev fallback) |
| `ConnectionStrings__DefaultConnection` | API, Worker | `Host=postgres;...` | Database connection string |
| `Jwt__Issuer` | API | `DataLens` | Expected JWT issuer |
| `Jwt__Audience` | API | `DataLens.Clients` | Expected JWT audience |
| `Jwt__SecretKey` | API | *(min 32 chars)* | HMAC-SHA256 signing key — **must** be rotated in production |
| `Jwt__AccessTokenMinutes` | API | `15` | Access token lifetime |
| `Jwt__RefreshTokenDays` | API | `7` | Refresh token lifetime |
| `AnalyticsService__BaseUrl` | API, Worker | `http://analytics:8000` | Base URL for Python FastAPI microservice |
| `AnalyticsService__ServiceKey` | API, Worker | *(secret)* | Shared secret passed via `X-Service-Key` |
| `AnalyticsService__TimeoutSeconds` | API, Worker | `120` | HTTP client timeout |
| `Storage__RootPath` | API, Worker | `/app/storage` | Shared volume root for raw uploads, normalized CSVs, and reports |
| `Upload__MaxFileSizeBytes` | API | `52428800` | Upload limit (50 MB) |
| `Cors__AllowedOrigins__0` | API | `http://localhost:5173` | Allowed frontend origins |
| `ANALYTICS_SERVICE_KEY` | Analytics | *(secret)* | Must match `AnalyticsService__ServiceKey` |
| `ANALYTICS_STORAGE_ROOT` | Analytics | `/app/storage` | Root directory for safe path-traversal-checked access |
| `ANALYTICS_LOG_LEVEL` | Analytics | `INFO` | Python JSON log level |
| `VITE_API_BASE_URL` | Web | `/api` or `http://localhost:5000/api` | Public API URL baked into Vite build |
