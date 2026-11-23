# Panduan Developer — EnterpriseBase HRIS Suite

Dokumentasi teknis lengkap untuk pengembang yang membangun, memelihara, atau melakukan kustomisasi di atas repositori **EnterpriseBase** (cabang `hris`).

---

## 1. Ringkasan Teknologi & Arsitektur

Aplikasi dibangun menggunakan pola **Clean Architecture** + **CQRS-lite** di backend dan **Composition API + TypeScript** di frontend:

| Layer | Teknologi & Lokasi |
| :--- | :--- |
| **Backend Runtime** | `.NET 10` (`net10.0`), ASP.NET Core WebAPI |
| **ORM & Database** | Entity Framework Core 10 (`SqlServer` default, mendukung `PostgreSql` & `Sqlite`) |
| **Auth & Security** | JWT Bearer + Refresh Token Rotation, BCrypt Password Hashing, Dynamic `[HasPermission]` & `[RequiresClientModule]` |
| **API Docs** | OpenAPI + Scalar UI (`/scalar/v1` pada mode Development) |
| **Frontend UI** | `Vue 3`, `TypeScript`, `Vuetify 3` (Materio Design System), `Pinia`, `Vue Router`, `Axios`, `Vite 6` |
| **Automated Tests** | `xUnit` (`tests/EnterpriseBase.UnitTests`) dengan SQLite In-Memory |

### Prinsip Multi-Client (1 Client = 1 Server)
Setiap deployment klien dikonfigurasi sebelum aplikasi berjalan menggunakan file konfigurasi JSON (`src/Backend/EnterpriseBase.WebAPI/appsettings.Client.json` atau env var `CLIENT_CONFIG_PATH`), tanpa mem-fork repositori:
- `ClientCode`, `Branding` (logo, warna primer, mode Light/Dark, skin kartu, copyright footer)
- `Database` (`Provider`, `ConnectionString`, `AutoMigrateOnStartup`, `AutoSeedOnStartup`)
- `Modules` (feature-toggle di level API controller filter `[RequiresClientModule]` maupun router guard Vue)

---

## 2. Struktur Direktori Proyek

```text
enterprise-basecode/
├── clients/                         # Preset konfigurasi klien (client-default.json, client-enterprise-b.json)
├── docs/                            # Dokumentasi Developer & Pengguna
├── src/
│   ├── Backend/
│   │   ├── EnterpriseBase.Domain/
│   │   │   ├── Common/              # BaseEntity, AuditableEntity, ApprovableEntity
│   │   │   ├── Constants/           # Permissions.cs (ClientModules & Permissions.All)
│   │   │   └── Entities/
│   │   │       ├── *.cs             # Core RBAC, Menu, Audit, ApprovalWorkflow, PurchaseRequest
│   │   │       └── Hris/            # HrisReference, HrisOrgJob, HrisEmployee, HrisTimeLeave,
│   │   │                            # HrisPayroll, HrisTalent, HrisBenefit Entities
│   │   ├── EnterpriseBase.Application/
│   │   │   ├── Common/CQRS/         # IDispatcher, IQuery<T>, ICommand<T>, Handlers
│   │   │   ├── Common/Settings/     # ClientConfigurationOptions & Validator
│   │   │   └── Features/Hris/       # Contracts DTO/Command/Query Fase 1–5
│   │   ├── EnterpriseBase.Infrastructure/
│   │   │   ├── ClientCustomizations/# IClientServiceInstaller & override per ClientCode
│   │   │   ├── Handlers/            # Auth, Users, Roles, Menus, Approval, HrisOrg, HrisEmployee,
│   │   │   │                        # HrisTimeLeave, HrisPayroll, HrisTalent, HrisPhase5
│   │   │   ├── Persistence/         # AppDbContext, Configurations/, *SeedExtensions.cs,
│   │   │   │                        # Migrations/SqlServer/ (7 incremental migrations)
│   │   │   └── Services/            # ApprovalWorkflowService, IndonesiaPayrollCalculator, JwtTokenService
│   │   └── EnterpriseBase.WebAPI/
│   │       ├── Controllers/         # REST API v1 controllers
│   │       ├── Security/            # PermissionPolicyProvider, RequiresClientModuleAttribute
│   │       ├── Middleware/          # GlobalExceptionHandler
│   │       └── appsettings.Client.json
│   └── Frontend/
│       └── src/
│           ├── clients/             # resolveClientView() & override view per ClientCode
│           ├── components/          # ApprovalStatusChip, ApprovalTimelineDialog
│           ├── directives/          # v-can directive untuk permission UI
│           ├── layouts/             # MaterioVerticalLayout.vue
│           ├── router/              # Vue Router + Module & Permission Navigation Guards
│           ├── stores/              # auth.ts, clientConfig.ts, snackbar.ts
│           ├── types/               # TypeScript DTO interfaces (api.ts, hris*.ts)
│           └── views/hris/          # 18 halaman modul HRIS Fase 1–5
└── tests/
    └── EnterpriseBase.UnitTests/    # 20 unit & integration tests (Approval, Core, TimeLeave, Payroll, Talent, Phase5)
```

