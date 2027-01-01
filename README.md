# EnterpriseBase — .NET 10 (Dapper + DbUp) + Vue 3 Multi-Client Base Code

Enterprise base code designed for **Isolated Multi-Client Deployments (1 Client = 1 Server)** where each client server is configured prior to startup via `appsettings.Client.json` or `CLIENT_CONFIG_PATH`, without forking the codebase.

## Architecture Highlights
- **Backend (.NET 10 — Clean Architecture + CQRS-lite + 100% Raw SQL via Dapper)**:
  - `EnterpriseBase.Domain`: Entities, Granular Permissions catalog, Client Modules constants, Domain Exceptions.
  - `EnterpriseBase.Application`: Lightweight CQRS Dispatcher, DTOs, Strongly-Typed `ClientConfigurationOptions` & Startup Validators (`ClientConfigurationValidator` & `JwtSettingsValidator`).
  - `EnterpriseBase.Infrastructure`: **Dapper + DbUp** multi-provider persistence (`SqlServer` & `Sqlite`), explicit diff-based Audit Trail (`DapperAuditService` with auth event logging & sensitive field redaction), idempotent startup seeder, and **Client Customizations DI Registry** (`IClientServiceInstaller`).
  - `EnterpriseBase.WebAPI`: Short-lived JWT + `HttpOnly` Refresh Token Rotation cookie, rate-limited auth endpoints, security headers, dynamic `[HasPermission]` policy provider, `[RequiresClientModule]` & `[RequiresClientCode]` filters, DB-backed `/health` readiness check, `traceId` in error responses, OpenAPI + Scalar docs.
- **Frontend (Vue 3 + TypeScript + Vuetify 3 — Border-First Enterprise UI)**:
  - Documented anti-slop design tokens (`src/Frontend/DESIGN.md`, `IBM Plex Sans` + `IBM Plex Mono`, `tabular-nums`, flat hairline borders, dot status badges).
  - Dynamic client branding, dark/light mode, surface skin, and table density toggle (`Comfortable` / `Compact`).
  - Split-screen login, unified KPI strip dashboard, slide-over approval review drawer with horizontal stepper, `Ctrl+K` quick search, dynamic RBAC (`v-can`), Role & Permission Matrix, Dynamic Menu Management, and Audit Trail with JSON diff viewer.

## Custom Client Path Structure
| Layer | Path |
| :--- | :--- |
| Pre-Startup Client Configs | `clients/<client-code>.json` or `src/Backend/EnterpriseBase.WebAPI/appsettings.Client.json` |
| Backend Service/Logic Overrides | `src/Backend/EnterpriseBase.Infrastructure/ClientCustomizations/Clients/<ClientCode>/` |
| Backend Custom Endpoints | `src/Backend/EnterpriseBase.WebAPI/ClientCustomizations/<ClientCode>/` |
| Frontend View/Asset Overrides | `src/Frontend/src/clients/<client-code-lowercase>/<ViewName>.vue` |

## Supported Database Providers
- `SqlServer` (default in `appsettings.Client.json`, works with SQL Server or LocalDB)
- `Sqlite` (zero-dependency file or `:memory:` database, great for presets/testing)

## Quick Start

### 1. Run Backend (.NET 10)
```powershell
dotnet run --project src/Backend/EnterpriseBase.WebAPI
```
> If running on Windows without full SQL Server, start LocalDB and override via environment variable:
> ```powershell
> sqllocaldb start MSSQLLocalDB
> $env:ClientConfiguration__Database__ConnectionString = "Server=(localdb)\MSSQLLocalDB;Database=EnterpriseBase_MaterioHQ;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
> dotnet run --project src/Backend/EnterpriseBase.WebAPI
> ```
>
> To boot with the SQLite client preset (Client B):
> ```powershell
> $env:CLIENT_CONFIG_PATH = "..\..\..\clients\client-enterprise-b.json"
> dotnet run --project src/Backend/EnterpriseBase.WebAPI
> ```

### 2. Run Frontend (Vue 3 + Vuetify 3)
```powershell
cd src/Frontend
npm install
npm run dev
```
Open `http://localhost:5173`. Default seeded SuperAdmin (dev preset): `admin@materio.local` / `AdminPassword123!`.

### 3. Tests & Smoke Verification
```powershell
# Backend unit tests
dotnet test

# Frontend type-check & production build
cd src/Frontend && npm run build

# End-to-end API smoke test (with backend running on :5180)
pwsh scripts/smoke-test.ps1
```

### 4. Docker (1 Client = 1 Container)
```powershell
docker compose up --build
```
Set `JwtSettings__SecretKey` to a strong 32+ char secret via environment variables in production.

## Security Notes for Production
- Always override `JwtSettings__SecretKey` and `InitialSuperAdmin__Password` via environment variables or a secret manager.
- Use HTTPS so `HttpOnly` refresh cookies are sent with the `Secure` attribute.
- `/api/v1/system/client-info` intentionally exposes only public branding & module flags; technical server details live at `/api/v1/system/server-details` (`System.ClientConfig.View`).
