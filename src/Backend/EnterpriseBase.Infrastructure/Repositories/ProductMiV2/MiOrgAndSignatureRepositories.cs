using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Repositories.ProductMiV2;

// =============================================================================
// 0. Unified Lookups Repository for Sub 5 (Investor, Org & AML Compliance)
// =============================================================================
public sealed class MiClientComplianceLookupRepository(ISqlConnectionFactory connectionFactory)
{
    public async Task<MiClientComplianceLookupsDto> GetLookupsAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);

        const string sql = """
            SELECT Id, Code, Name, CountryCode AS Extra
            FROM dbo.MI_Offices
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Depth ASC, Code ASC;

            SELECT Id, Code, Name, CAST(NULL AS NVARCHAR(200)) AS Extra
            FROM dbo.MI_Departments
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT Id, Code, Name, Symbol AS Extra
            FROM dbo.MI_Currencies
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY IsBaseCurrency DESC, Code ASC;

            SELECT bb.Id, bb.Code, bb.Name, b.Code + N' • ' + bb.BranchType AS Extra
            FROM dbo.MI_BankBranches bb
            INNER JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE bb.IsDeleted = 0 AND bb.ApprovalStatus = 2 AND bb.IsEnabled = 1
            ORDER BY b.Code ASC, bb.Code ASC;

            SELECT Id, Code, Name, FundCategoryCode AS Extra
            FROM dbo.MI_Funds
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT Id, Code, Name, TypeCode AS Extra
            FROM dbo.MI_Agents
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Depth ASC, Code ASC;

            SELECT Id, ClientCode AS Code, Name, CASE WHEN InvestorType = 1 THEN N'Individual' ELSE N'Institution' END AS Extra
            FROM dbo.MI_FundClientMasters
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY ClientCode ASC;

            SELECT Id, Username AS Code, FullName AS Name, Email AS Extra
            FROM dbo.AppUsers
            WHERE IsDeleted = 0 AND IsActive = 1
            ORDER BY Username ASC;

            SELECT CategoryCode, Code, DescOne AS Label, SubType
            FROM dbo.MI_MasterValues
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
              AND CategoryCode IN (
                  N'CustomerPosition', N'CEOSigning', N'FormatSK', N'LicenseStatus',
                  N'ClientCategory', N'Occupation', N'HRBusiness', N'CompanyType',
                  N'CompanyCharacteristic', N'InvestorRiskProfile', N'KYCRiskProfile',
                  N'BlackListType', N'FundClientDocType', N'FatcaStatus',
                  N'IncomeRange', N'SourceOfFund', N'InvestmentObjective'
              )
            ORDER BY CategoryCode ASC, Priority ASC, Code ASC;
            """;

        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: ct));

        var offices = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var departments = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var currencies = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var bankBranches = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var funds = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var agents = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var directClients = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var users = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var mvRows = (await multi.ReadAsync<(string CategoryCode, string Code, string Label, string? SubType)>()).ToList();

        var mvDict = mvRows
            .GroupBy(x => x.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<MiMasterValueOptionDto>)g.Select(x => new MiMasterValueOptionDto(x.Code, x.Label, x.SubType)).ToList(),
                StringComparer.OrdinalIgnoreCase);

        return new MiClientComplianceLookupsDto(
            offices, departments, currencies, bankBranches, funds, agents, directClients, users, mvDict);
    }
}

