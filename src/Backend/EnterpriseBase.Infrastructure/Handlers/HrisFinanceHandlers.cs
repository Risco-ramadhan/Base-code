using System.Data;
using System.Globalization;
using System.Text;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.HrisFinance;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisFinanceHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService,
    IClientContext clientContext,
    HrisScopeService scopeService,
    IFileStorageService fileStorage,
    LoanCalculationService loanCalc,
    ApprovalWorkflowService workflowService) :
    ICommandHandler<UploadFileCommand, StoredFileDto>,
    IQueryHandler<DownloadFileQuery, StoredFileDownloadDto>,
    IQueryHandler<GetReimbursementTypesQuery, IReadOnlyList<ReimbursementTypeDto>>,
    ICommandHandler<SaveReimbursementTypeCommand, ReimbursementTypeDto>,
    IQueryHandler<GetReimbursementPoliciesQuery, IReadOnlyList<ReimbursementPolicyDto>>,
    ICommandHandler<SaveReimbursementPolicyCommand, ReimbursementPolicyDto>,
    IQueryHandler<GetReimbursementQuotasQuery, IReadOnlyList<ReimbursementQuotaDto>>,
    IQueryHandler<GetReimbursementClaimsQuery, IReadOnlyList<ReimbursementClaimDto>>,
    IQueryHandler<GetReimbursementClaimDetailQuery, ReimbursementClaimDetailDto>,
    ICommandHandler<CreateReimbursementClaimCommand, ReimbursementClaimDetailDto>,
    ICommandHandler<SubmitReimbursementClaimCommand, ReimbursementClaimDetailDto>,
    ICommandHandler<ActOnReimbursementClaimCommand, ReimbursementClaimDetailDto>,
    ICommandHandler<VoidReimbursementClaimCommand, ReimbursementClaimDetailDto>,
    ICommandHandler<QueueClaimToPayrollCommand, ReimbursementClaimDto>,
    ICommandHandler<MarkClaimsPaidCommand, int>,
    IQueryHandler<ExportReimbursementBankCsvQuery, FinanceCsvExportDto>,
    IQueryHandler<GetLoanPoliciesQuery, IReadOnlyList<LoanPolicyDto>>,
    ICommandHandler<SaveLoanPolicyCommand, LoanPolicyDto>,
    IQueryHandler<SimulateLoanQuery, LoanSimulationDto>,
    IQueryHandler<GetEmployeeLoansQuery, IReadOnlyList<EmployeeLoanDto>>,
    IQueryHandler<GetEmployeeLoanDetailQuery, EmployeeLoanDetailDto>,
    ICommandHandler<CreateEmployeeLoanCommand, EmployeeLoanDetailDto>,
    ICommandHandler<SubmitEmployeeLoanCommand, EmployeeLoanDetailDto>,
    ICommandHandler<ActOnEmployeeLoanCommand, EmployeeLoanDetailDto>,
    ICommandHandler<DisburseEmployeeLoanCommand, EmployeeLoanDetailDto>,
    ICommandHandler<VoidEmployeeLoanCommand, EmployeeLoanDetailDto>,
    ICommandHandler<SkipLoanInstallmentCommand, EmployeeLoanDetailDto>,
    ICommandHandler<EarlySettleLoanCommand, EmployeeLoanDetailDto>
{
    public const string ReimbursementMenuCode = "HRIS_REIMBURSEMENT_CLAIMS";
    public const string LoanMenuCode = "HRIS_LOAN_REQUESTS";

    // =========================================================================
    // 1. Secure Auth-Gated File Storage
    // =========================================================================
    public async Task<StoredFileDto> HandleAsync(UploadFileCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var scopeCtx = await scopeService.ResolveScopeAsync(scope.Connection, scope.Transaction, ct);
        var ownerEmpId = cmd.OwnerEmployeeId ?? scopeCtx.EmployeeId;

        var (key, hash, safeMime) = await fileStorage.SaveAsync(
            clientContext.ClientCode, cmd.OriginalFileName, cmd.ContentType, cmd.Content, ct);

        var entity = new HrisStoredFile
        {
            Id = Guid.NewGuid(),
            ClientCode = clientContext.ClientCode,
            EntityType = string.IsNullOrWhiteSpace(cmd.EntityType) ? "ReimbursementReceipt" : cmd.EntityType.Trim(),
            OwnerEmployeeId = ownerEmpId,
            OriginalFileName = Path.GetFileName(cmd.OriginalFileName),
            ContentType = safeMime,
            FileSizeBytes = cmd.Content.LongLength,
            Sha256Hash = hash,
            StorageProvider = "LocalDisk",
            StorageKey = key,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisStoredFiles
                (Id, ClientCode, EntityType, OwnerEmployeeId, OriginalFileName, ContentType, FileSizeBytes,
                 Sha256Hash, StorageProvider, StorageKey, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @ClientCode, @EntityType, @OwnerEmployeeId, @OriginalFileName, @ContentType, @FileSizeBytes,
                 @Sha256Hash, @StorageProvider, @StorageKey, @CreatedAt, @CreatedBy, 0);
            """, entity, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return new StoredFileDto(entity.Id, entity.EntityType, entity.OwnerEmployeeId, entity.OriginalFileName,
            entity.ContentType, entity.FileSizeBytes, entity.Sha256Hash, entity.CreatedAt);
    }

    public async Task<StoredFileDownloadDto> HandleAsync(DownloadFileQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var file = await lease.Connection.QueryFirstOrDefaultAsync<HrisStoredFile>(new CommandDefinition(
            "SELECT * FROM HrisStoredFiles WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = query.FileId }, cancellationToken: ct))
            ?? throw new NotFoundException("File not found.");

        var scopeCtx = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        if (!scopeCtx.IsSuperAdmin && scopeCtx.EffectiveScope != RoleDataScopes.All &&
            file.OwnerEmployeeId.HasValue && scopeCtx.EmployeeId != file.OwnerEmployeeId)
        {
            var ownerCtx = await lease.Connection.QueryFirstOrDefaultAsync<EmpAccessRow>(new CommandDefinition("""
                SELECT a.LegalEntityId, ou.HierarchyPath, a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
                FROM HrisEmployees e
                LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.IsDeleted = 0 AND a.EffectiveTo IS NULL
                LEFT JOIN HrisOrgUnits ou ON ou.Id = a.OrgUnitId
                WHERE e.Id = @EmpId;
                """, new { EmpId = file.OwnerEmployeeId.Value }, cancellationToken: ct));

            if (!scopeService.CanAccessEmployee(scopeCtx, file.OwnerEmployeeId.Value,
                    ownerCtx?.LegalEntityId, ownerCtx?.HierarchyPath, ownerCtx?.DirectManagerEmployeeId, ownerCtx?.MatrixManagerEmployeeId))
                throw new ForbiddenException("You do not have permission to access this file.");
        }

        var bytes = await fileStorage.ReadAsync(file.StorageKey, ct);
        return new StoredFileDownloadDto(file.OriginalFileName, file.ContentType, bytes);
    }

    // =========================================================================
    // 2. Reimbursement Types, Policies & Real-Time Quotas
    // =========================================================================
    public async Task<IReadOnlyList<ReimbursementTypeDto>> HandleAsync(GetReimbursementTypesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<HrisReimbursementType>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementTypes WHERE IsDeleted = 0 ORDER BY Name ASC;", cancellationToken: ct));
        return rows.Select(MapRmbType).ToList();
    }

    public async Task<ReimbursementTypeDto> HandleAsync(SaveReimbursementTypeCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Reimbursement type Code and Name are required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var code = cmd.Code.Trim().ToUpperInvariant();
        var now = DateTime.UtcNow;

        if (!cmd.Id.HasValue)
        {
            var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM HrisReimbursementTypes WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
                new { Code = code }, scope.Transaction, cancellationToken: ct));
            if (dup > 0) throw new ConflictException($"Reimbursement code '{code}' already exists.");

            var ent = new HrisReimbursementType
            {
                Id = Guid.NewGuid(), Code = code, Name = cmd.Name.Trim(),
                LimitPeriod = cmd.LimitPeriod, DefaultLimitAmount = cmd.DefaultLimitAmount,
                RequiresReceipt = cmd.RequiresReceipt, MaxBackdateDays = Math.Max(0, cmd.MaxBackdateDays),
                DisbursementMode = cmd.DisbursementMode, SalaryComponentId = cmd.SalaryComponentId,
                IsTaxablePph21 = cmd.IsTaxablePph21, IsActive = cmd.IsActive,
                CreatedAt = now, CreatedBy = auditService.CurrentActor
            };
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisReimbursementTypes
                    (Id, Code, Name, LimitPeriod, DefaultLimitAmount, RequiresReceipt, MaxBackdateDays,
                     DisbursementMode, SalaryComponentId, IsTaxablePph21, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @LimitPeriod, @DefaultLimitAmount, @RequiresReceipt, @MaxBackdateDays,
                     @DisbursementMode, @SalaryComponentId, @IsTaxablePph21, @IsActive, @CreatedAt, @CreatedBy, 0);
                """, ent, scope.Transaction, cancellationToken: ct));
            await scope.CommitAsync(ct);
            return MapRmbType(ent);
        }

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisReimbursementTypes
            SET Name = @Name, LimitPeriod = @LimitPeriod, DefaultLimitAmount = @DefaultLimitAmount,
                RequiresReceipt = @RequiresReceipt, MaxBackdateDays = @MaxBackdateDays,
                DisbursementMode = @DisbursementMode, SalaryComponentId = @SalaryComponentId,
                IsTaxablePph21 = @IsTaxablePph21, IsActive = @IsActive, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id AND IsDeleted = 0;
            """,
            new
            {
                cmd.Id, Name = cmd.Name.Trim(), cmd.LimitPeriod, cmd.DefaultLimitAmount,
                cmd.RequiresReceipt, MaxBackdateDays = Math.Max(0, cmd.MaxBackdateDays),
                cmd.DisbursementMode, cmd.SalaryComponentId, cmd.IsTaxablePph21, cmd.IsActive,
                Now = now, Actor = auditService.CurrentActor
            }, scope.Transaction, cancellationToken: ct));
        var updated = await scope.Connection.QueryFirstOrDefaultAsync<HrisReimbursementType>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementTypes WHERE Id = @Id;", new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Reimbursement type not found.");
        await scope.CommitAsync(ct);
        return MapRmbType(updated);
    }

    public async Task<IReadOnlyList<ReimbursementPolicyDto>> HandleAsync(GetReimbursementPoliciesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<RmbPolicyRow>(new CommandDefinition("""
            SELECT p.*, t.Name AS TypeName, g.Name AS JobGradeName
            FROM HrisReimbursementPolicies p
            INNER JOIN HrisReimbursementTypes t ON t.Id = p.ReimbursementTypeId
            LEFT JOIN HrisJobGrades g ON g.Id = p.JobGradeId
            WHERE p.IsDeleted = 0 AND (@TypeId IS NULL OR p.ReimbursementTypeId = @TypeId)
            ORDER BY t.Name ASC, p.LimitAmount DESC;
            """, new { TypeId = query.ReimbursementTypeId }, cancellationToken: ct));
        return rows.Select(p => new ReimbursementPolicyDto(
            p.Id, p.ReimbursementTypeId, p.TypeName, p.JobGradeId, p.JobGradeName,
            p.EmploymentType, p.LimitAmount, p.MinTenureMonths, p.IsActive)).ToList();
    }

    public async Task<ReimbursementPolicyDto> HandleAsync(SaveReimbursementPolicyCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var id = cmd.Id ?? Guid.NewGuid();
        if (!cmd.Id.HasValue)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisReimbursementPolicies
                    (Id, ReimbursementTypeId, JobGradeId, EmploymentType, LimitAmount, MinTenureMonths, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @TypeId, @GradeId, @EmpType, @Limit, @MinTenure, @IsActive, @Now, @Actor, 0);
                """,
                new { Id = id, TypeId = cmd.ReimbursementTypeId, GradeId = cmd.JobGradeId, EmpType = cmd.EmploymentType, Limit = cmd.LimitAmount, MinTenure = cmd.MinTenureMonths, cmd.IsActive, Now = DateTime.UtcNow, Actor = auditService.CurrentActor },
                scope.Transaction, cancellationToken: ct));
        }
        else
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisReimbursementPolicies
                SET JobGradeId = @GradeId, EmploymentType = @EmpType, LimitAmount = @Limit,
                    MinTenureMonths = @MinTenure, IsActive = @IsActive, UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @Id AND IsDeleted = 0;
                """,
                new { Id = id, GradeId = cmd.JobGradeId, EmpType = cmd.EmploymentType, Limit = cmd.LimitAmount, MinTenure = cmd.MinTenureMonths, cmd.IsActive, Now = DateTime.UtcNow, Actor = auditService.CurrentActor },
                scope.Transaction, cancellationToken: ct));
        }
        await scope.CommitAsync(ct);
        var all = await HandleAsync(new GetReimbursementPoliciesQuery(cmd.ReimbursementTypeId), ct);
        return all.First(p => p.Id == id);
    }

    public async Task<IReadOnlyList<ReimbursementQuotaDto>> HandleAsync(GetReimbursementQuotasQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var scopeCtx = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        var empId = query.EmployeeId ?? scopeCtx.EmployeeId;
        if (!empId.HasValue) return [];

        var emp = await lease.Connection.QueryFirstOrDefaultAsync<EmpMetaRow>(new CommandDefinition("""
            SELECT e.Id, e.EmploymentType, e.JoinDate, a.JobGradeId
            FROM HrisEmployees e
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.IsDeleted = 0 AND a.EffectiveTo IS NULL
            WHERE e.Id = @EmpId AND e.IsDeleted = 0;
            """, new { EmpId = empId.Value }, cancellationToken: ct));
        if (emp is null) return [];

        var types = (await lease.Connection.QueryAsync<HrisReimbursementType>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementTypes WHERE IsDeleted = 0 AND IsActive = 1 ORDER BY Name ASC;", cancellationToken: ct))).ToList();
        var policies = (await lease.Connection.QueryAsync<HrisReimbursementPolicy>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementPolicies WHERE IsDeleted = 0 AND IsActive = 1;", cancellationToken: ct))).ToList();

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var result = new List<ReimbursementQuotaDto>(types.Count);

        foreach (var t in types)
        {
            var (limit, _) = ReimbursementPolicyHelper.ResolveEffectiveLimit(t, policies, emp.JobGradeId, emp.EmploymentType);
            var (wStart, wEnd) = ReimbursementPolicyHelper.GetQuotaWindow(t.LimitPeriod, today);

            var used = t.LimitPeriod is "PerClaim" or "Unlimited" ? 0m :
                await lease.Connection.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
                    SELECT SUM(TotalApprovedAmount) FROM HrisReimbursementClaims
                    WHERE EmployeeId = @EmpId AND ReimbursementTypeId = @TypeId AND ApprovalStatus = @Approved
                      AND IsDeleted = 0 AND ClaimDate >= @Start AND ClaimDate <= @End;
                    """, new { EmpId = empId.Value, TypeId = t.Id, Approved = (int)ApprovalStatus.Approved, Start = wStart, End = wEnd }, cancellationToken: ct)) ?? 0m;

            var pending = t.LimitPeriod is "PerClaim" or "Unlimited" ? 0m :
                await lease.Connection.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
                    SELECT SUM(TotalClaimedAmount) FROM HrisReimbursementClaims
                    WHERE EmployeeId = @EmpId AND ReimbursementTypeId = @TypeId AND ApprovalStatus = @Pending
                      AND IsDeleted = 0 AND ClaimDate >= @Start AND ClaimDate <= @End;
                    """, new { EmpId = empId.Value, TypeId = t.Id, Pending = (int)ApprovalStatus.Pending, Start = wStart, End = wEnd }, cancellationToken: ct)) ?? 0m;

            var remaining = t.LimitPeriod == "Unlimited" ? 0m : Math.Max(0m, limit - used - pending);
            result.Add(new ReimbursementQuotaDto(empId.Value, t.Id, t.Code, t.Name, t.LimitPeriod, t.DisbursementMode, t.RequiresReceipt, limit, used, pending, remaining));
        }

        return result;
    }

    // =========================================================================
    // 3. Reimbursement Claims Lifecycle, Partial Approval & Settlement
    // =========================================================================
    public async Task<IReadOnlyList<ReimbursementClaimDto>> HandleAsync(GetReimbursementClaimsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var scopeCtx = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);

        var rows = (await lease.Connection.QueryAsync<RmbClaimRow>(new CommandDefinition("""
            SELECT c.*, e.EmployeeNumber, e.FullName AS EmployeeName, t.Code AS TypeCode, t.Name AS TypeName,
                   a.LegalEntityId, ou.HierarchyPath, a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisReimbursementClaims c
            INNER JOIN HrisEmployees e ON e.Id = c.EmployeeId
            INNER JOIN HrisReimbursementTypes t ON t.Id = c.ReimbursementTypeId
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.IsDeleted = 0 AND a.EffectiveTo IS NULL
            LEFT JOIN HrisOrgUnits ou ON ou.Id = a.OrgUnitId
            WHERE c.IsDeleted = 0
              AND (@Status IS NULL OR c.ApprovalStatus = @Status)
              AND (@EmpId IS NULL OR c.EmployeeId = @EmpId)
            ORDER BY c.CreatedAt DESC;
            """, new { Status = query.Status.HasValue ? (int?)query.Status.Value : null, EmpId = query.EmployeeId }, cancellationToken: ct))).ToList();

        var instIds = rows.Where(r => r.ApprovalInstanceId.HasValue && r.ApprovalStatus == ApprovalStatus.Pending)
            .Select(r => r.ApprovalInstanceId!.Value).ToList();
        var canMap = await workflowService.ComputeCanApproveMapAsync(lease.Connection, null, actor, instIds, ct);

        return rows
            .Where(r => scopeService.CanAccessEmployee(scopeCtx, r.EmployeeId, r.LegalEntityId, r.HierarchyPath, r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId)
                        || (r.ApprovalInstanceId.HasValue && canMap.GetValueOrDefault(r.ApprovalInstanceId.Value)))
            .Select(r => MapClaimDto(r, r.ApprovalInstanceId.HasValue && canMap.GetValueOrDefault(r.ApprovalInstanceId.Value)))
            .ToList();
    }

    public async Task<ReimbursementClaimDetailDto> HandleAsync(GetReimbursementClaimDetailQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var row = await lease.Connection.QueryFirstOrDefaultAsync<RmbClaimRow>(new CommandDefinition("""
            SELECT c.*, e.EmployeeNumber, e.FullName AS EmployeeName, t.Code AS TypeCode, t.Name AS TypeName
            FROM HrisReimbursementClaims c
            INNER JOIN HrisEmployees e ON e.Id = c.EmployeeId
            INNER JOIN HrisReimbursementTypes t ON t.Id = c.ReimbursementTypeId
            WHERE c.Id = @Id AND c.IsDeleted = 0;
            """, new { Id = query.ClaimId }, cancellationToken: ct))
            ?? throw new NotFoundException("Reimbursement claim not found.");

        var items = (await lease.Connection.QueryAsync<HrisReimbursementClaimItem>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementClaimItems WHERE ClaimId = @ClaimId ORDER BY TransactionDate ASC;",
            new { ClaimId = query.ClaimId }, cancellationToken: ct))).ToList();

        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);
        var canAct = false;
        if (row.ApprovalInstanceId.HasValue && row.ApprovalStatus == ApprovalStatus.Pending)
        {
            var canMap = await workflowService.ComputeCanApproveMapAsync(lease.Connection, null, actor, [row.ApprovalInstanceId.Value], ct);
            canAct = canMap.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }

        return new ReimbursementClaimDetailDto(
            MapClaimDto(row, canAct),
            items.Select(i => new ReimbursementClaimItemDto(
                i.Id, i.TransactionDate, i.MerchantName, i.ReceiptNumber, i.Description,
                i.ClaimedAmount, i.ApprovedAmount, i.ReceiptFileId, i.ReviewerRemarks)).ToList());
    }

    public async Task<ReimbursementClaimDetailDto> HandleAsync(CreateReimbursementClaimCommand cmd, CancellationToken ct = default)
    {
        if (cmd.Items is null || cmd.Items.Count == 0)
            throw new ValidationException("At least one receipt item is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var conn = scope.Connection;
        var tx = scope.Transaction;

        var scopeCtx = await scopeService.ResolveScopeAsync(conn, tx, ct);
        var empId = cmd.EmployeeId ?? scopeCtx.EmployeeId
            ?? throw new ValidationException("Current user is not linked to an employee profile.");

        var emp = await conn.QueryFirstOrDefaultAsync<EmpMetaRow>(new CommandDefinition("""
            SELECT e.Id, e.EmploymentType, e.JoinDate, a.JobGradeId
            FROM HrisEmployees e
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.IsDeleted = 0 AND a.EffectiveTo IS NULL
            WHERE e.Id = @EmpId AND e.IsDeleted = 0;
            """, new { EmpId = empId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");

        var rType = await conn.QueryFirstOrDefaultAsync<HrisReimbursementType>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementTypes WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.ReimbursementTypeId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Reimbursement type not found.");

        var policies = (await conn.QueryAsync<HrisReimbursementPolicy>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementPolicies WHERE ReimbursementTypeId = @TypeId AND IsDeleted = 0 AND IsActive = 1;",
            new { TypeId = rType.Id }, tx, cancellationToken: ct))).ToList();

        var (limit, minTenure) = ReimbursementPolicyHelper.ResolveEffectiveLimit(rType, policies, emp.JobGradeId, emp.EmploymentType);
        var tenureMonths = Math.Max(0, ((cmd.ClaimDate.Year - emp.JoinDate.Year) * 12) + (cmd.ClaimDate.Month - emp.JoinDate.Month));
        if (tenureMonths < minTenure)
            throw new ValidationException($"Minimum tenure of {minTenure} month(s) is required for '{rType.Name}'.");

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        foreach (var it in cmd.Items)
        {
            if (it.ClaimedAmount <= 0m)
                throw new ValidationException("Each item claimed amount must be greater than zero.");
            if (it.TransactionDate > today)
                throw new ValidationException("Transaction date cannot be in the future.");
            if (rType.MaxBackdateDays > 0 && today.DayNumber - it.TransactionDate.DayNumber > rType.MaxBackdateDays)
                throw new ValidationException($"Receipt dated {it.TransactionDate:yyyy-MM-dd} exceeds max backdate limit of {rType.MaxBackdateDays} days.");
            if (rType.RequiresReceipt && !it.ReceiptFileId.HasValue)
                throw new ValidationException($"Receipt attachment is required for '{rType.Name}'.");

            // Duplicate Receipt Anti-Fraud Guard
            if (!string.IsNullOrWhiteSpace(it.ReceiptNumber))
            {
                var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
                    SELECT COUNT(1)
                    FROM HrisReimbursementClaimItems ci
                    INNER JOIN HrisReimbursementClaims c ON c.Id = ci.ClaimId
                    WHERE c.EmployeeId = @EmpId AND c.IsDeleted = 0
                      AND c.ApprovalStatus IN (0, 1, 2)
                      AND UPPER(ci.ReceiptNumber) = UPPER(@RecNo)
                      AND ci.TransactionDate = @TxDate
                      AND ci.ClaimedAmount = @Amt;
                    """, new { EmpId = empId, RecNo = it.ReceiptNumber.Trim(), TxDate = it.TransactionDate, Amt = it.ClaimedAmount }, tx, cancellationToken: ct));
                if (dup > 0)
                    throw new ConflictException($"Duplicate receipt detected: '{it.ReceiptNumber}' on {it.TransactionDate:yyyy-MM-dd} for IDR {it.ClaimedAmount:N0}.");
            }
        }

        var totalClaimed = cmd.Items.Sum(i => i.ClaimedAmount);

        // Quota Enforcement
        if (!rType.LimitPeriod.Equals("Unlimited", StringComparison.OrdinalIgnoreCase))
        {
            if (rType.LimitPeriod == "PerClaim")
            {
                if (totalClaimed > limit)
                    throw new ValidationException($"Claim total (IDR {totalClaimed:N0}) exceeds per-claim limit of IDR {limit:N0}.");
            }
            else
            {
                var (wStart, wEnd) = ReimbursementPolicyHelper.GetQuotaWindow(rType.LimitPeriod, cmd.ClaimDate);
                var used = await conn.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
                    SELECT SUM(TotalApprovedAmount) FROM HrisReimbursementClaims
                    WHERE EmployeeId = @EmpId AND ReimbursementTypeId = @TypeId AND ApprovalStatus = 2
                      AND IsDeleted = 0 AND ClaimDate >= @Start AND ClaimDate <= @End;
                    """, new { EmpId = empId, TypeId = rType.Id, Start = wStart, End = wEnd }, tx, cancellationToken: ct)) ?? 0m;
                var pending = await conn.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
                    SELECT SUM(TotalClaimedAmount) FROM HrisReimbursementClaims
                    WHERE EmployeeId = @EmpId AND ReimbursementTypeId = @TypeId AND ApprovalStatus = 1
                      AND IsDeleted = 0 AND ClaimDate >= @Start AND ClaimDate <= @End;
                    """, new { EmpId = empId, TypeId = rType.Id, Start = wStart, End = wEnd }, tx, cancellationToken: ct)) ?? 0m;

                if (used + pending + totalClaimed > limit)
                    throw new ValidationException($"Exceeds {rType.LimitPeriod} quota for '{rType.Name}'. Remaining: IDR {Math.Max(0m, limit - used - pending):N0}.");
            }
        }

        var seq = await conn.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM HrisReimbursementClaims;", transaction: tx, cancellationToken: ct)) + 1;
        var claim = new HrisReimbursementClaim
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"RMB-{cmd.ClaimDate:yyyyMM}-{seq:D4}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
            EmployeeId = empId,
            ReimbursementTypeId = rType.Id,
            ClaimDate = cmd.ClaimDate,
            TotalClaimedAmount = totalClaimed,
            TotalApprovedAmount = totalClaimed,
            DisbursementMode = rType.DisbursementMode,
            PaymentStatus = "Unpaid",
            Notes = cmd.Notes?.Trim(),
            ApprovalStatus = ApprovalStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisReimbursementClaims
                (Id, DocumentNumber, EmployeeId, ReimbursementTypeId, ClaimDate, TotalClaimedAmount, TotalApprovedAmount,
                 DisbursementMode, PaymentStatus, Notes, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @EmployeeId, @ReimbursementTypeId, @ClaimDate, @TotalClaimedAmount, @TotalApprovedAmount,
                 @DisbursementMode, @PaymentStatus, @Notes, 0, 0, 0, @CreatedAt, @CreatedBy, 0);
            """, claim, tx, cancellationToken: ct));

        foreach (var it in cmd.Items)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisReimbursementClaimItems
                    (Id, ClaimId, TransactionDate, MerchantName, ReceiptNumber, Description, ClaimedAmount, ApprovedAmount, ReceiptFileId)
                VALUES
                    (@Id, @ClaimId, @TransactionDate, @MerchantName, @ReceiptNumber, @Description, @ClaimedAmount, @ClaimedAmount, @ReceiptFileId);
                """,
                new
                {
                    Id = Guid.NewGuid(), ClaimId = claim.Id, it.TransactionDate,
                    MerchantName = it.MerchantName.Trim(), ReceiptNumber = it.ReceiptNumber?.Trim(),
                    Description = it.Description.Trim(), it.ClaimedAmount, it.ReceiptFileId
                }, tx, cancellationToken: ct));
        }

        if (cmd.SubmitImmediately)
        {
            await workflowService.SubmitAsync(conn, tx, claim, ReimbursementMenuCode,
                $"Reimbursement {claim.DocumentNumber} ({rType.Name})",
                $"IDR {claim.TotalClaimedAmount:N0} • {cmd.Items.Count} receipt(s)", claim.Notes, ct);
            await UpdateClaimApprovalStateAsync(conn, tx, claim, ct);
        }

        await scope.CommitAsync(ct);
        return await HandleAsync(new GetReimbursementClaimDetailQuery(claim.Id), ct);
    }

    public async Task<ReimbursementClaimDetailDto> HandleAsync(SubmitReimbursementClaimCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var claim = await scope.Connection.QueryFirstOrDefaultAsync<HrisReimbursementClaim>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementClaims WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.ClaimId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Claim not found.");

        await workflowService.SubmitAsync(scope.Connection, scope.Transaction, claim, ReimbursementMenuCode,
            $"Reimbursement {claim.DocumentNumber}", $"IDR {claim.TotalClaimedAmount:N0}", claim.Notes, ct);
        await UpdateClaimApprovalStateAsync(scope.Connection, scope.Transaction, claim, ct);
        await scope.CommitAsync(ct);
        return await HandleAsync(new GetReimbursementClaimDetailQuery(claim.Id), ct);
    }

    public async Task<ReimbursementClaimDetailDto> HandleAsync(ActOnReimbursementClaimCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var claim = await scope.Connection.QueryFirstOrDefaultAsync<HrisReimbursementClaim>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementClaims WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.ClaimId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Claim not found.");
        if (!claim.ApprovalInstanceId.HasValue)
            throw new ConflictException("Claim has not been submitted.");

        // Support Partial Approval per receipt item
        if (cmd.Decision.Equals("APPROVE", StringComparison.OrdinalIgnoreCase) && cmd.ItemApprovals is { Count: > 0 })
        {
            var items = (await scope.Connection.QueryAsync<HrisReimbursementClaimItem>(new CommandDefinition(
                "SELECT * FROM HrisReimbursementClaimItems WHERE ClaimId = @ClaimId;", new { ClaimId = claim.Id }, scope.Transaction, cancellationToken: ct))).ToDictionary(i => i.Id);

            foreach (var ia in cmd.ItemApprovals)
            {
                if (!items.TryGetValue(ia.ItemId, out var it)) continue;
                if (ia.ApprovedAmount < 0m || ia.ApprovedAmount > it.ClaimedAmount)
                    throw new ValidationException($"Approved amount for '{it.Description}' must be between 0 and IDR {it.ClaimedAmount:N0}.");

                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE HrisReimbursementClaimItems SET ApprovedAmount = @Amt, ReviewerRemarks = @Remarks WHERE Id = @Id;",
                    new { Amt = ia.ApprovedAmount, Remarks = ia.Remarks?.Trim(), Id = it.Id }, scope.Transaction, cancellationToken: ct));
                it.ApprovedAmount = ia.ApprovedAmount;
            }

            claim.TotalApprovedAmount = items.Values.Sum(i => i.ApprovedAmount);
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "UPDATE HrisReimbursementClaims SET TotalApprovedAmount = @Amt WHERE Id = @Id;",
                new { Amt = claim.TotalApprovedAmount, claim.Id }, scope.Transaction, cancellationToken: ct));
        }

        if (cmd.Decision.Equals("APPROVE", StringComparison.OrdinalIgnoreCase))
            await workflowService.ApproveAsync(scope.Connection, scope.Transaction, claim.ApprovalInstanceId.Value, claim, cmd.Comments, ct);
        else if (cmd.Decision.Equals("REJECT", StringComparison.OrdinalIgnoreCase))
            await workflowService.RejectAsync(scope.Connection, scope.Transaction, claim.ApprovalInstanceId.Value, claim, cmd.Comments ?? string.Empty, ct);
        else
            throw new ValidationException("Decision must be 'APPROVE' or 'REJECT'.");

        await UpdateClaimApprovalStateAsync(scope.Connection, scope.Transaction, claim, ct);
        await scope.CommitAsync(ct);
        return await HandleAsync(new GetReimbursementClaimDetailQuery(claim.Id), ct);
    }

    public async Task<ReimbursementClaimDetailDto> HandleAsync(VoidReimbursementClaimCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var claim = await scope.Connection.QueryFirstOrDefaultAsync<HrisReimbursementClaim>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementClaims WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.ClaimId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Claim not found.");
        if (claim.PaymentStatus == "Paid")
            throw new ConflictException("Paid reimbursement claims cannot be voided.");

        await workflowService.VoidAsync(scope.Connection, scope.Transaction, claim, cmd.Reason, ct);
        await UpdateClaimApprovalStateAsync(scope.Connection, scope.Transaction, claim, ct);
        await scope.CommitAsync(ct);
        return await HandleAsync(new GetReimbursementClaimDetailQuery(claim.Id), ct);
    }

    public async Task<ReimbursementClaimDto> HandleAsync(QueueClaimToPayrollCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var claim = await scope.Connection.QueryFirstOrDefaultAsync<HrisReimbursementClaim>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementClaims WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.ClaimId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Claim not found.");
        if (claim.ApprovalStatus != ApprovalStatus.Approved)
            throw new ConflictException("Only Approved claims can be queued to payroll.");
        if (claim.PaymentStatus != "Unpaid")
            throw new ConflictException($"Claim payment status is already '{claim.PaymentStatus}'.");

        var run = await scope.Connection.QueryFirstOrDefaultAsync<HrisPayrollRun>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRuns WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.PayrollRunId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Target payroll run not found.");
        if (run.RunStatus is "Locked" or "Void")
            throw new ConflictException($"Cannot queue claim into '{run.RunStatus}' payroll run.");

        var rType = await scope.Connection.QueryFirstAsync<HrisReimbursementType>(new CommandDefinition(
            "SELECT * FROM HrisReimbursementTypes WHERE Id = @Id;", new { Id = claim.ReimbursementTypeId }, scope.Transaction, cancellationToken: ct));
        var compId = rType.SalaryComponentId ?? await scope.Connection.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT Id FROM HrisSalaryComponents WHERE Code = 'REIMB_CLAIM' AND IsDeleted = 0;", transaction: scope.Transaction, cancellationToken: ct))
            ?? throw new ConflictException("REIMB_CLAIM salary component not configured.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisPayrollRunAdHocInputs (Id, PayrollRunId, EmployeeId, SalaryComponentId, Amount, Notes, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @RunId, @EmpId, @CompId, @Amt, @Notes, @Now, @Actor, 0);
            """,
            new { Id = Guid.NewGuid(), RunId = run.Id, EmpId = claim.EmployeeId, CompId = compId, Amt = claim.TotalApprovedAmount, Notes = $"Reimbursement {claim.DocumentNumber}", Now = DateTime.UtcNow, Actor = auditService.CurrentActor },
            scope.Transaction, cancellationToken: ct));

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisReimbursementClaims
            SET PaymentStatus = 'QueuedForPayroll', PayrollRunId = @RunId, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id;
            """, new { RunId = run.Id, claim.Id, Now = DateTime.UtcNow, Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return (await HandleAsync(new GetReimbursementClaimDetailQuery(claim.Id), ct)).Claim;
    }

    public async Task<int> HandleAsync(MarkClaimsPaidCommand cmd, CancellationToken ct = default)
    {
        if (cmd.ClaimIds.Count == 0 || string.IsNullOrWhiteSpace(cmd.PaidReference))
            throw new ValidationException("ClaimIds and PaidReference are required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var updated = await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisReimbursementClaims
            SET PaymentStatus = 'Paid', PaidAtUtc = @Now, PaidReference = @Ref, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id IN @Ids AND ApprovalStatus = 2 AND PaymentStatus = 'Unpaid' AND IsDeleted = 0;
            """, new { Ids = cmd.ClaimIds, Now = DateTime.UtcNow, Ref = cmd.PaidReference.Trim(), Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return updated;
    }

    public async Task<FinanceCsvExportDto> HandleAsync(ExportReimbursementBankCsvQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var sql = query.ClaimIds is { Count: > 0 }
            ? """
              SELECT c.DocumentNumber, e.EmployeeNumber, e.FullName AS EmployeeName, e.BankName, e.BankAccountNumber, e.BankAccountHolder, c.TotalApprovedAmount
              FROM HrisReimbursementClaims c INNER JOIN HrisEmployees e ON e.Id = c.EmployeeId
              WHERE c.Id IN @Ids AND c.ApprovalStatus = 2 AND c.IsDeleted = 0 ORDER BY c.DocumentNumber;
              """
            : """
              SELECT c.DocumentNumber, e.EmployeeNumber, e.FullName AS EmployeeName, e.BankName, e.BankAccountNumber, e.BankAccountHolder, c.TotalApprovedAmount
              FROM HrisReimbursementClaims c INNER JOIN HrisEmployees e ON e.Id = c.EmployeeId
              WHERE c.ApprovalStatus = 2 AND c.PaymentStatus = 'Unpaid' AND c.DisbursementMode = 'SeparateTransfer' AND c.IsDeleted = 0 ORDER BY c.DocumentNumber;
              """;
        var rows = await lease.Connection.QueryAsync<RmbBankExportRow>(new CommandDefinition(sql, new { Ids = query.ClaimIds }, cancellationToken: ct));
        var sb = new StringBuilder();
        sb.AppendLine("DOCUMENT_NO,EMP_NO,BENEFICIARY_NAME,BANK,ACCOUNT_NO,AMOUNT,CURRENCY");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                PayrollExportHelper.EscapeCsv(r.DocumentNumber),
                PayrollExportHelper.EscapeCsv(r.EmployeeNumber),
                PayrollExportHelper.EscapeCsv(r.BankAccountHolder ?? r.EmployeeName),
                PayrollExportHelper.EscapeCsv(r.BankName ?? ""),
                PayrollExportHelper.EscapeCsv(r.BankAccountNumber ?? ""),
                r.TotalApprovedAmount.ToString("0", CultureInfo.InvariantCulture),
                "IDR"));
        }
        return new FinanceCsvExportDto($"Reimbursement_BankTransfer_{DateTime.UtcNow:yyyyMMdd}.csv", "text/csv", sb.ToString());
    }

    // =========================================================================
    // 4. Employee Loan & Kasbon Management (4B)
    // =========================================================================
    public async Task<IReadOnlyList<LoanPolicyDto>> HandleAsync(GetLoanPoliciesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<HrisLoanPolicy>(new CommandDefinition(
            "SELECT * FROM HrisLoanPolicies WHERE IsDeleted = 0 ORDER BY Name ASC;", cancellationToken: ct));
        return rows.Select(MapLoanPolicy).ToList();
    }

    public async Task<LoanPolicyDto> HandleAsync(SaveLoanPolicyCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Loan policy Code and Name are required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var code = cmd.Code.Trim().ToUpperInvariant();
        var now = DateTime.UtcNow;

        if (!cmd.Id.HasValue)
        {
            var ent = new HrisLoanPolicy
            {
                Id = Guid.NewGuid(), Code = code, Name = cmd.Name.Trim(),
                MaxLoanAmount = cmd.MaxLoanAmount, MaxLoanMultiplierOfBasic = cmd.MaxLoanMultiplierOfBasic,
                MaxTenorMonths = cmd.MaxTenorMonths, MinTenureMonths = cmd.MinTenureMonths,
                AllowedEmploymentTypes = cmd.AllowedEmploymentTypes, InterestType = cmd.InterestType,
                AnnualInterestRatePercent = cmd.AnnualInterestRatePercent, MaxDsrPercent = cmd.MaxDsrPercent,
                DeductionComponentId = cmd.DeductionComponentId, IsActive = cmd.IsActive,
                CreatedAt = now, CreatedBy = auditService.CurrentActor
            };
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisLoanPolicies
                    (Id, Code, Name, MaxLoanAmount, MaxLoanMultiplierOfBasic, MaxTenorMonths, MinTenureMonths,
                     AllowedEmploymentTypes, InterestType, AnnualInterestRatePercent, MaxDsrPercent, DeductionComponentId,
                     IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @MaxLoanAmount, @MaxLoanMultiplierOfBasic, @MaxTenorMonths, @MinTenureMonths,
                     @AllowedEmploymentTypes, @InterestType, @AnnualInterestRatePercent, @MaxDsrPercent, @DeductionComponentId,
                     @IsActive, @CreatedAt, @CreatedBy, 0);
                """, ent, scope.Transaction, cancellationToken: ct));
            await scope.CommitAsync(ct);
            return MapLoanPolicy(ent);
        }

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisLoanPolicies
            SET Name = @Name, MaxLoanAmount = @MaxLoanAmount, MaxLoanMultiplierOfBasic = @MaxLoanMultiplierOfBasic,
                MaxTenorMonths = @MaxTenorMonths, MinTenureMonths = @MinTenureMonths, AllowedEmploymentTypes = @AllowedEmploymentTypes,
                InterestType = @InterestType, AnnualInterestRatePercent = @AnnualInterestRatePercent, MaxDsrPercent = @MaxDsrPercent,
                DeductionComponentId = @DeductionComponentId, IsActive = @IsActive, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id AND IsDeleted = 0;
            """,
            new
            {
                cmd.Id, Name = cmd.Name.Trim(), cmd.MaxLoanAmount, cmd.MaxLoanMultiplierOfBasic,
                cmd.MaxTenorMonths, cmd.MinTenureMonths, cmd.AllowedEmploymentTypes, cmd.InterestType,
                cmd.AnnualInterestRatePercent, cmd.MaxDsrPercent, cmd.DeductionComponentId, cmd.IsActive,
                Now = now, Actor = auditService.CurrentActor
            }, scope.Transaction, cancellationToken: ct));
        var updated = await scope.Connection.QueryFirstOrDefaultAsync<HrisLoanPolicy>(new CommandDefinition(
            "SELECT * FROM HrisLoanPolicies WHERE Id = @Id;", new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Loan policy not found.");
        await scope.CommitAsync(ct);
        return MapLoanPolicy(updated);
    }

    public async Task<LoanSimulationDto> HandleAsync(SimulateLoanQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var scopeCtx = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        var empId = query.EmployeeId ?? scopeCtx.EmployeeId
            ?? throw new ValidationException("Employee is required for loan simulation.");
        return await SimulateLoanInternalAsync(lease.Connection, null, empId, query.LoanPolicyId, query.PrincipalAmount, query.TenorMonths, query.StartDeductionYearMonth, ct);
    }

    public async Task<IReadOnlyList<EmployeeLoanDto>> HandleAsync(GetEmployeeLoansQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var scopeCtx = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);

        var rows = (await lease.Connection.QueryAsync<LoanRow>(new CommandDefinition("""
            SELECT l.*, e.EmployeeNumber, e.FullName AS EmployeeName, p.Code AS PolicyCode, p.Name AS PolicyName,
                   a.LegalEntityId, ou.HierarchyPath, a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisEmployeeLoans l
            INNER JOIN HrisEmployees e ON e.Id = l.EmployeeId
            INNER JOIN HrisLoanPolicies p ON p.Id = l.LoanPolicyId
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.IsDeleted = 0 AND a.EffectiveTo IS NULL
            LEFT JOIN HrisOrgUnits ou ON ou.Id = a.OrgUnitId
            WHERE l.IsDeleted = 0
              AND (@EmpId IS NULL OR l.EmployeeId = @EmpId)
              AND (@Status IS NULL OR l.LoanStatus = @Status)
            ORDER BY l.CreatedAt DESC;
            """, new { EmpId = query.EmployeeId, Status = query.LoanStatus }, cancellationToken: ct))).ToList();

        var instIds = rows.Where(r => r.ApprovalInstanceId.HasValue && r.ApprovalStatus == ApprovalStatus.Pending)
            .Select(r => r.ApprovalInstanceId!.Value).ToList();
        var canMap = await workflowService.ComputeCanApproveMapAsync(lease.Connection, null, actor, instIds, ct);

        return rows
            .Where(r => scopeService.CanAccessEmployee(scopeCtx, r.EmployeeId, r.LegalEntityId, r.HierarchyPath, r.DirectManagerEmployeeId, r.MatrixManagerEmployeeId)
                        || (r.ApprovalInstanceId.HasValue && canMap.GetValueOrDefault(r.ApprovalInstanceId.Value)))
            .Select(r => MapLoanDto(r, r.ApprovalInstanceId.HasValue && canMap.GetValueOrDefault(r.ApprovalInstanceId.Value)))
            .ToList();
    }

    public async Task<EmployeeLoanDetailDto> HandleAsync(GetEmployeeLoanDetailQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var row = await lease.Connection.QueryFirstOrDefaultAsync<LoanRow>(new CommandDefinition("""
            SELECT l.*, e.EmployeeNumber, e.FullName AS EmployeeName, p.Code AS PolicyCode, p.Name AS PolicyName
            FROM HrisEmployeeLoans l
            INNER JOIN HrisEmployees e ON e.Id = l.EmployeeId
            INNER JOIN HrisLoanPolicies p ON p.Id = l.LoanPolicyId
            WHERE l.Id = @Id AND l.IsDeleted = 0;
            """, new { Id = query.LoanId }, cancellationToken: ct))
            ?? throw new NotFoundException("Employee loan not found.");

        var insts = (await lease.Connection.QueryAsync<HrisLoanInstallment>(new CommandDefinition(
            "SELECT * FROM HrisLoanInstallments WHERE LoanId = @LoanId ORDER BY InstallmentNumber ASC;",
            new { LoanId = query.LoanId }, cancellationToken: ct))).ToList();

        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);
        var canAct = false;
        if (row.ApprovalInstanceId.HasValue && row.ApprovalStatus == ApprovalStatus.Pending)
        {
            var canMap = await workflowService.ComputeCanApproveMapAsync(lease.Connection, null, actor, [row.ApprovalInstanceId.Value], ct);
            canAct = canMap.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }

        return new EmployeeLoanDetailDto(
            MapLoanDto(row, canAct),
            insts.Select(i => new LoanInstallmentDto(
                i.Id, i.InstallmentNumber, i.DueYearMonth, i.PrincipalComponent, i.InterestComponent,
                i.TotalAmount, i.BalanceAfter, i.Status, i.PaidInPayrollRunId, i.PaidAtUtc, i.Notes)).ToList());
    }

    public async Task<EmployeeLoanDetailDto> HandleAsync(CreateEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var conn = scope.Connection;
        var tx = scope.Transaction;

        var scopeCtx = await scopeService.ResolveScopeAsync(conn, tx, ct);
        var empId = cmd.EmployeeId ?? scopeCtx.EmployeeId
            ?? throw new ValidationException("Current user is not linked to an employee profile.");

        var sim = await SimulateLoanInternalAsync(conn, tx, empId, cmd.LoanPolicyId, cmd.PrincipalAmount, cmd.TenorMonths, cmd.StartDeductionYearMonth, ct);
        if (!sim.IsEligible)
            throw new ValidationException(sim.IneligibilityReason ?? "Employee is not eligible for this loan.");

        var seq = await conn.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM HrisEmployeeLoans;", transaction: tx, cancellationToken: ct)) + 1;
        var loan = new HrisEmployeeLoan
        {
            Id = Guid.NewGuid(),
            DocumentNumber = $"LON-{DateTime.UtcNow:yyyyMM}-{seq:D4}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}",
            EmployeeId = empId,
            LoanPolicyId = cmd.LoanPolicyId,
            PrincipalAmount = cmd.PrincipalAmount,
            InterestType = sim.InterestType,
            AnnualInterestRatePercent = sim.AnnualInterestRatePercent,
            TenorMonths = cmd.TenorMonths,
            TotalInterestAmount = sim.TotalInterestAmount,
            TotalRepayableAmount = sim.TotalRepayableAmount,
            MonthlyInstallmentAmount = sim.MonthlyInstallmentAmount,
            StartDeductionYearMonth = cmd.StartDeductionYearMonth,
            Reason = cmd.Reason.Trim(),
            LoanStatus = "Draft",
            RemainingBalance = sim.TotalRepayableAmount,
            ApprovalStatus = ApprovalStatus.Draft,
            CreatedAt = DateTime.UtcNow,
            CreatedBy = auditService.CurrentActor
        };

        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisEmployeeLoans
                (Id, DocumentNumber, EmployeeId, LoanPolicyId, PrincipalAmount, InterestType, AnnualInterestRatePercent,
                 TenorMonths, TotalInterestAmount, TotalRepayableAmount, MonthlyInstallmentAmount, StartDeductionYearMonth,
                 Reason, LoanStatus, RemainingBalance, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @EmployeeId, @LoanPolicyId, @PrincipalAmount, @InterestType, @AnnualInterestRatePercent,
                 @TenorMonths, @TotalInterestAmount, @TotalRepayableAmount, @MonthlyInstallmentAmount, @StartDeductionYearMonth,
                 @Reason, 'Draft', @RemainingBalance, 0, 0, 0, @CreatedAt, @CreatedBy, 0);
            """, loan, tx, cancellationToken: ct));

        foreach (var inst in sim.Schedule)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisLoanInstallments
                    (Id, LoanId, InstallmentNumber, DueYearMonth, PrincipalComponent, InterestComponent, TotalAmount, BalanceAfter, Status)
                VALUES
                    (@Id, @LoanId, @No, @Due, @P, @I, @Tot, @Bal, 'Scheduled');
                """,
                new { Id = Guid.NewGuid(), LoanId = loan.Id, No = inst.InstallmentNumber, Due = inst.DueYearMonth, P = inst.PrincipalComponent, I = inst.InterestComponent, Tot = inst.TotalAmount, Bal = inst.BalanceAfter },
                tx, cancellationToken: ct));
        }

        if (cmd.SubmitImmediately)
        {
            await workflowService.SubmitAsync(conn, tx, loan, LoanMenuCode,
                $"Loan Request {loan.DocumentNumber}",
                $"IDR {loan.PrincipalAmount:N0} • {loan.TenorMonths} mo • DSR {sim.DsrPercent:0.#}%", loan.Reason, ct);
            loan.LoanStatus = loan.ApprovalStatus == ApprovalStatus.Approved ? "Approved" : "PendingApproval";
            await UpdateLoanApprovalStateAsync(conn, tx, loan, ct);
        }

        await scope.CommitAsync(ct);
        return await HandleAsync(new GetEmployeeLoanDetailQuery(loan.Id), ct);
    }

    public async Task<EmployeeLoanDetailDto> HandleAsync(SubmitEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var loan = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployeeLoan>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeLoans WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.LoanId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Loan not found.");

        await workflowService.SubmitAsync(scope.Connection, scope.Transaction, loan, LoanMenuCode,
            $"Loan Request {loan.DocumentNumber}", $"IDR {loan.PrincipalAmount:N0} • {loan.TenorMonths} mo", loan.Reason, ct);
        loan.LoanStatus = loan.ApprovalStatus == ApprovalStatus.Approved ? "Approved" : "PendingApproval";
        await UpdateLoanApprovalStateAsync(scope.Connection, scope.Transaction, loan, ct);
        await scope.CommitAsync(ct);
        return await HandleAsync(new GetEmployeeLoanDetailQuery(loan.Id), ct);
    }

    public async Task<EmployeeLoanDetailDto> HandleAsync(ActOnEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var loan = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployeeLoan>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeLoans WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.LoanId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Loan not found.");
        if (!loan.ApprovalInstanceId.HasValue)
            throw new ConflictException("Loan has not been submitted.");

        if (cmd.Decision.Equals("APPROVE", StringComparison.OrdinalIgnoreCase))
            await workflowService.ApproveAsync(scope.Connection, scope.Transaction, loan.ApprovalInstanceId.Value, loan, cmd.Comments, ct);
        else if (cmd.Decision.Equals("REJECT", StringComparison.OrdinalIgnoreCase))
            await workflowService.RejectAsync(scope.Connection, scope.Transaction, loan.ApprovalInstanceId.Value, loan, cmd.Comments ?? string.Empty, ct);
        else
            throw new ValidationException("Decision must be 'APPROVE' or 'REJECT'.");

        loan.LoanStatus = loan.ApprovalStatus switch
        {
            ApprovalStatus.Approved => "Approved",
            ApprovalStatus.Rejected => "Rejected",
            _ => "PendingApproval"
        };
        await UpdateLoanApprovalStateAsync(scope.Connection, scope.Transaction, loan, ct);
        await scope.CommitAsync(ct);
        return await HandleAsync(new GetEmployeeLoanDetailQuery(loan.Id), ct);
    }

    public async Task<EmployeeLoanDetailDto> HandleAsync(DisburseEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var conn = scope.Connection;
        var tx = scope.Transaction;

        var loan = await conn.QueryFirstOrDefaultAsync<HrisEmployeeLoan>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeLoans WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.LoanId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Loan not found.");
        if (loan.LoanStatus != "Approved")
            throw new ConflictException("Only Approved loans can be disbursed.");

        var policy = await conn.QueryFirstAsync<HrisLoanPolicy>(new CommandDefinition(
            "SELECT * FROM HrisLoanPolicies WHERE Id = @Id;", new { Id = loan.LoanPolicyId }, tx, cancellationToken: ct));

        var compId = policy.DeductionComponentId ?? await conn.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition(
            "SELECT Id FROM HrisSalaryComponents WHERE Code = 'LOAN_DED' AND IsDeleted = 0;", transaction: tx, cancellationToken: ct))
            ?? throw new ConflictException("LOAN_DED salary component not configured.");

        // Automatically hook into Phase 3 Payroll recurring deduction!
        var recId = Guid.NewGuid();
        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisEmployeeRecurringAdjustments
                (Id, EmployeeId, SalaryComponentId, Amount, StartYearMonth, EndYearMonth, RemainingInstallments, Notes, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @EmpId, @CompId, @Amt, @StartYm, NULL, @Rem, @Notes, 1, @Now, @Actor, 0);
            """,
            new
            {
                Id = recId, EmpId = loan.EmployeeId, CompId = compId, Amt = loan.MonthlyInstallmentAmount,
                StartYm = loan.StartDeductionYearMonth, Rem = loan.TenorMonths,
                Notes = $"Loan {loan.DocumentNumber}", Now = DateTime.UtcNow, Actor = auditService.CurrentActor
            }, tx, cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisEmployeeLoans
            SET LoanStatus = 'Active', DisbursedAtUtc = @Now, DisbursedBy = @Actor,
                RecurringAdjustmentId = @RecId, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id;
            """, new { Now = DateTime.UtcNow, Actor = auditService.CurrentActor, RecId = recId, loan.Id }, tx, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return await HandleAsync(new GetEmployeeLoanDetailQuery(loan.Id), ct);
    }

    public async Task<EmployeeLoanDetailDto> HandleAsync(SkipLoanInstallmentCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var conn = scope.Connection;
        var tx = scope.Transaction;

        var loan = await conn.QueryFirstOrDefaultAsync<HrisEmployeeLoan>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeLoans WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.LoanId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Loan not found.");
        if (loan.LoanStatus != "Active")
            throw new ConflictException("Only Active loans can skip an installment.");

        var nextInst = await conn.QueryFirstOrDefaultAsync<HrisLoanInstallment>(new CommandDefinition("""
            SELECT * FROM HrisLoanInstallments WHERE LoanId = @LoanId AND Status = 'Scheduled'
            ORDER BY InstallmentNumber ASC;
            """, new { LoanId = loan.Id }, tx, cancellationToken: ct))
            ?? throw new ConflictException("No scheduled installments remaining.");

        var lastInst = await conn.QueryFirstAsync<HrisLoanInstallment>(new CommandDefinition("""
            SELECT * FROM HrisLoanInstallments WHERE LoanId = @LoanId
            ORDER BY InstallmentNumber DESC;
            """, new { LoanId = loan.Id }, tx, cancellationToken: ct));

        // Mark next month Skipped and append a replacement scheduled installment at the tail
        await conn.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisLoanInstallments SET Status = 'Skipped', Notes = @Notes WHERE Id = @Id;",
            new { Notes = cmd.Reason?.Trim() ?? "Deferred", nextInst.Id }, tx, cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisLoanInstallments
                (Id, LoanId, InstallmentNumber, DueYearMonth, PrincipalComponent, InterestComponent, TotalAmount, BalanceAfter, Status, Notes)
            VALUES
                (@Id, @LoanId, @No, @Due, @P, @I, @Tot, 0, 'Scheduled', @Notes);
            """,
            new
            {
                Id = Guid.NewGuid(), LoanId = loan.Id, No = lastInst.InstallmentNumber + 1,
                Due = LoanCalculationService.AddYearMonth(lastInst.DueYearMonth, 1),
                P = nextInst.PrincipalComponent, I = nextInst.InterestComponent, Tot = nextInst.TotalAmount,
                Notes = $"Extended from #{nextInst.InstallmentNumber}"
            }, tx, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return await HandleAsync(new GetEmployeeLoanDetailQuery(loan.Id), ct);
    }

    public async Task<EmployeeLoanDetailDto> HandleAsync(EarlySettleLoanCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.SettlementReference))
            throw new ValidationException("Settlement reference is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var conn = scope.Connection;
        var tx = scope.Transaction;

        var loan = await conn.QueryFirstOrDefaultAsync<HrisEmployeeLoan>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeLoans WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.LoanId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Loan not found.");
        if (loan.LoanStatus != "Active")
            throw new ConflictException("Only Active loans can be early settled.");

        var now = DateTime.UtcNow;
        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisLoanInstallments
            SET Status = 'EarlySettled', PaidAtUtc = @Now, Notes = @Ref
            WHERE LoanId = @LoanId AND Status = 'Scheduled';
            """, new { LoanId = loan.Id, Now = now, Ref = cmd.SettlementReference.Trim() }, tx, cancellationToken: ct));

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisEmployeeLoans
            SET LoanStatus = 'PaidOff', RemainingBalance = 0, StatusRemarks = @Ref, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id;
            """, new { loan.Id, Ref = $"Early settled: {cmd.SettlementReference.Trim()}", Now = now, Actor = auditService.CurrentActor }, tx, cancellationToken: ct));

        if (loan.RecurringAdjustmentId.HasValue)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisEmployeeRecurringAdjustments
                SET IsActive = 0, RemainingInstallments = 0, UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @Id;
                """, new { Id = loan.RecurringAdjustmentId.Value, Now = now, Actor = auditService.CurrentActor }, tx, cancellationToken: ct));
        }

        await scope.CommitAsync(ct);
        return await HandleAsync(new GetEmployeeLoanDetailQuery(loan.Id), ct);
    }

    public async Task<EmployeeLoanDetailDto> HandleAsync(VoidEmployeeLoanCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var loan = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployeeLoan>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeLoans WHERE Id = @Id AND IsDeleted = 0;", new { Id = cmd.LoanId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Loan not found.");
        if (loan.LoanStatus == "Active")
            throw new ConflictException("Active disbursed loans cannot be voided; use Early Settlement instead.");

        await workflowService.VoidAsync(scope.Connection, scope.Transaction, loan, cmd.Reason, ct);
        loan.LoanStatus = "Void";
        await UpdateLoanApprovalStateAsync(scope.Connection, scope.Transaction, loan, ct);
        await scope.CommitAsync(ct);
        return await HandleAsync(new GetEmployeeLoanDetailQuery(loan.Id), ct);
    }

    // =========================================================================
    // Helpers
    // =========================================================================
    private async Task<LoanSimulationDto> SimulateLoanInternalAsync(
        IDbConnection conn, IDbTransaction? tx, Guid empId, Guid policyId, decimal principal, int tenor, string startYm, CancellationToken ct)
    {
        var policy = await conn.QueryFirstOrDefaultAsync<HrisLoanPolicy>(new CommandDefinition(
            "SELECT * FROM HrisLoanPolicies WHERE Id = @Id AND IsDeleted = 0;", new { Id = policyId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Loan policy not found.");

        var emp = await conn.QueryFirstOrDefaultAsync<EmpMetaRow>(new CommandDefinition(
            "SELECT Id, EmploymentType, JoinDate FROM HrisEmployees WHERE Id = @Id AND IsDeleted = 0;", new { Id = empId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");

        var fixedWage = await conn.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
            SELECT SUM(l.Amount)
            FROM HrisEmployeeCompensations c
            INNER JOIN HrisEmployeeCompensationLines l ON l.CompensationId = c.Id
            INNER JOIN HrisSalaryComponents s ON s.Id = l.SalaryComponentId
            WHERE c.EmployeeId = @EmpId AND c.EffectiveTo IS NULL AND c.IsDeleted = 0 AND s.IsFixedWage = 1;
            """, new { EmpId = empId }, tx, cancellationToken: ct)) ?? 0m;

        var existingInstallments = await conn.ExecuteScalarAsync<decimal?>(new CommandDefinition("""
            SELECT SUM(MonthlyInstallmentAmount)
            FROM HrisEmployeeLoans
            WHERE EmployeeId = @EmpId AND LoanStatus IN ('PendingApproval', 'Approved', 'Active') AND IsDeleted = 0;
            """, new { EmpId = empId }, tx, cancellationToken: ct)) ?? 0m;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var tenureMonths = Math.Max(0, ((today.Year - emp.JoinDate.Year) * 12) + (today.Month - emp.JoinDate.Month));

        return loanCalc.Simulate(policy, principal, tenor, startYm, fixedWage, existingInstallments, tenureMonths, emp.EmploymentType);
    }

    private static Task UpdateClaimApprovalStateAsync(IDbConnection conn, IDbTransaction tx, HrisReimbursementClaim c, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisReimbursementClaims
            SET ApprovalStatus = @ApprovalStatus, CurrentStepOrder = @CurrentStepOrder, TotalSteps = @TotalSteps,
                ApprovalInstanceId = @ApprovalInstanceId, SubmittedAt = @SubmittedAt, SubmittedBy = @SubmittedBy,
                FinalizedAt = @FinalizedAt, FinalizedBy = @FinalizedBy, StatusRemarks = @StatusRemarks
            WHERE Id = @Id;
            """, c, tx, cancellationToken: ct));

    private static Task UpdateLoanApprovalStateAsync(IDbConnection conn, IDbTransaction tx, HrisEmployeeLoan l, CancellationToken ct) =>
        conn.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisEmployeeLoans
            SET LoanStatus = @LoanStatus, ApprovalStatus = @ApprovalStatus, CurrentStepOrder = @CurrentStepOrder,
                TotalSteps = @TotalSteps, ApprovalInstanceId = @ApprovalInstanceId, SubmittedAt = @SubmittedAt,
                SubmittedBy = @SubmittedBy, FinalizedAt = @FinalizedAt, FinalizedBy = @FinalizedBy, StatusRemarks = @StatusRemarks
            WHERE Id = @Id;
            """, l, tx, cancellationToken: ct));

    private static ReimbursementTypeDto MapRmbType(HrisReimbursementType t) => new(
        t.Id, t.Code, t.Name, t.LimitPeriod, t.DefaultLimitAmount, t.RequiresReceipt,
        t.MaxBackdateDays, t.DisbursementMode, t.SalaryComponentId, t.IsTaxablePph21, t.IsActive);

    private static LoanPolicyDto MapLoanPolicy(HrisLoanPolicy p) => new(
        p.Id, p.Code, p.Name, p.MaxLoanAmount, p.MaxLoanMultiplierOfBasic, p.MaxTenorMonths, p.MinTenureMonths,
        p.AllowedEmploymentTypes, p.InterestType, p.AnnualInterestRatePercent, p.MaxDsrPercent, p.DeductionComponentId, p.IsActive);

    private static ReimbursementClaimDto MapClaimDto(RmbClaimRow r, bool canAct) => new(
        r.Id, r.DocumentNumber, r.EmployeeId, r.EmployeeNumber, r.EmployeeName, r.ReimbursementTypeId,
        r.TypeCode, r.TypeName, r.ClaimDate, r.TotalClaimedAmount, r.TotalApprovedAmount, r.DisbursementMode,
        r.PaymentStatus, r.PayrollRunId, r.PaidAtUtc, r.PaidReference, r.Notes,
        r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId, r.StatusRemarks, canAct);

    private static EmployeeLoanDto MapLoanDto(LoanRow r, bool canAct) => new(
        r.Id, r.DocumentNumber, r.EmployeeId, r.EmployeeNumber, r.EmployeeName, r.LoanPolicyId,
        r.PolicyCode, r.PolicyName, r.PrincipalAmount, r.InterestType, r.AnnualInterestRatePercent,
        r.TenorMonths, r.TotalInterestAmount, r.TotalRepayableAmount, r.MonthlyInstallmentAmount,
        r.StartDeductionYearMonth, r.Reason, r.LoanStatus, r.DisbursedAtUtc, r.DisbursedBy,
        r.RemainingBalance, r.RecurringAdjustmentId, r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps,
        r.ApprovalInstanceId, r.StatusRemarks, canAct);

    private sealed class EmpMetaRow
    {
        public Guid Id { get; set; }
        public string EmploymentType { get; set; } = "PKWTT";
        public DateOnly JoinDate { get; set; }
        public Guid? JobGradeId { get; set; }
    }

    private sealed class EmpAccessRow
    {
        public Guid? LegalEntityId { get; set; }
        public string? HierarchyPath { get; set; }
        public Guid? DirectManagerEmployeeId { get; set; }
        public Guid? MatrixManagerEmployeeId { get; set; }
    }

    private sealed class RmbPolicyRow : HrisReimbursementPolicy
    {
        public string TypeName { get; set; } = string.Empty;
        public string? JobGradeName { get; set; }
    }

    private sealed class RmbClaimRow : HrisReimbursementClaim
    {
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string TypeCode { get; set; } = string.Empty;
        public string TypeName { get; set; } = string.Empty;
        public Guid? LegalEntityId { get; set; }
        public string? HierarchyPath { get; set; }
        public Guid? DirectManagerEmployeeId { get; set; }
        public Guid? MatrixManagerEmployeeId { get; set; }
    }

    private sealed class RmbBankExportRow
    {
        public string DocumentNumber { get; set; } = string.Empty;
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string? BankName { get; set; }
        public string? BankAccountNumber { get; set; }
        public string? BankAccountHolder { get; set; }
        public decimal TotalApprovedAmount { get; set; }
    }

    private sealed class LoanRow : HrisEmployeeLoan
    {
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string PolicyCode { get; set; } = string.Empty;
        public string PolicyName { get; set; } = string.Empty;
        public Guid? LegalEntityId { get; set; }
        public string? HierarchyPath { get; set; }
        public Guid? DirectManagerEmployeeId { get; set; }
        public Guid? MatrixManagerEmployeeId { get; set; }
    }
}