---

## 3. Setup Lingkungan Development Lokal

### Prasyarat
- **.NET 10 SDK** (`10.0.x`)
- **Node.js 20+ / 24+** & `npm`
- **SQL Server 2022+** (atau ubah `Provider` di `appsettings.Client.json` ke `Sqlite` / `PostgreSql`)

### Menjalankan Backend (.NET 10 WebAPI — Port `5180`)
```powershell
# Restore & build seluruh solusi
dotnet build EnterpriseBase.sln

# Jalankan WebAPI (auto-migrate & auto-seed ke SQL Server lokal)
dotnet run --project src/Backend/EnterpriseBase.WebAPI --urls "http://localhost:5180"
```
> **Endpoint Dokumentasi API**: `http://localhost:5180/scalar/v1` (Development mode).

Menjalankan dengan preset klien lain (misalnya Client B):
```powershell
$env:CLIENT_CONFIG_PATH = "..\..\clients\client-enterprise-b.json"
dotnet run --project src/Backend/EnterpriseBase.WebAPI
```

### Menjalankan Frontend (Vue 3 Vite Dev Server — Port `5173`)
Vite sudah dikonfigurasi mem-proxy `/api` dan `/health` ke `http://localhost:5180` (`src/Frontend/vite.config.ts`).
```powershell
cd src/Frontend
npm install
npm run dev
```
Build produksi & Type-Check TypeScript:
```powershell
npm --prefix src/Frontend run build
```

### Menjalankan Automated Tests (xUnit)
```powershell
dotnet test EnterpriseBase.sln --verbosity normal
```
Terdapat **20 unit & integration test** pada 6 berkas uji:
- `EnterpriseBaseTests.cs` (3 tests — Seeding, Login, Audit Interceptor, Client Config)
- `ApprovalWorkflowTests.cs` (3 tests — Multi-step Approve, Reject Final, Void Final, Auto-Approve)
- `HrisCoreTests.cs` (2 tests — Multi-Company Uniqueness, Career Movement Auto-Apply)
- `HrisTimeLeaveTests.cs` (3 tests — GPS Geofence Clock-In, Overtime Sync/Void, Leave Reserve/Commit/Refund)
- `HrisPayrollTests.cs` (3 tests — PPh 21 TER + BPJS Cap, Payroll Approve Lock + Void Revert, Expense Limit)
- `HrisTalentTests.cs` (3 tests — ATS Hire & Convert, KPI 100% Weight + 2-Step Calibration, LMS Certify + Vault Expiry)
- `HrisPhase5Tests.cs` (3 tests — Benefits Enrollment Approval, Multi-Company Analytics, RFC-4180 Bank CSV Export)

---

## 4. Database, Migrasi EF Core & Aturan Penting

