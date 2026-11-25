using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Common.Settings;
using EnterpriseBase.Application.Features.Approvals;
using EnterpriseBase.Application.Features.AuditLogs;
using EnterpriseBase.Application.Features.Auth;
using EnterpriseBase.Application.Features.Hris;
using EnterpriseBase.Application.Features.Menus;
using EnterpriseBase.Application.Features.Roles;
using EnterpriseBase.Application.Features.SystemInfo;
using EnterpriseBase.Application.Features.Users;
using EnterpriseBase.Infrastructure.ClientCustomizations;
using EnterpriseBase.Infrastructure.Handlers;
using EnterpriseBase.Infrastructure.Persistence;
using EnterpriseBase.Infrastructure.Persistence.Interceptors;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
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
        services.AddScoped<AuditableEntityInterceptor>();
        services.AddScoped<IClientContext, ClientContext>();
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IClientDashboardEnricher, DefaultClientDashboardEnricher>();
        services.AddScoped<ApprovalWorkflowService>();
        services.AddScoped<DatabaseInitializer>();

        services.AddDbContext<AppDbContext>((sp, options) =>
        {
            var interceptor = sp.GetRequiredService<AuditableEntityInterceptor>();
            options.AddInterceptors(interceptor);

            var provider = clientConfig.Database.Provider.Trim();
            var connStr = clientConfig.Database.ConnectionString;

            if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
            {
                options.UseSqlServer(connStr, sql =>
                {
                    sql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                    sql.EnableRetryOnFailure(maxRetryCount: 3);
                });
            }
            else if (provider.Equals("PostgreSql", StringComparison.OrdinalIgnoreCase))
            {
                options.UseNpgsql(connStr, npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                });
            }
            else if (provider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
            {
                EnsureSqliteDirectory(connStr);
                options.UseSqlite(connStr, sqlite =>
                {
                    sqlite.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName);
                });
            }
            else
            {
                throw new InvalidOperationException($"Unsupported database provider '{provider}'. Supported: SqlServer, PostgreSql, Sqlite.");
            }
        });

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

        // HRIS Phase 1 Handlers
        services.AddScoped<HrisOrgHandlers>();
        services.AddScoped<IQueryHandler<GetHrisLookupsQuery, HrisLookupsDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<IQueryHandler<GetOrganizationOverviewQuery, OrganizationOverviewDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateCompanyCommand, CompanyDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateLegalEntityCommand, LegalEntityDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateBusinessUnitCommand, OrgUnitDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateDivisionCommand, OrgUnitDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateDepartmentCommand, DepartmentDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateSectionCommand, OrgUnitDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateCostCenterCommand, CostCenterDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateWorkLocationCommand, WorkLocationDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<IQueryHandler<GetJobPositionOverviewQuery, JobPositionOverviewDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateJobFamilyCommand, LookupItemDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateJobCommand, JobDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateGradeCommand, GradeDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreateGradeStepCommand, GradeStepDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<CreatePositionCommand, PositionDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<IQueryHandler<GetPositionHierarchyQuery, PositionHierarchyOverviewDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());
        services.AddScoped<ICommandHandler<UpdatePositionHierarchyParentCommand, PositionDto>>(sp => sp.GetRequiredService<HrisOrgHandlers>());

        services.AddScoped<HrisEmployeeHandlers>();
        services.AddScoped<IQueryHandler<GetEmployeesQuery, PagedResponse<EmployeeListItemDto>>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<IQueryHandler<GetEmployee360Query, Employee360Dto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<CreateEmployeeCommand, Employee360Dto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<UpdateEmployeeCoreCommand, Employee360Dto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<UpsertPersonalDetailCommand, PersonalDetailDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<UpsertContactCommand, EmployeeContactDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<AddEmployeeDependentCommand, EmployeeDependentDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<DeleteEmployeeDependentCommand, bool>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<AddEmployeeEducationCommand, EmployeeEducationDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<DeleteEmployeeEducationCommand, bool>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<AddEmployeeExperienceCommand, EmployeeExperienceDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<DeleteEmployeeExperienceCommand, bool>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<DeleteEmployeeCommand, bool>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<IQueryHandler<GetEmployeeMovementsQuery, EmployeeMovementListResultDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<CreateEmployeeMovementCommand, EmployeeMovementItemDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<UpdateEmployeeMovementCommand, EmployeeMovementItemDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<DeleteEmployeeMovementCommand, bool>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<SubmitEmployeeMovementCommand, EmployeeMovementItemDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<ApproveEmployeeMovementCommand, EmployeeMovementItemDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<RejectEmployeeMovementCommand, EmployeeMovementItemDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());
        services.AddScoped<ICommandHandler<VoidEmployeeMovementCommand, EmployeeMovementItemDto>>(sp => sp.GetRequiredService<HrisEmployeeHandlers>());

        // HRIS Phase 2: Time, Attendance, Overtime & Leave Handlers
        services.AddScoped<HrisTimeLeaveHandlers>();
        services.AddScoped<IQueryHandler<GetTimeLeaveSetupQuery, TimeLeaveSetupDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<CreateShiftCommand, ShiftDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<CreateHolidayCommand, HolidayDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<CreateLeaveTypeCommand, LeaveTypeDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<RecordAttendanceClockCommand, DailyAttendanceDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<IQueryHandler<GetDailyAttendanceQuery, PagedResponse<DailyAttendanceDto>>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<IQueryHandler<GetMyTodayAttendanceQuery, MyTodayAttendanceDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<IQueryHandler<GetAttendanceCorrectionsQuery, AttendanceCorrectionListResultDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<CreateAttendanceCorrectionCommand, AttendanceCorrectionItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<DeleteAttendanceCorrectionCommand, bool>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<SubmitAttendanceCorrectionCommand, AttendanceCorrectionItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<ApproveAttendanceCorrectionCommand, AttendanceCorrectionItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<RejectAttendanceCorrectionCommand, AttendanceCorrectionItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<VoidAttendanceCorrectionCommand, AttendanceCorrectionItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<IQueryHandler<GetOvertimeRequestsQuery, OvertimeListResultDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<CreateOvertimeRequestCommand, OvertimeRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<DeleteOvertimeRequestCommand, bool>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<SubmitOvertimeRequestCommand, OvertimeRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<ApproveOvertimeRequestCommand, OvertimeRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<RejectOvertimeRequestCommand, OvertimeRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<VoidOvertimeRequestCommand, OvertimeRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<IQueryHandler<GetLeaveBalancesQuery, IReadOnlyList<LeaveBalanceDto>>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<IQueryHandler<GetLeaveLedgerQuery, IReadOnlyList<LeaveLedgerItemDto>>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<IQueryHandler<GetLeaveRequestsQuery, LeaveRequestListResultDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<CreateLeaveRequestCommand, LeaveRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<DeleteLeaveRequestCommand, bool>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<SubmitLeaveRequestCommand, LeaveRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<ApproveLeaveRequestCommand, LeaveRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<RejectLeaveRequestCommand, LeaveRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());
        services.AddScoped<ICommandHandler<VoidLeaveRequestCommand, LeaveRequestItemDto>>(sp => sp.GetRequiredService<HrisTimeLeaveHandlers>());

        // HRIS Phase 3: Payroll Indonesia (PPh 21 TER, BPJS), Loans & Expenses Handlers
        services.AddScoped<HrisPayrollHandlers>();
        services.AddScoped<IQueryHandler<GetPayrollSetupQuery, PayrollSetupDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<UpsertEmployeeCompensationCommand, EmployeeCompensationDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<CreatePayrollPeriodCommand, PayrollPeriodDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetPayrollRunsQuery, PayrollRunListResultDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetPayrollRunDetailQuery, PayrollRunDetailDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<GeneratePayrollRunCommand, PayrollRunDetailDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<DeletePayrollRunCommand, bool>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<SubmitPayrollRunCommand, PayrollRunDetailDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<ApprovePayrollRunCommand, PayrollRunDetailDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<RejectPayrollRunCommand, PayrollRunDetailDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<VoidPayrollRunCommand, PayrollRunDetailDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetEmployeeLoansQuery, EmployeeLoanListResultDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<CreateEmployeeLoanCommand, EmployeeLoanItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<DeleteEmployeeLoanCommand, bool>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<SubmitEmployeeLoanCommand, EmployeeLoanItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<ApproveEmployeeLoanCommand, EmployeeLoanItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<RejectEmployeeLoanCommand, EmployeeLoanItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<VoidEmployeeLoanCommand, EmployeeLoanItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<IQueryHandler<GetExpenseClaimsQuery, ExpenseClaimListResultDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<CreateExpenseClaimCommand, ExpenseClaimItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<DeleteExpenseClaimCommand, bool>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<SubmitExpenseClaimCommand, ExpenseClaimItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<ApproveExpenseClaimCommand, ExpenseClaimItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<RejectExpenseClaimCommand, ExpenseClaimItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());
        services.AddScoped<ICommandHandler<VoidExpenseClaimCommand, ExpenseClaimItemDto>>(sp => sp.GetRequiredService<HrisPayrollHandlers>());

        // HRIS Phase 4: Recruitment (ATS), Performance & KPI, Training (LMS) & Document Vault
        services.AddScoped<HrisTalentHandlers>();
        services.AddScoped<IQueryHandler<GetRecruitmentOverviewQuery, RecruitmentOverviewDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<CreateJobVacancyCommand, JobVacancyItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<DeleteJobVacancyCommand, bool>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<SubmitJobVacancyCommand, JobVacancyItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<ApproveJobVacancyCommand, JobVacancyItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<RejectJobVacancyCommand, JobVacancyItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<VoidJobVacancyCommand, JobVacancyItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<CreateApplicantCommand, ApplicantItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<MoveApplicantStageCommand, ApplicantItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<ConvertApplicantToEmployeeCommand, ApplicantItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<IQueryHandler<GetPerformanceOverviewQuery, PerformanceOverviewDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<CreateAppraisalCycleCommand, AppraisalCycleDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<CreatePerformanceAppraisalCommand, PerformanceAppraisalItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<DeletePerformanceAppraisalCommand, bool>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<SubmitPerformanceAppraisalCommand, PerformanceAppraisalItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<ApprovePerformanceAppraisalCommand, PerformanceAppraisalItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<RejectPerformanceAppraisalCommand, PerformanceAppraisalItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<VoidPerformanceAppraisalCommand, PerformanceAppraisalItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<IQueryHandler<GetTrainingOverviewQuery, TrainingOverviewDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<CreateTrainingCourseCommand, TrainingCourseDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<CreateTrainingSessionCommand, TrainingSessionDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<CreateTrainingEnrollmentCommand, TrainingEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<CompleteTrainingEnrollmentCommand, TrainingEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<DeleteTrainingEnrollmentCommand, bool>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<SubmitTrainingEnrollmentCommand, TrainingEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<ApproveTrainingEnrollmentCommand, TrainingEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<RejectTrainingEnrollmentCommand, TrainingEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<VoidTrainingEnrollmentCommand, TrainingEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<IQueryHandler<GetDocumentsOverviewQuery, DocumentsOverviewDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<CreateEmployeeDocumentCommand, EmployeeDocumentItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<VerifyEmployeeDocumentCommand, EmployeeDocumentItemDto>>(sp => sp.GetRequiredService<HrisTalentHandlers>());
        services.AddScoped<ICommandHandler<DeleteEmployeeDocumentCommand, bool>>(sp => sp.GetRequiredService<HrisTalentHandlers>());

        // HRIS Phase 5: Executive Analytics, Employee Benefits & Bank Transfer CSV Export
        services.AddScoped<HrisPhase5Handlers>();
        services.AddScoped<IQueryHandler<GetBenefitsOverviewQuery, BenefitsOverviewDto>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());
        services.AddScoped<ICommandHandler<CreateBenefitPlanCommand, BenefitPlanDto>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());
        services.AddScoped<ICommandHandler<CreateBenefitEnrollmentCommand, BenefitEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());
        services.AddScoped<ICommandHandler<DeleteBenefitEnrollmentCommand, bool>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());
        services.AddScoped<ICommandHandler<SubmitBenefitEnrollmentCommand, BenefitEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());
        services.AddScoped<ICommandHandler<ApproveBenefitEnrollmentCommand, BenefitEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());
        services.AddScoped<ICommandHandler<RejectBenefitEnrollmentCommand, BenefitEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());
        services.AddScoped<ICommandHandler<VoidBenefitEnrollmentCommand, BenefitEnrollmentItemDto>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());
        services.AddScoped<IQueryHandler<GetHrisAnalyticsQuery, HrisAnalyticsDto>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());
        services.AddScoped<IQueryHandler<ExportPayrollBankCsvQuery, PayrollCsvExportDto>>(sp => sp.GetRequiredService<HrisPhase5Handlers>());

        // Apply Client-Specific Overrides matching ClientConfiguration:ClientCode
        services.RegisterClientCustomizations(configuration, clientConfig);

        return services;
    }

    private static void EnsureSqliteDirectory(string connectionString)
    {
        var parts = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries);
        var dataSource = parts.FirstOrDefault(p => p.TrimStart().StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase));
        if (dataSource is null) return;

        var path = dataSource.Split('=', 2)[1].Trim();
        if (path.Equals(":memory:", StringComparison.OrdinalIgnoreCase)) return;

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
