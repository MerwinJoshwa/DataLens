# DataLens Architecture

## Design Principles
1. **C# owns business state and authorization.** Every user workflow, organization boundary, dataset lifecycle, job ledger, RBAC check, and public API endpoint is implemented in ASP.NET Core 8.
2. **Python owns statistical computing and ML.** `services/analytics` is a stateless FastAPI service authenticated via constant-time `X-Service-Key` header comparison. It reads/writes only under `ANALYTICS_STORAGE_ROOT` with strict path-traversal rejection.
3. **Defense-in-depth multi-tenancy.**
   - JWT claims embed `sub` (user ID), `org_id` (active organization), and `role`.
   - `TenantResolutionMiddleware` populates a scoped `TenantContext`.
   - `DataLensDbContext` applies EF Core Global Query Filters on every tenant-owned entity.
   - Application services explicitly assert `OrganizationId` and minimum `MemberRole` via `TenantGuard`.
   - File storage keys are strictly prefixed `{organizationId}/{datasetId}/...`.
4. **Asynchronous job execution.** Long-running ingestion, forecasting, anomaly detection, and report rendering enqueue durable rows in `data_jobs` and return `202 Accepted`. `DataLens.Worker` polls and executes jobs cleanly, updating status and error details.

## Clean Architecture Layers (`backend/src/`)
- **`DataLens.Domain`**: Entities, enums, `ITenantOwnedEntity`, domain exceptions. Zero framework dependencies.
- **`DataLens.Application`**: DTOs, interfaces (`IAppDbContext`, `IAnalyticsServiceClient`, `IFileStorageService`), FluentValidation validators, business services, `JobProcessor`.
- **`DataLens.Infrastructure`**: `DataLensDbContext` (PostgreSQL + SQLite switch), BCrypt password hashing, HMAC-SHA256 JWT + rotated SHA-256-hashed refresh tokens, local storage service, typed `HttpClient` to Python FastAPI.
- **`DataLens.Api`**: Thin controllers, `ExceptionHandlingMiddleware` (RFC 7807 `ProblemDetails`), `TenantResolutionMiddleware`, Serilog structured console logs, Swagger/OpenAPI with Bearer auth, `/health/live` & `/health/ready`.
- **`DataLens.Worker`**: `BackgroundService` consuming `data_jobs`.
