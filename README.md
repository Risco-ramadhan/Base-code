# EnterpriseBase — .NET 10 + Vue 3 (Materio Vuetify 3) Multi-Client Base Code

Enterprise base code designed for **Isolated Multi-Client Deployments (1 Client = 1 Server)** where each client server is configured prior to startup via `appsettings.Client.json` or `CLIENT_CONFIG_PATH`, without forking the codebase.

## Architecture Highlights
- **Backend (.NET 10 — Clean Architecture + CQRS-lite)**:
  - `EnterpriseBase.Domain`: Entities, Granular Permissions catalog, Client Modules constants, Domain Exceptions.
  - `EnterpriseBase.Application`: Lightweight CQRS Dispatcher, DTOs, Strongly-Typed `ClientConfigurationOptions` & Startup Validator.
  - `EnterpriseBase.Infrastructure`: EF Core 10 **Multi-Provider** (`SqlServer` default + `PostgreSql` & `Sqlite`), Automated Audit Trail (`AuditableEntityInterceptor`), Idempotent Startup Seeder, and **Client Customizations DI Registry** (`IClientServiceInstaller`).
  - `EnterpriseBase.WebAPI`: JWT + Refresh Token Rotation, Dynamic `[HasPermission]` Policy Provider, `[RequiresClientModule]` & `[RequiresClientCode]` filters, OpenAPI + Scalar docs.
- **Frontend (Vue 3 + TypeScript + Vuetify 3 — Materio Design System)**:
  - Dynamic client branding & theme override loaded from `/api/v1/system/client-info`.
  - Materio Vertical Layout, Active Gradient Nav Pill, Floating Topbar with `Ctrl+K` Quick Search, and Live Theme Customizer Drawer.
  - Dynamic RBAC: `v-can` permission directive, User Management, Role & Interactive Permission Matrix + Menu Visibility, Dynamic Menu Management, Automated Audit Trail with Before/After JSON Diff Viewer, and Client Server Setup Inspector.

## Custom Client Path Structure
| Layer | Path |
| :--- | :--- |
| Pre-Startup Client Configs | `clients/<client-code>.json` or `src/Backend/EnterpriseBase.WebAPI/appsettings.Client.json` |
| Backend Service/Logic Overrides | `src/Backend/EnterpriseBase.Infrastructure/ClientCustomizations/Clients/<ClientCode>/` |
| Backend Custom Endpoints | `src/Backend/EnterpriseBase.WebAPI/ClientCustomizations/<ClientCode>/` |
| Frontend View/Asset Overrides | `src/Frontend/src/clients/<client-code-lowercase>/<ViewName>.vue` |

## Quick Start

### 1. Run Backend (.NET 10 + SQL Server default)
```powershell
dotnet run --project src/Backend/EnterpriseBase.WebAPI
```
> Default SQL Server connection in `appsettings.Client.json`:
> `Server=localhost;Database=EnterpriseBase_MaterioHQ;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true`
>
> To boot with another client preset (e.g. Client B):
> ```powershell
> $env:CLIENT_CONFIG_PATH = "..\..\clients\client-enterprise-b.json"
> dotnet run --project src/Backend/EnterpriseBase.WebAPI
> ```

### 2. Run Frontend (Vue 3 + Vuetify 3 Materio)
```powershell
cd src/Frontend
npm install
npm run dev
```
Open `http://localhost:5173`. Default seeded SuperAdmin: `admin@materio.local` / `AdminPassword123!`.

## Documentation
- **[Developer Guide (Markdown)](docs/DEVELOPER_GUIDE.md)** | **[PDF](docs/DEVELOPER_GUIDE.pdf)** — Arsitektur Clean Architecture + CQRS-lite, struktur folder HRIS Fase 1–5, migrasi SQL Server, aturan EF Core, Approval Engine, kalkulator PPh 21 TER / BPJS, serta daftar endpoint REST API.
- **[User Guide (Markdown)](docs/USER_GUIDE.md)** | **[PDF](docs/USER_GUIDE.pdf)** — Panduan operasional pengguna untuk HR Admin, Finance/Payroll, Manager/Approver, dan Staff (ESS).