### Daftar Migrasi SQL Server (`Persistence/Migrations/SqlServer`)
1. `InitialCreate` — Core RBAC (`AppUsers`, `AppRoles`, `AppPermissions`, `AppMenus`, `AuditLogs`)
2. `AddApprovalWorkflowEngine` — `MenuApprovalSteps`, `ApprovalInstances`, `ApprovalInstanceSteps`, `ApprovalActionLogs`, `PurchaseRequests`
3. `AddHrisPhase1Core` — 31 tabel master referensi (`MST_Country`, dll.), Multi-Company Org (`MST_Company`, `MST_LegalEntity`, `MST_Department`, dll.), Job/Grade/Position, Employee 360 & `TRX_EmployeeMovement`
4. `AddHrisPhase2TimeLeave` — 15 tabel (`MST_Shift`, `MST_WorkPattern`, `MST_HolidayCalendar`, `TRX_DailyAttendance`, `TRX_OvertimeRequest`, `TRX_LeaveBalance`, `TRX_LeaveLedger`, `TRX_LeaveRequest`, dll.)
5. `AddHrisPhase3Payroll` — 13 tabel (`MST_Bank`, `MST_BpjsConfig`, `MST_PayrollPeriod`, `TRX_PayrollRun`, `TRX_PayrollSlip`, `TRX_PayrollDetail`, `TRX_EmployeeLoan`, `TRX_LoanInstallment`, `TRX_ExpenseClaim`, dll.)
6. `AddHrisPhase4Talent` — 12 tabel (`MST_RecruitmentStage`, `TRX_JobVacancy`, `TRX_Applicant`, `MST_AppraisalCycle`, `TRX_PerformanceAppraisal`, `MST_TrainingCourse`, `TRX_TrainingSession`, `TRX_TrainingEnrollment`, `MST_DocumentType`, `TRX_EmployeeDocument`)
7. `AddHrisPhase5Benefits` — 3 tabel (`MST_BenefitPlan`, `MST_BenefitCoverage`, `TRX_BenefitEnrollment`)

### Menambah Migrasi Baru
```powershell
dotnet build EnterpriseBase.sln --no-restore
dotnet ef migrations add <NamaMigrasi> `
  -p src/Backend/EnterpriseBase.Infrastructure `
  -s src/Backend/EnterpriseBase.WebAPI `
  -o Persistence/Migrations/SqlServer `
  --no-build
# WAJIB build ulang WebAPI sebelum menjalankan dotnet run --no-build agar bin/ tidak stale!
dotnet build src/Backend/EnterpriseBase.WebAPI/EnterpriseBase.WebAPI.csproj --no-restore
```

### Aturan Kritis EF Core & SQL Server
1. **Cascade Delete**: Seluruh relasi lintas entitas pada SQL Server menggunakan `DeleteBehavior.Restrict` untuk mencegah error *multiple cascade paths*.
2. **Penambahan Child Entity pada Tracked Parent**: Jika child dibuat dengan `Id = Guid.NewGuid()` secara eksplisit saat parent sudah di-track EF Core, **wajib gunakan `dbContext.<ChildDbSet>.Add(child)`**, jangan `parent.Children.Add(child)` agar EF tidak menandainya sebagai `Modified` (`DbUpdateConcurrencyException`).
3. **Soft Delete Global Query Filter**: Hampir semua entitas memakai `HasQueryFilter(x => !x.IsDeleted)`. Gunakan `.IgnoreQueryFilters()` saat mengecek duplikasi kode unik.
4. **Automated Audit Trail**: `AuditableEntityInterceptor` otomatis mencatat `Created`, `Modified`, dan `Deleted` beserta diff JSON kolom ke tabel `AuditLogs`.

---

## 5. Menu-Bound Multi-Level Approval Workflow Engine

Seluruh transaksi yang butuh persetujuan mewarisi `ApprovableEntity<Guid>`:
```text
Draft --[Submit]--> Pending (Step 1..N) --[Approve final step]--> Approved --[Void]--> Void (FINAL)
                         |                                                       
                     [Reject] --> Rejected (FINAL, tidak dapat diubah/diajukan ulang)
```
- Konfigurasi step persetujuan melekat pada `AppMenu` (via **Menu Management** di UI atau seed di `MenuApprovalSteps`).
- Jika `Menu.RequiresApproval == false` atau belum ada step, `ApprovalWorkflowService.SubmitAsync(...)` otomatis meluluskan dokumen ke status `Approved`.
- **Approval Center (`/approvals`)**: `ApprovalHandlers.ActOnApprovalInstanceCommand` memiliki switch polymorphic berdasarkan `EntityName` (`PurchaseRequest`, `HrisEmployeeMovement`, `HrisLeaveRequest`, `HrisOvertimeRequest`, `HrisAttendanceCorrection`, `HrisPayrollRun`, `HrisEmployeeLoan`, `HrisExpenseClaim`, `HrisJobVacancy`, `HrisPerformanceAppraisal`, `HrisTrainingEnrollment`, `HrisBenefitEnrollment`) sehingga menyetujui dari Inbox langsung memicu side-effect bisnis masing-masing modul!

