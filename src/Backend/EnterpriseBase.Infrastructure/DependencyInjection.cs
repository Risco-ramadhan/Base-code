using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Approvals;
using EnterpriseBase.Application.Features.AuditLogs;
using EnterpriseBase.Application.Features.Auth;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Application.Features.HrisFinance;
using EnterpriseBase.Application.Features.HrisPayroll;
using EnterpriseBase.Application.Features.HrisTime;
using EnterpriseBase.Application.Features.Menus;
using EnterpriseBase.Application.Features.Roles;
using EnterpriseBase.Application.Features.SystemInfo;
using EnterpriseBase.Application.Features.Users;
using EnterpriseBase.Infrastructure.ClientCustomizations;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EnterpriseBase.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        ClientConfigurationOptions clientConfig)
    {
        services.AddScoped<IClientContext, ClientContext>();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IClientDashboardEnricher, DefaultClientDashboardEnricher>();

        // 100% Raw SQL via Dapper + DbUp Migration Infrastructure
        DapperTypeHandlers.EnsureRegistered();
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<IDapperUnitOfWork, DapperUnitOfWork>();
        services.AddScoped<IDapperAuditService, DapperAuditService>();
        services.AddSingleton<DatabaseMigrationRunner>();
        services.AddScoped<ApprovalWorkflowService>();
        services.AddScoped<HrisScopeService>();
        services.AddScoped<ShiftRosterEngine>();
        services.AddScoped<OvertimeCalculationService>();
        services.AddScoped<LeaveLedgerService>();
        services.AddScoped<AttendanceRecalculationService>();
        services.AddScoped<BpjsCalculationService>();
        services.AddScoped<Pph21CalculationService>();
        services.AddSingleton<IFileStorageService, LocalFileStorageService>();
        services.AddScoped<LoanCalculationService>();
        services.AddScoped<DatabaseInitializer>();

        // Register CQRS-lite Handlers
        services.AddScoped<AuthHandlers>();
        services.AddScoped<ICommandHandler<LoginCommand, AuthResponse>>(sp => sp.GetRequiredService<AuthHandlers>());
        services.AddScoped<ICommandHandler<RefreshTokenCommand, AuthResponse>>(sp => sp.GetRequiredService<AuthHandlers>());
        services.AddScoped<ICommandHandler<LogoutCommand, bool>>(sp => sp.GetRequiredService<AuthHandlers>());
        services.AddScoped<IQueryHandler<GetCurrentUserQuery, CurrentUserSessionDto>>(sp => sp.GetRequiredService<AuthHandlers>());

        services.AddScoped<UserHandlers>();
        services.AddScoped<IQueryHandler<GetUsersQuery, PagedResponse<UserListItemDto>>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<IQueryHandler<GetUserByIdQuery, UserListItemDto>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<ICommandHandler<CreateUserCommand, UserListItemDto>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<ICommandHandler<UpdateUserCommand, UserListItemDto>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<ICommandHandler<ToggleUserStatusCommand, UserListItemDto>>(sp => sp.GetRequiredService<UserHandlers>());
        services.AddScoped<ICommandHandler<DeleteUserCommand, bool>>(sp => sp.GetRequiredService<UserHandlers>());

        services.AddScoped<RoleHandlers>();
        services.AddScoped<IQueryHandler<GetRolesQuery, IReadOnlyList<RoleSummaryDto>>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<IQueryHandler<GetRoleDetailQuery, RoleDetailDto>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<IQueryHandler<GetPermissionCatalogQuery, IReadOnlyList<PermissionGroupDto>>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<ICommandHandler<CreateRoleCommand, RoleDetailDto>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<ICommandHandler<UpdateRoleCommand, RoleDetailDto>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<ICommandHandler<UpdateRoleAccessCommand, RoleDetailDto>>(sp => sp.GetRequiredService<RoleHandlers>());
        services.AddScoped<ICommandHandler<DeleteRoleCommand, bool>>(sp => sp.GetRequiredService<RoleHandlers>());

        services.AddScoped<MenuHandlers>();
        services.AddScoped<IQueryHandler<GetAllMenusQuery, IReadOnlyList<MenuManageDto>>>(sp => sp.GetRequiredService<MenuHandlers>());
        services.AddScoped<ICommandHandler<CreateMenuCommand, MenuManageDto>>(sp => sp.GetRequiredService<MenuHandlers>());
        services.AddScoped<ICommandHandler<UpdateMenuCommand, MenuManageDto>>(sp => sp.GetRequiredService<MenuHandlers>());
        services.AddScoped<ICommandHandler<DeleteMenuCommand, bool>>(sp => sp.GetRequiredService<MenuHandlers>());

        services.AddScoped<AuditAndSystemHandlers>();
        services.AddScoped<IQueryHandler<GetAuditLogsQuery, PagedResponse<AuditLogItemDto>>>(sp => sp.GetRequiredService<AuditAndSystemHandlers>());
        services.AddScoped<IQueryHandler<GetPublicClientInfoQuery, PublicClientInfoDto>>(sp => sp.GetRequiredService<AuditAndSystemHandlers>());
        services.AddScoped<IQueryHandler<GetServerDetailsQuery, PublicClientInfoDto>>(sp => sp.GetRequiredService<AuditAndSystemHandlers>());
        services.AddScoped<IQueryHandler<GetDashboardStatsQuery, DashboardStatsDto>>(sp => sp.GetRequiredService<AuditAndSystemHandlers>());

        services.AddScoped<ApprovalHandlers>();
        services.AddScoped<IQueryHandler<GetMenuApprovalRuleQuery, MenuApprovalRuleDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<SaveMenuApprovalRuleCommand, MenuApprovalRuleDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<IQueryHandler<GetApprovalInboxQuery, PagedResponse<ApprovalInboxItemDto>>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<IQueryHandler<GetApprovalInstanceDetailQuery, ApprovalInstanceDetailDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<ActOnApprovalInstanceCommand, ApprovalInstanceDetailDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<IQueryHandler<GetPurchaseRequestsQuery, PurchaseRequestListResultDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<CreatePurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<UpdatePurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<DeletePurchaseRequestCommand, bool>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<SubmitPurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<ApprovePurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<RejectPurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());
        services.AddScoped<ICommandHandler<VoidPurchaseRequestCommand, PurchaseRequestItemDto>>(sp => sp.GetRequiredService<ApprovalHandlers>());

        // HRIS Phase 1 Core Handlers
        services.AddScoped<HrisOrganizationHandlers>();
        services.AddScoped<IQueryHandler<GetLegalEntitiesQuery, IReadOnlyList<LegalEntityDto>>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<CreateLegalEntityCommand, LegalEntityDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<UpdateLegalEntityCommand, LegalEntityDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<DeleteLegalEntityCommand, bool>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<IQueryHandler<GetWorkLocationsQuery, IReadOnlyList<WorkLocationDto>>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<CreateWorkLocationCommand, WorkLocationDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<UpdateWorkLocationCommand, WorkLocationDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<DeleteWorkLocationCommand, bool>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<IQueryHandler<GetOrgUnitTypesQuery, IReadOnlyList<OrgUnitTypeDto>>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<CreateOrgUnitTypeCommand, OrgUnitTypeDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<UpdateOrgUnitTypeCommand, OrgUnitTypeDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<DeleteOrgUnitTypeCommand, bool>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<IQueryHandler<GetOrgUnitsQuery, IReadOnlyList<OrgUnitDto>>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<CreateOrgUnitCommand, OrgUnitDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<UpdateOrgUnitCommand, OrgUnitDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<DeleteOrgUnitCommand, bool>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<IQueryHandler<GetJobGradesQuery, IReadOnlyList<JobGradeDto>>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<CreateJobGradeCommand, JobGradeDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<UpdateJobGradeCommand, JobGradeDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<DeleteJobGradeCommand, bool>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<IQueryHandler<GetJobPositionsQuery, IReadOnlyList<JobPositionDto>>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<CreateJobPositionCommand, JobPositionDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<UpdateJobPositionCommand, JobPositionDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<DeleteJobPositionCommand, bool>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<IQueryHandler<GetCustomFieldDefinitionsQuery, IReadOnlyList<CustomFieldDefinitionDto>>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<CreateCustomFieldDefinitionCommand, CustomFieldDefinitionDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<UpdateCustomFieldDefinitionCommand, CustomFieldDefinitionDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<DeleteCustomFieldDefinitionCommand, bool>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<IQueryHandler<GetApprovalDelegationsQuery, IReadOnlyList<ApprovalDelegationDto>>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<CreateApprovalDelegationCommand, ApprovalDelegationDto>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());
        services.AddScoped<ICommandHandler<DeleteApprovalDelegationCommand, bool>>(sp => sp.GetRequiredService<HrisOrganizationHandlers>());

        services.AddScoped<HrisEmployeeHandlers>();
        services.AddScoped<IQueryHandler<GetEmployeesQuery, EmployeeListResultDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<IQueryHandler<GetEmployeeDetailQuery, EmployeeDetailDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<IQueryHandler<GetMyEmployeeProfileQuery, EmployeeDetailDto?>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<CreateEmployeeCommand, EmployeeDetailDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<UpdateEmployeeCommand, EmployeeDetailDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<DeleteEmployeeCommand, bool>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<RecordEmployeeAssignmentCommand, EmployeeAssignmentDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<CreateEmployeeContractCommand, EmployeeContractDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<UpdateEmployeeContractCommand, EmployeeContractDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<IQueryHandler<GetExpiringContractsQuery, IReadOnlyList<ExpiringContractDto>>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());

        // HRIS Phase 2 Time, Roster, Hybrid Attendance, Leave Ledger & Overtime Handlers
        services.AddScoped<HrisTimeHandlers>();
        services.AddScoped<IQueryHandler<GetShiftDefinitionsQuery, IReadOnlyList<ShiftDefinitionDto>>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<SaveShiftDefinitionCommand, ShiftDefinitionDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<DeleteShiftDefinitionCommand, bool>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<IQueryHandler<GetWorkSchedulesQuery, IReadOnlyList<WorkScheduleDto>>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<SaveWorkScheduleCommand, WorkScheduleDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<AssignEmployeeScheduleCommand, bool>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<SaveRosterOverrideCommand, bool>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<IQueryHandler<GetRosterMatrixQuery, IReadOnlyList<RosterEmployeeRowDto>>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<IQueryHandler<GetHolidaysQuery, IReadOnlyList<HolidayDto>>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<CreateHolidayCommand, HolidayDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<DeleteHolidayCommand, bool>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<IQueryHandler<GetAttendanceDevicesQuery, IReadOnlyList<AttendanceDeviceDto>>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<CreateAttendanceDeviceCommand, AttendanceDeviceCreatedDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<RotateDeviceKeyCommand, AttendanceDeviceCreatedDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<DeleteAttendanceDeviceCommand, bool>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<MobilePunchCommand, PunchIngestResultDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<MobileBatchSyncCommand, IReadOnlyList<PunchIngestResultDto>>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<DeviceIngestCommand, IReadOnlyList<PunchIngestResultDto>>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<DeviceHeartbeatCommand, bool>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<IQueryHandler<GetRawLogsQuery, PagedResponse<RawLogItemDto>>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<IQueryHandler<GetDailySummariesQuery, DailyAttendanceListResultDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<RecalculateAttendanceCommand, int>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<LockAttendancePeriodCommand, int>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<IQueryHandler<GetDailyInspectorQuery, DailyInspectorDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<IQueryHandler<GetAttendanceCorrectionsQuery, PagedResponse<AttendanceCorrectionDto>>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<CreateAttendanceCorrectionCommand, AttendanceCorrectionDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<SubmitAttendanceCorrectionCommand, AttendanceCorrectionDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());
        services.AddScoped<ICommandHandler<ActOnAttendanceCorrectionCommand, AttendanceCorrectionDto>>(sp => sp.GetRequiredService<HrisTimeHandlers>());

        services.AddScoped<HrisLeaveOvertimeHandlers>();
        services.AddScoped<IQueryHandler<GetLeaveTypesQuery, IReadOnlyList<LeaveTypeDto>>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<SaveLeaveTypeCommand, LeaveTypeDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<IQueryHandler<GetLeavePoliciesQuery, IReadOnlyList<LeavePolicyDto>>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<SaveLeavePolicyCommand, LeavePolicyDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<IQueryHandler<GetLeaveBalancesQuery, IReadOnlyList<LeaveBalanceDto>>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<IQueryHandler<GetLeaveLedgerQuery, IReadOnlyList<LeaveLedgerEntryDto>>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<PostLeaveAdjustmentCommand, LeaveLedgerEntryDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<RunLeaveAccrualCommand, int>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<IQueryHandler<GetLeaveRequestsQuery, PagedResponse<LeaveRequestDto>>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<CreateLeaveRequestCommand, LeaveRequestDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<SubmitLeaveRequestCommand, LeaveRequestDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<ActOnLeaveRequestCommand, LeaveRequestDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<VoidLeaveRequestCommand, LeaveRequestDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<IQueryHandler<GetOvertimePoliciesQuery, IReadOnlyList<OvertimePolicyDto>>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<SaveOvertimePolicyCommand, OvertimePolicyDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<IQueryHandler<GetOvertimeRequestsQuery, PagedResponse<OvertimeRequestDto>>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<CreateOvertimeRequestCommand, OvertimeRequestDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<SubmitOvertimeRequestCommand, OvertimeRequestDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<ActOnOvertimeRequestCommand, OvertimeRequestDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());
        services.AddScoped<ICommandHandler<VoidOvertimeRequestCommand, OvertimeRequestDto>>(sp => sp.GetRequiredService<HrisLeaveOvertimeHandlers>());

        // HRIS Phase 3 Flexible Payroll & Indonesia Statutory Compliance Handlers
        services.AddScoped<HrisPayrollHandlers>();
        services.AddScoped<IQueryHandler<GetSalaryComponentsQuery, IReadOnlyList<SalaryComponentDto>>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<SaveSalaryComponentCommand, SalaryComponentDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<DeleteSalaryComponentCommand, bool>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<PreviewFormulaQuery, FormulaPreviewResultDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetStatutoryRulesQuery, IReadOnlyList<StatutoryRuleVersionDto>>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<SaveStatutoryRuleCommand, StatutoryRuleVersionDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<SimulatePph21Query, Pph21SimulationResultDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetEmployeeCompensationsQuery, IReadOnlyList<EmployeeCompensationSummaryDto>>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetEmployeeCompensationHistoryQuery, IReadOnlyList<EmployeeCompensationDetailDto>>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<SaveEmployeeCompensationCommand, EmployeeCompensationDetailDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetRecurringAdjustmentsQuery, IReadOnlyList<RecurringAdjustmentDto>>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<CreateRecurringAdjustmentCommand, RecurringAdjustmentDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<DeleteRecurringAdjustmentCommand, bool>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetPayrollPeriodsQuery, IReadOnlyList<PayrollPeriodDto>>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<SavePayrollPeriodCommand, PayrollPeriodDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetPayrollRunsQuery, IReadOnlyList<PayrollRunDto>>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetPayrollRunDetailQuery, PayrollRunDetailDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<CreatePayrollRunCommand, PayrollRunDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<CalculatePayrollRunCommand, PayrollRunDetailDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<AddAdHocInputCommand, AdHocInputDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<DeleteAdHocInputCommand, bool>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<SubmitPayrollRunCommand, PayrollRunDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<ActOnPayrollRunCommand, PayrollRunDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<LockPayrollRunCommand, PayrollRunDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<VoidPayrollRunCommand, PayrollRunDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetMyPayslipsQuery, IReadOnlyList<MyPayslipSummaryDto>>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetPayslipDetailQuery, PayrollRunItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetPayslipHtmlQuery, string>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetBankExportTemplatesQuery, IReadOnlyList<BankExportTemplateDto>>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<ExportBankCsvQuery, CsvExportFileDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<ExportCoretaxCsvQuery, CsvExportFileDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<ExportGlCsvQuery, CsvExportFileDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());

        // HRIS Phase 4 Wave 4.1: Secure Files, Reimbursement & Employee Loans Handlers
        services.AddScoped<HrisFinanceHandlers>();
        services.AddScoped<ICommandHandler<UploadFileCommand, StoredFileDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<DownloadFileQuery, StoredFileDownloadDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<GetReimbursementTypesQuery, IReadOnlyList<ReimbursementTypeDto>>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<SaveReimbursementTypeCommand, ReimbursementTypeDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<GetReimbursementPoliciesQuery, IReadOnlyList<ReimbursementPolicyDto>>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<SaveReimbursementPolicyCommand, ReimbursementPolicyDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<GetReimbursementQuotasQuery, IReadOnlyList<ReimbursementQuotaDto>>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<GetReimbursementClaimsQuery, IReadOnlyList<ReimbursementClaimDto>>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<GetReimbursementClaimDetailQuery, ReimbursementClaimDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<CreateReimbursementClaimCommand, ReimbursementClaimDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<SubmitReimbursementClaimCommand, ReimbursementClaimDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<ActOnReimbursementClaimCommand, ReimbursementClaimDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<VoidReimbursementClaimCommand, ReimbursementClaimDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<QueueClaimToPayrollCommand, ReimbursementClaimDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<MarkClaimsPaidCommand, int>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<ExportReimbursementBankCsvQuery, FinanceCsvExportDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<GetLoanPoliciesQuery, IReadOnlyList<LoanPolicyDto>>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<SaveLoanPolicyCommand, LoanPolicyDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<SimulateLoanQuery, LoanSimulationDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<GetEmployeeLoansQuery, IReadOnlyList<EmployeeLoanDto>>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<IQueryHandler<GetEmployeeLoanDetailQuery, EmployeeLoanDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<CreateEmployeeLoanCommand, EmployeeLoanDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<SubmitEmployeeLoanCommand, EmployeeLoanDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<ActOnEmployeeLoanCommand, EmployeeLoanDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<DisburseEmployeeLoanCommand, EmployeeLoanDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<VoidEmployeeLoanCommand, EmployeeLoanDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<SkipLoanInstallmentCommand, EmployeeLoanDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());
        services.AddScoped<ICommandHandler<EarlySettleLoanCommand, EmployeeLoanDetailDto>>(sp => sp.GetRequiredService<HrisFinanceHandlers>());

        // Apply Client-Specific Overrides matching ClientConfiguration:ClientCode
        services.RegisterClientCustomizations(configuration, clientConfig);

        return services;
    }
}