// =============================================================================
// 1. Office & Branch Repository (MI_Offices)
// =============================================================================
public sealed class MiOfficeRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Offices";
    public const string MenuCode = "MI_OFFICES";

    public async Task<MiListResultDto<MiOfficeDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "o.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND o.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (o.Code LIKE @Search OR o.Name LIKE @Search OR o.CityCode LIKE @Search OR o.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Offices o WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<OfficeRow>(new CommandDefinition($"""
            SELECT o.*, po.Code AS ParentOfficeCode, po.Name AS ParentOfficeName
            FROM dbo.MI_Offices o
            LEFT JOIN dbo.MI_Offices po ON po.Id = o.ParentOfficeId
            WHERE {where}
            ORDER BY o.Depth ASC, o.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiOfficeDto>(
            new PagedResponse<MiOfficeDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiOfficeDto> CreateAsync(UpsertMiOfficeRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Office Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Office Name is required.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_Offices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Office code '{code}' already exists.");

        var depth = 0;
        if (req.ParentOfficeId.HasValue)
        {
            var pDepth = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
                "SELECT Depth FROM dbo.MI_Offices WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = req.ParentOfficeId.Value }, scope.Transaction, cancellationToken: ct));
            depth = (pDepth ?? 0) + 1;
        }

        var docNo = await sequenceService.NextAsync("MI_OFC", "OFC", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Offices
                (Id, DocumentNumber, Code, Name, Address, CityCode, CountryCode, ZipCode, Phone, FaxNo, Email,
                 ManagerName, CashRefPaymentLabel, PaymentInstruction, IsGroup, ParentOfficeId, Depth, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @Code, @Name, @Address, @CityCode, @CountryCode, @ZipCode, @Phone, @FaxNo, @Email,
                 @ManagerName, @CashRefPaymentLabel, @PaymentInstruction, @IsGroup, @ParentOfficeId, @Depth, @Remarks,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new
        {
            Id = id, DocNo = docNo, Code = code, Name = req.Name.Trim(),
            Address = req.Address?.Trim(), CityCode = req.CityCode?.Trim(),
            CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant(),
            ZipCode = req.ZipCode?.Trim(), Phone = req.Phone?.Trim(), FaxNo = req.FaxNo?.Trim(), Email = req.Email?.Trim(),
            ManagerName = req.ManagerName?.Trim(), CashRefPaymentLabel = req.CashRefPaymentLabel?.Trim(),
            PaymentInstruction = req.PaymentInstruction?.Trim(), req.IsGroup, req.ParentOfficeId, Depth = depth,
            Remarks = req.Remarks?.Trim(), User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Office {code} — {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiOfficeDto> UpdateAsync(Guid id, UpsertMiOfficeRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Office Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Office Name is required.");
        if (req.ParentOfficeId == id) throw new ValidationException("An Office cannot be its own parent.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ApprovalStatus FROM dbo.MI_Offices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Office not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Offices can be edited.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_Offices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND Id <> @Id;",
            new { Code = code, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Office code '{code}' already exists.");

        var depth = 0;
        if (req.ParentOfficeId.HasValue)
        {
            await EnsureNoCycleAsync(scope.Connection, scope.Transaction, id, req.ParentOfficeId.Value, ct);
            var pDepth = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
                "SELECT Depth FROM dbo.MI_Offices WHERE Id = @Id AND IsDeleted = 0;",
                new { Id = req.ParentOfficeId.Value }, scope.Transaction, cancellationToken: ct));
            depth = (pDepth ?? 0) + 1;
        }

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Offices
            SET Code = @Code, Name = @Name, Address = @Address, CityCode = @CityCode, CountryCode = @CountryCode,
                ZipCode = @ZipCode, Phone = @Phone, FaxNo = @FaxNo, Email = @Email, ManagerName = @ManagerName,
                CashRefPaymentLabel = @CashRefPaymentLabel, PaymentInstruction = @PaymentInstruction,
                IsGroup = @IsGroup, ParentOfficeId = @ParentOfficeId, Depth = @Depth, Remarks = @Remarks,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new
        {
            Id = id, Code = code, Name = req.Name.Trim(), Address = req.Address?.Trim(), CityCode = req.CityCode?.Trim(),
            CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant(),
            ZipCode = req.ZipCode?.Trim(), Phone = req.Phone?.Trim(), FaxNo = req.FaxNo?.Trim(), Email = req.Email?.Trim(),
            ManagerName = req.ManagerName?.Trim(), CashRefPaymentLabel = req.CashRefPaymentLabel?.Trim(),
            PaymentInstruction = req.PaymentInstruction?.Trim(), req.IsGroup, req.ParentOfficeId, Depth = depth,
            Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ApprovalStatus FROM dbo.MI_Offices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Office not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Offices can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Offices SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiOfficeDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition(
                    "SELECT DocumentNumber, Code, Name FROM dbo.MI_Offices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Office not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Office {m.Code} — {m.Name}", null), remarks, ct);
                break;
            case "approve": await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct); break;
            case "reject": await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            case "void": await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            default: throw new ValidationException($"Unsupported action '{action}'.");
        }
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var r = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, async (conn, tx, id, token) =>
        {
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition(
                "SELECT DocumentNumber, Code, Name FROM dbo.MI_Offices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Office not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Office {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static async Task EnsureNoCycleAsync(IDbConnection conn, IDbTransaction tx, Guid officeId, Guid candidateParentId, CancellationToken ct)
    {
        const string sql = """
            WITH Ancestors AS (
                SELECT Id, ParentOfficeId, 0 AS Lvl FROM dbo.MI_Offices WHERE Id = @CandidateParentId AND IsDeleted = 0
                UNION ALL
                SELECT o.Id, o.ParentOfficeId, a.Lvl + 1 FROM dbo.MI_Offices o INNER JOIN Ancestors a ON o.Id = a.ParentOfficeId WHERE o.IsDeleted = 0 AND a.Lvl < 20
            )
            SELECT COUNT(1) FROM Ancestors WHERE Id = @OfficeId;
            """;
        var count = await conn.ExecuteScalarAsync<int>(new CommandDefinition(sql, new { OfficeId = officeId, CandidateParentId = candidateParentId }, tx, cancellationToken: ct));
        if (count > 0) throw new ValidationException("Circular Office hierarchy detected.");
    }

    private async Task<MiOfficeDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<OfficeRow>(new CommandDefinition("""
            SELECT o.*, po.Code AS ParentOfficeCode, po.Name AS ParentOfficeName
            FROM dbo.MI_Offices o LEFT JOIN dbo.MI_Offices po ON po.Id = o.ParentOfficeId
            WHERE o.Id = @Id AND o.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Office not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiOfficeDto MapRow(OfficeRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.Address, r.CityCode, r.CountryCode, r.ZipCode, r.Phone, r.FaxNo,
        r.Email, r.ManagerName, r.CashRefPaymentLabel, r.PaymentInstruction, r.IsGroup, r.ParentOfficeId,
        r.ParentOfficeCode, r.ParentOfficeName, r.Depth, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class OfficeRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? CityCode { get; set; }
        public string CountryCode { get; set; } = "ID";
        public string? ZipCode { get; set; }
        public string? Phone { get; set; }
        public string? FaxNo { get; set; }
        public string? Email { get; set; }
        public string? ManagerName { get; set; }
        public string? CashRefPaymentLabel { get; set; }
        public string? PaymentInstruction { get; set; }
        public bool IsGroup { get; set; }
        public Guid? ParentOfficeId { get; set; }
        public string? ParentOfficeCode { get; set; }
        public string? ParentOfficeName { get; set; }
        public int Depth { get; set; }
        public string? Remarks { get; set; }
        public int ApprovalStatus { get; set; }
        public int CurrentStepOrder { get; set; }
        public int TotalSteps { get; set; }
        public Guid? ApprovalInstanceId { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? SubmittedBy { get; set; }
        public DateTime? FinalizedAt { get; set; }
        public string? FinalizedBy { get; set; }
        public string? StatusRemarks { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}

// =============================================================================
// 2. Employee & Officer Repository (MI_Employees + SK/License Expiry Check)
// =============================================================================
public sealed class MiEmployeeRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Employees";
    public const string MenuCode = "MI_EMPLOYEES";

    public async Task<MiListResultDto<MiEmployeeDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "e.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND e.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (e.Code LIKE @Search OR e.Name LIKE @Search OR e.SkNumber LIKE @Search OR e.LicenseName LIKE @Search OR e.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Employees e WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<EmployeeRow>(new CommandDefinition($"""
            SELECT e.*, d.Code AS DepartmentCode, o.Code AS OfficeCode
            FROM dbo.MI_Employees e
            LEFT JOIN dbo.MI_Departments d ON d.Id = e.DepartmentId
            LEFT JOIN dbo.MI_Offices o ON o.Id = e.OfficeId
            WHERE {where}
            ORDER BY e.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiEmployeeDto>(
            new PagedResponse<MiEmployeeDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<IReadOnlyList<ExpiringEmployeeLicenseDto>> GetExpiringLicensesAsync(int withinDays = 90, CancellationToken ct = default)
    {
        var cutoff = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(Math.Max(1, withinDays));
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);

        var rows = (await conn.QueryAsync<(Guid Id, string Code, string Name, string? SkNumber, DateOnly? SkExpiredDate, string? LicenseName, DateOnly? LicenseExpiredDate)>(
            new CommandDefinition("""
                SELECT Id, Code, Name, SkNumber, SkExpiredDate, LicenseName, LicenseExpiredDate
                FROM dbo.MI_Employees
                WHERE IsDeleted = 0 AND ApprovalStatus IN (1, 2)
                  AND ((SkExpiredDate IS NOT NULL AND SkExpiredDate <= @Cutoff)
                    OR (LicenseExpiredDate IS NOT NULL AND LicenseExpiredDate <= @Cutoff))
                ORDER BY COALESCE(SkExpiredDate, LicenseExpiredDate) ASC;
                """, new { Cutoff = cutoff }, cancellationToken: ct))).ToList();

        return rows.Select(r =>
        {
            var earliest = (r.SkExpiredDate, r.LicenseExpiredDate) switch
            {
                (DateOnly a, DateOnly b) => a < b ? a : b,
                (DateOnly a, null) => a,
                (null, DateOnly b) => b,
                _ => today
            };
            return new ExpiringEmployeeLicenseDto(r.Id, r.Code, r.Name, r.SkNumber, r.SkExpiredDate, r.LicenseName, r.LicenseExpiredDate, earliest.DayNumber - today.DayNumber);
        }).ToList();
    }

    public async Task<MiEmployeeDto> CreateAsync(UpsertMiEmployeeRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Employee Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Employee Name is required.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_Employees WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Employee code '{code}' already exists.");

        var docNo = await sequenceService.NextAsync("MI_EMP", "EMP", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Employees
                (Id, DocumentNumber, Code, Name, Nik, Npwp, GenderCode, BirthDate, MaritalStatusCode, ChildrenCount,
                 AddressKtp, AddressDomicile, BpjsTkNo, BpjsKesNo, BankAccountNo, PositionCode, OtherPosition, ChiefCode,
                 DepartmentId, OfficeId, SubRedempCode, DateOfWork, SkNumber, SkDate, SkExpiredDate, SkFormatCode,
                 LicenseName, LicenseExpiredDate, LicenseStatusCode, BitReportToOjk, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @Code, @Name, @Nik, @Npwp, @GenderCode, @BirthDate, @MaritalStatusCode, @ChildrenCount,
                 @AddressKtp, @AddressDomicile, @BpjsTkNo, @BpjsKesNo, @BankAccountNo, @PositionCode, @OtherPosition, @ChiefCode,
                 @DepartmentId, @OfficeId, @SubRedempCode, @DateOfWork, @SkNumber, @SkDate, @SkExpiredDate, @SkFormatCode,
                 @LicenseName, @LicenseExpiredDate, @LicenseStatusCode, @BitReportToOjk, @Remarks,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, BuildParams(id, docNo, code, req, user), scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Employee {code} — {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiEmployeeDto> UpdateAsync(Guid id, UpsertMiEmployeeRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Employee Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Employee Name is required.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ApprovalStatus FROM dbo.MI_Employees WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Employees can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Employees
            SET Code = @Code, Name = @Name, Nik = @Nik, Npwp = @Npwp, GenderCode = @GenderCode, BirthDate = @BirthDate,
                MaritalStatusCode = @MaritalStatusCode, ChildrenCount = @ChildrenCount, AddressKtp = @AddressKtp,
                AddressDomicile = @AddressDomicile, BpjsTkNo = @BpjsTkNo, BpjsKesNo = @BpjsKesNo, BankAccountNo = @BankAccountNo,
                PositionCode = @PositionCode, OtherPosition = @OtherPosition, ChiefCode = @ChiefCode,
                DepartmentId = @DepartmentId, OfficeId = @OfficeId, SubRedempCode = @SubRedempCode, DateOfWork = @DateOfWork,
                SkNumber = @SkNumber, SkDate = @SkDate, SkExpiredDate = @SkExpiredDate, SkFormatCode = @SkFormatCode,
                LicenseName = @LicenseName, LicenseExpiredDate = @LicenseExpiredDate, LicenseStatusCode = @LicenseStatusCode,
                BitReportToOjk = @BitReportToOjk, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, BuildParams(id, string.Empty, code, req, currentUser.Username ?? "system"), scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ApprovalStatus FROM dbo.MI_Employees WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Employee not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Employees can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Employees SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiEmployeeDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition(
                    "SELECT DocumentNumber, Code, Name FROM dbo.MI_Employees WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Employee not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Employee {m.Code} — {m.Name}", null), remarks, ct);
                break;
            case "approve": await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct); break;
            case "reject": await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            case "void": await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            default: throw new ValidationException($"Unsupported action '{action}'.");
        }
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var r = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, async (conn, tx, id, token) =>
        {
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition(
                "SELECT DocumentNumber, Code, Name FROM dbo.MI_Employees WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Employee not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Employee {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static object BuildParams(Guid id, string docNo, string code, UpsertMiEmployeeRequest req, string user) => new
    {
        Id = id, DocNo = docNo, Code = code, Name = req.Name.Trim(),
        Nik = req.Nik?.Trim(), Npwp = req.Npwp?.Trim(), GenderCode = req.GenderCode?.Trim(),
        req.BirthDate, MaritalStatusCode = req.MaritalStatusCode?.Trim(), req.ChildrenCount,
        AddressKtp = req.AddressKtp?.Trim(), AddressDomicile = req.AddressDomicile?.Trim(),
        BpjsTkNo = req.BpjsTkNo?.Trim(), BpjsKesNo = req.BpjsKesNo?.Trim(), BankAccountNo = req.BankAccountNo?.Trim(),
        PositionCode = req.PositionCode?.Trim(), OtherPosition = req.OtherPosition?.Trim(), ChiefCode = req.ChiefCode?.Trim(),
        req.DepartmentId, req.OfficeId, SubRedempCode = req.SubRedempCode?.Trim(), req.DateOfWork,
        SkNumber = req.SkNumber?.Trim(), req.SkDate, req.SkExpiredDate, SkFormatCode = req.SkFormatCode?.Trim(),
        LicenseName = req.LicenseName?.Trim(), req.LicenseExpiredDate, LicenseStatusCode = req.LicenseStatusCode?.Trim(),
        req.BitReportToOjk, Remarks = req.Remarks?.Trim(), User = user
    };

    private async Task<MiEmployeeDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<EmployeeRow>(new CommandDefinition("""
            SELECT e.*, d.Code AS DepartmentCode, o.Code AS OfficeCode
            FROM dbo.MI_Employees e
            LEFT JOIN dbo.MI_Departments d ON d.Id = e.DepartmentId
            LEFT JOIN dbo.MI_Offices o ON o.Id = e.OfficeId
            WHERE e.Id = @Id AND e.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Employee not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiEmployeeDto MapRow(EmployeeRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.Nik, r.Npwp, r.GenderCode, r.BirthDate, r.MaritalStatusCode,
        r.ChildrenCount, r.AddressKtp, r.AddressDomicile, r.BpjsTkNo, r.BpjsKesNo, r.BankAccountNo, r.PositionCode,
        r.OtherPosition, r.ChiefCode, r.DepartmentId, r.DepartmentCode, r.OfficeId, r.OfficeCode, r.SubRedempCode,
        r.DateOfWork, r.SkNumber, r.SkDate, r.SkExpiredDate, r.SkFormatCode, r.LicenseName, r.LicenseExpiredDate,
        r.LicenseStatusCode, r.BitReportToOjk, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class EmployeeRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Nik { get; set; }
        public string? Npwp { get; set; }
        public string? GenderCode { get; set; }
        public DateOnly? BirthDate { get; set; }
        public string? MaritalStatusCode { get; set; }
        public int ChildrenCount { get; set; }
        public string? AddressKtp { get; set; }
        public string? AddressDomicile { get; set; }
        public string? BpjsTkNo { get; set; }
        public string? BpjsKesNo { get; set; }
        public string? BankAccountNo { get; set; }
        public string? PositionCode { get; set; }
        public string? OtherPosition { get; set; }
        public string? ChiefCode { get; set; }
        public Guid? DepartmentId { get; set; }
        public string? DepartmentCode { get; set; }
        public Guid? OfficeId { get; set; }
        public string? OfficeCode { get; set; }
        public string? SubRedempCode { get; set; }
        public DateOnly? DateOfWork { get; set; }
        public string? SkNumber { get; set; }
        public DateOnly? SkDate { get; set; }
        public DateOnly? SkExpiredDate { get; set; }
        public string? SkFormatCode { get; set; }
        public string? LicenseName { get; set; }
        public DateOnly? LicenseExpiredDate { get; set; }
        public string? LicenseStatusCode { get; set; }
        public bool BitReportToOjk { get; set; }
        public string? Remarks { get; set; }
        public int ApprovalStatus { get; set; }
        public int CurrentStepOrder { get; set; }
        public int TotalSteps { get; set; }
        public Guid? ApprovalInstanceId { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? SubmittedBy { get; set; }
        public DateTime? FinalizedAt { get; set; }
        public string? FinalizedBy { get; set; }
        public string? StatusRemarks { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}

// =============================================================================
// 3. Authorized Signature Repository (MI_Signatures + Unique Default 1..4 Guard)
// =============================================================================
public sealed class MiSignatureRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Signatures";
    public const string MenuCode = "MI_SIGNATURES";

    public async Task<MiListResultDto<MiSignatureDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (Name LIKE @Search OR Position LIKE @Search OR DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Signatures WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<SignatureRow>(new CommandDefinition($"""
            SELECT * FROM dbo.MI_Signatures WHERE {where}
            ORDER BY BitIsDefault1 DESC, BitIsDefault2 DESC, BitIsDefault3 DESC, BitIsDefault4 DESC, Name ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiSignatureDto>(
            new PagedResponse<MiSignatureDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiSignatureDto> CreateAsync(UpsertMiSignatureRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Signatory Name is required.");
        if (string.IsNullOrWhiteSpace(req.Position)) throw new ValidationException("Position is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_SIG", "SIG", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Signatures
                (Id, DocumentNumber, Name, Position, BitIsDefault1, BitIsDefault2, BitIsDefault3, BitIsDefault4, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @Name, @Position, @BitIsDefault1, @BitIsDefault2, @BitIsDefault3, @BitIsDefault4, @Remarks,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new
        {
            Id = id, DocNo = docNo, Name = req.Name.Trim(), Position = req.Position.Trim(),
            req.BitIsDefault1, req.BitIsDefault2, req.BitIsDefault3, req.BitIsDefault4,
            Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Signature {req.Name.Trim()}", req.Position.Trim()), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiSignatureDto> UpdateAsync(Guid id, UpsertMiSignatureRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Signatory Name is required.");
        if (string.IsNullOrWhiteSpace(req.Position)) throw new ValidationException("Position is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ApprovalStatus FROM dbo.MI_Signatures WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Signature not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Signatures can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Signatures
            SET Name = @Name, Position = @Position, BitIsDefault1 = @BitIsDefault1, BitIsDefault2 = @BitIsDefault2,
                BitIsDefault3 = @BitIsDefault3, BitIsDefault4 = @BitIsDefault4, Remarks = @Remarks,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new
        {
            Id = id, Name = req.Name.Trim(), Position = req.Position.Trim(),
            req.BitIsDefault1, req.BitIsDefault2, req.BitIsDefault3, req.BitIsDefault4,
            Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition(
            "SELECT ApprovalStatus FROM dbo.MI_Signatures WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Signature not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Signatures can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Signatures SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiSignatureDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Name, string Position)>(new CommandDefinition(
                    "SELECT DocumentNumber, Name, Position FROM dbo.MI_Signatures WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Signature not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Signature {m.Name}", m.Position), remarks, ct);
                break;
            case "approve":
                await GuardUniqueDefaultSlotsAsync(scope.Connection, scope.Transaction, id, ct);
                await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
                break;
            case "reject": await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            case "void": await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, remarks ?? string.Empty, ct); break;
            default: throw new ValidationException($"Unsupported action '{action}'.");
        }
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var r = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, async (conn, tx, id, token) =>
        {
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Name, string Position)>(new CommandDefinition(
                "SELECT DocumentNumber, Name, Position FROM dbo.MI_Signatures WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Signature not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Signature {m.Name}", m.Position);
        }, GuardUniqueDefaultSlotsAsync, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static async Task GuardUniqueDefaultSlotsAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var sig = await conn.QueryFirstOrDefaultAsync<(bool D1, bool D2, bool D3, bool D4)>(new CommandDefinition(
            "SELECT BitIsDefault1 AS D1, BitIsDefault2 AS D2, BitIsDefault3 AS D3, BitIsDefault4 AS D4 FROM dbo.MI_Signatures WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = id }, tx, cancellationToken: ct));
        await DapperApprovalEngine.EnsureSignatureDefaultSlotsUniqueAsync(conn, tx, id, sig.D1, sig.D2, sig.D3, sig.D4, ct);
    }

    private async Task<MiSignatureDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<SignatureRow>(new CommandDefinition(
            "SELECT * FROM dbo.MI_Signatures WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Signature not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiSignatureDto MapRow(SignatureRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Name, r.Position, r.BitIsDefault1, r.BitIsDefault2, r.BitIsDefault3, r.BitIsDefault4,
        r.Remarks, (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class SignatureRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Position { get; set; } = string.Empty;
        public bool BitIsDefault1 { get; set; }
        public bool BitIsDefault2 { get; set; }
        public bool BitIsDefault3 { get; set; }
        public bool BitIsDefault4 { get; set; }
        public string? Remarks { get; set; }
        public int ApprovalStatus { get; set; }
        public int CurrentStepOrder { get; set; }
        public int TotalSteps { get; set; }
        public Guid? ApprovalInstanceId { get; set; }
        public DateTime? SubmittedAt { get; set; }
        public string? SubmittedBy { get; set; }
        public DateTime? FinalizedAt { get; set; }
        public string? FinalizedBy { get; set; }
        public string? StatusRemarks { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}