---

## 6. Engine Payroll Indonesia (`IndonesiaPayrollCalculator`)

Terletak di `src/Backend/EnterpriseBase.Infrastructure/Services/IndonesiaPayrollCalculator.cs`:
- **PPh 21 TER (PP 58/2023 & PMK 168/2023)**:
  - `ResolveTerCategory(taxStatus)`: `TK/0, TK/1, K/0 -> A`; `TK/2, TK/3, K/1, K/2 -> B`; `K/3 -> C`.
  - `TaxableGross` = `BasicSalary + FixedAllowances + OvertimePay + BpjsKesEmployer + BpjsJkkEmployer + BpjsJkmEmployer`. (Expense Reimbursements bersifat **non-taxable**).
- **BPJS Kesehatan & Ketenagakerjaan**:
  - Kesehatan: `4%` Co / `1%` Emp (batas upah **Rp 12.000.000**).
  - JKK `0.24%` Co, JKM `0.30%` Co, JHT `3.7%` Co / `2%` Emp, JP `2%` Co / `1%` Emp (batas upah **Rp 10.547.400**).
- **Sinkronisasi Approve & Rollback Void (`HrisPayrollHandlers`)**:
  - **Approve Payroll Run**: Mengunci `TRX_DailyAttendance.IsLockedForPayroll`, menandai `TRX_ExpenseClaim.IsPaidInPayroll = true`, memotong `TRX_EmployeeLoan.RemainingBalance` + menambah `TRX_LoanInstallment`, dan menutup `MST_PayrollPeriod.IsClosed = true`.
  - **Void Payroll Run**: Mengembalikan seluruh 4 efek di atas secara transaksional.

---

## 7. Ringkasan Endpoint REST API (`/api/v1`)

| Prefix Route | Controller | Modul (`ClientModules`) |
| :--- | :--- | :--- |
| `/api/v1/auth` | `AuthController` | Core (Login, Refresh, Logout, `/me`) |
| `/api/v1/users`, `/api/v1/roles`, `/api/v1/menus` | `Users/Roles/MenusController` | `UserManagement`, `RolePermissionManagement`, `MenuManagement` |
| `/api/v1/audit-logs`, `/api/v1/system` | `PlatformControllers` | `AuditTrail`, `SystemSettings` |
| `/api/v1/approvals`, `/api/v1/purchase-requests` | `ApprovalControllers` | `ApprovalWorkflow`, `PurchaseRequests` |
| `/api/v1/hris/references`, `/organization`, `/jobs`, `/employees`, `/movements` | `HrisControllers` | `HrisCore` |
| `/api/v1/hris/time-setup`, `/attendance`, `/overtime`, `/leave` | `HrisTimeLeaveControllers` | `HrisTimeLeave` |
| `/api/v1/hris/payroll-setup`, `/payroll-runs`, `/loans`, `/expenses` | `HrisPayrollControllers` | `HrisPayroll` |
| `/api/v1/hris/recruitment`, `/performance`, `/training`, `/documents` | `HrisTalentControllers` | `HrisTalent` |
| `/api/v1/hris/analytics`, `/benefits` | `HrisPhase5Controllers` | `HrisCore` (`Analytics`) & `HrisPayroll` (`Benefits`) |

---

## 8. Kustomisasi Khusus Klien (Tanpa Fork Repo)

1. **Backend DI & Logic Override**: Buat kelas implementasi `IClientServiceInstaller` pada `src/Backend/EnterpriseBase.Infrastructure/ClientCustomizations/Clients/<ClientCode>/` dengan `ClientCode => "KODE-KLIEN"`.
2. **Backend Custom Endpoint**: Tambahkan controller ber-atribut `[RequiresClientCode("KODE-KLIEN")]` di `src/Backend/EnterpriseBase.WebAPI/ClientCustomizations/<ClientCode>/`.
3. **Frontend View Override**: Letakkan file Vue bernama sama di `src/Frontend/src/clients/<client-code-lowercase>/<ViewName>.vue` — `resolveClientView()` akan otomatis memuat override klien tersebut sebagai pengganti view bawaan.
