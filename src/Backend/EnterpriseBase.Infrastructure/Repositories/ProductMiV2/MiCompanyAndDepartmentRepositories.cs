using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;

namespace EnterpriseBase.Infrastructure.Repositories.ProductMiV2;

// =============================================================================
// 1. Company Repository (MI_Companies) — 100% Dapper
// =============================================================================
public sealed partial class MiCompanyRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Companies";
    public const string MenuCode = "MI_COMPANIES";

    [GeneratedRegex(@"^\d{15,16}$")]
    private static partial Regex NpwpDigitsRegex();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();

    public async Task<ActiveCompanySummaryDto> GetActivePrimaryAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        const string sql = """
            SELECT TOP 1
                c.Id, c.Code, c.Name, cur.Code AS DefaultCurrencyCode, c.MKBDCode, c.SinvestFundCode
            FROM dbo.MI_Companies c
            LEFT JOIN dbo.MI_Currencies cur ON cur.Id = c.DefaultCurrencyId
            WHERE c.IsDeleted = 0 AND c.ApprovalStatus = 2
            ORDER BY c.IsPrimary DESC, c.CreatedAt ASC;
            """;

        var row = await conn.QueryFirstOrDefaultAsync<ActiveCompanySummaryDto>(
            new CommandDefinition(sql, cancellationToken: ct));

        return row ?? new ActiveCompanySummaryDto(null, null, "Product MI — Asset Management", "IDR", null, null);
    }

    public async Task<MiListResultDto<MiCompanyDto>> GetListAsync(
        ApprovalStatus? status,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApproval, stepCount) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "c.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND c.ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (c.Code LIKE @Search OR c.Name LIKE @Search OR c.DocumentNumber LIKE @Search OR c.NPWP LIKE @Search OR c.MKBDCode LIKE @Search OR c.SinvestFundCode LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Companies c WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT
                c.*,
                cur.Code AS DefaultCurrencyCode
            FROM dbo.MI_Companies c
            LEFT JOIN dbo.MI_Currencies cur ON cur.Id = c.DefaultCurrencyId
            WHERE {where}
            ORDER BY c.IsPrimary DESC, c.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<CompanyRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiCompanyDto>(
            new PagedResponse<MiCompanyDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiCompanyDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        return await LoadDtoAsync(conn, null, actor, id, ct);
    }

    public async Task<MiCompanyDto> CreateAsync(UpsertMiCompanyRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var npwp = NormalizeNpwp(req.NPWP);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueAndPrimaryRulesAsync(scope.Connection, scope.Transaction, code, req.IsPrimary, null, ct);

        var docNo = await sequenceService.NextAsync("MI_COMPANY", "CMP", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string insertSql = """
            INSERT INTO dbo.MI_Companies
                (Id, DocumentNumber, Code, Name, NPWP, NoIDPJK, ContactPerson, EmailCP, Phone, Fax, Address,
                 DirectorOne, DirectorTwo, DirectorThree, MKBDCode, SinvestFundCode, PPEMinimalMKBD, MIMinimalMKBD,
                 DefaultCurrencyId, IsPrimary, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @NPWP, @NoIDPJK, @ContactPerson, @EmailCP, @Phone, @Fax, @Address,
                 @DirectorOne, @DirectorTwo, @DirectorThree, @MKBDCode, @SinvestFundCode, @PPEMinimalMKBD, @MIMinimalMKBD,
                 @DefaultCurrencyId, @IsPrimary, 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(insertSql, new
        {
            Id = id,
            DocumentNumber = docNo,
            Code = code,
            Name = req.Name.Trim(),
            NPWP = npwp,
            NoIDPJK = TrimOrNull(req.NoIDPJK),
            ContactPerson = TrimOrNull(req.ContactPerson),
            EmailCP = TrimOrNull(req.EmailCP),
            Phone = TrimOrNull(req.Phone),
            Fax = TrimOrNull(req.Fax),
            Address = TrimOrNull(req.Address),
            DirectorOne = TrimOrNull(req.DirectorOne),
            DirectorTwo = TrimOrNull(req.DirectorTwo),
            DirectorThree = TrimOrNull(req.DirectorThree),
            MKBDCode = TrimOrNull(req.MKBDCode),
            SinvestFundCode = TrimOrNull(req.SinvestFundCode),
            req.PPEMinimalMKBD,
            req.MIMinimalMKBD,
            req.DefaultCurrencyId,
            req.IsPrimary,
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction,
                new MiApprovalTarget(TableName, MenuCode, id, docNo, $"{code} — {req.Name.Trim()}", $"MKBD: {req.MKBDCode ?? "-"} • S-INVEST: {req.SinvestFundCode ?? "-"}"),
                null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCompanyDto> UpdateAsync(Guid id, UpsertMiCompanyRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var npwp = NormalizeNpwp(req.NPWP);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<(int ApprovalStatus, string DocumentNumber)>(
            new CommandDefinition("SELECT ApprovalStatus, DocumentNumber FROM dbo.MI_Companies WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (string.IsNullOrEmpty(existing.DocumentNumber))
            throw new NotFoundException("Company record not found.");
        if (existing.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)existing.ApprovalStatus}.");

        await EnsureUniqueAndPrimaryRulesAsync(scope.Connection, scope.Transaction, code, req.IsPrimary, id, ct);

        const string sql = """
            UPDATE dbo.MI_Companies
            SET Code = @Code, Name = @Name, NPWP = @NPWP, NoIDPJK = @NoIDPJK,
                ContactPerson = @ContactPerson, EmailCP = @EmailCP, Phone = @Phone, Fax = @Fax, Address = @Address,
                DirectorOne = @DirectorOne, DirectorTwo = @DirectorTwo, DirectorThree = @DirectorThree,
                MKBDCode = @MKBDCode, SinvestFundCode = @SinvestFundCode,
                PPEMinimalMKBD = @PPEMinimalMKBD, MIMinimalMKBD = @MIMinimalMKBD,
                DefaultCurrencyId = @DefaultCurrencyId, IsPrimary = @IsPrimary,
                UpdatedAt = @Now, UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            Code = code,
            Name = req.Name.Trim(),
            NPWP = npwp,
            NoIDPJK = TrimOrNull(req.NoIDPJK),
            ContactPerson = TrimOrNull(req.ContactPerson),
            EmailCP = TrimOrNull(req.EmailCP),
            Phone = TrimOrNull(req.Phone),
            Fax = TrimOrNull(req.Fax),
            Address = TrimOrNull(req.Address),
            DirectorOne = TrimOrNull(req.DirectorOne),
            DirectorTwo = TrimOrNull(req.DirectorTwo),
            DirectorThree = TrimOrNull(req.DirectorThree),
            MKBDCode = TrimOrNull(req.MKBDCode),
            SinvestFundCode = TrimOrNull(req.SinvestFundCode),
            req.PPEMinimalMKBD,
            req.MIMinimalMKBD,
            req.DefaultCurrencyId,
            req.IsPrimary,
            Now = DateTime.UtcNow,
            User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Companies WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Company record not found.");

        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be deleted. Use Void for Approved records.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Companies SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiCompanyDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCompanyDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await GuardPrimaryOnApproveAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCompanyDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCompanyDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, reason, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var result = await approvalEngine.BulkActionAsync(
            TableName, req.Ids, req.Action, req.Remarks,
            LoadSubmitTargetAsync,
            GuardPrimaryOnApproveAsync,
            ct);
        return MiRepositoryHelpers.MapBulkResult(result);
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, string? MKBDCode, string? SinvestFundCode)>(
            new CommandDefinition("SELECT DocumentNumber, Code, Name, MKBDCode, SinvestFundCode FROM dbo.MI_Companies WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Company record not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", $"MKBD: {row.MKBDCode ?? "-"} • S-INVEST: {row.SinvestFundCode ?? "-"}");
    }

    private static async Task GuardPrimaryOnApproveAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var isPrimary = await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition("SELECT IsPrimary FROM dbo.MI_Companies WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (!isPrimary) return;

        var existingPrimary = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Companies WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND IsPrimary = 1 AND Id <> @Id;", new { Id = id }, tx, cancellationToken: ct));
        if (existingPrimary > 0)
            throw new ConflictException("Another active Approved Primary Company already exists. Void the current Primary Company before approving a new one.");
    }

    private static async Task EnsureUniqueAndPrimaryRulesAsync(IDbConnection conn, IDbTransaction tx, string code, bool isPrimary, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_Companies WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND (@ExcludeId IS NULL OR Id <> @ExcludeId);",
            new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Company Code '{code}' already exists in an active record.");

        if (isPrimary)
        {
            var dupPrimary = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.MI_Companies WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND IsPrimary = 1 AND (@ExcludeId IS NULL OR Id <> @ExcludeId);",
                new { ExcludeId = excludeId }, tx, cancellationToken: ct));
            if (dupPrimary > 0)
                throw new ConflictException("An Approved Primary Company already exists. Void the existing Primary Company first or uncheck 'Primary Company'.");
        }
    }

    private static void ValidateRequest(UpsertMiCompanyRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Company Code and Name are required.");
        if (req.PPEMinimalMKBD < 0 || req.MIMinimalMKBD < 0)
            throw new ValidationException("Minimal MKBD amounts cannot be negative.");
        if (!string.IsNullOrWhiteSpace(req.NPWP))
        {
            var digits = NormalizeNpwp(req.NPWP)!;
            if (!NpwpDigitsRegex().IsMatch(digits))
                throw new ValidationException("NPWP must contain 15 or 16 numeric digits.");
        }
        if (!string.IsNullOrWhiteSpace(req.EmailCP) && !EmailRegex().IsMatch(req.EmailCP.Trim()))
            throw new ValidationException("Contact Person Email format is invalid.");
    }

    private static string? NormalizeNpwp(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        return new string(raw.Where(char.IsDigit).ToArray());
    }

    private static string? TrimOrNull(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async Task<MiCompanyDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, Services.ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT c.*, cur.Code AS DefaultCurrencyCode
            FROM dbo.MI_Companies c
            LEFT JOIN dbo.MI_Currencies cur ON cur.Id = c.DefaultCurrencyId
            WHERE c.Id = @Id AND c.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<CompanyRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Company record not found.");
        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiCompanyDto MapRow(CompanyRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.NPWP, r.NoIDPJK, r.ContactPerson, r.EmailCP, r.Phone, r.Fax, r.Address,
        r.DirectorOne, r.DirectorTwo, r.DirectorThree, r.MKBDCode, r.SinvestFundCode, r.PPEMinimalMKBD, r.MIMinimalMKBD,
        r.DefaultCurrencyId, r.DefaultCurrencyCode, r.IsPrimary,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class CompanyRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? NPWP { get; set; }
        public string? NoIDPJK { get; set; }
        public string? ContactPerson { get; set; }
        public string? EmailCP { get; set; }
        public string? Phone { get; set; }
        public string? Fax { get; set; }
        public string? Address { get; set; }
        public string? DirectorOne { get; set; }
        public string? DirectorTwo { get; set; }
        public string? DirectorThree { get; set; }
        public string? MKBDCode { get; set; }
        public string? SinvestFundCode { get; set; }
        public decimal PPEMinimalMKBD { get; set; }
        public decimal MIMinimalMKBD { get; set; }
        public Guid? DefaultCurrencyId { get; set; }
        public string? DefaultCurrencyCode { get; set; }
        public bool IsPrimary { get; set; }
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
// 2. Department Repository (MI_Departments) — 100% Dapper + Restructure
// =============================================================================
public sealed class MiDepartmentRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Departments";
    public const string MenuCode = "MI_DEPARTMENTS";

    public async Task<IReadOnlyList<MiLookupOptionDto>> GetParentGroupOptionsAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        const string sql = """
            SELECT Id, Code, Name, HierarchyPath AS Extra
            FROM dbo.MI_Departments
            WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2) AND IsGroup = 1
            ORDER BY HierarchyPath ASC, Code ASC;
            """;
        return (await conn.QueryAsync<MiLookupOptionDto>(new CommandDefinition(sql, cancellationToken: ct))).ToList();
    }

    public async Task<MiListResultDto<MiDepartmentDto>> GetListAsync(
        ApprovalStatus? status,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApproval, stepCount) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "d.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND d.ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (d.Code LIKE @Search OR d.Name LIKE @Search OR d.DocumentNumber LIKE @Search OR d.HierarchyPath LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Departments d WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT
                d.*,
                p.Code AS ParentCode,
                p.Name AS ParentName
            FROM dbo.MI_Departments d
            LEFT JOIN dbo.MI_Departments p ON p.Id = d.ParentId
            WHERE {where}
            ORDER BY d.HierarchyPath ASC, d.Depth ASC, d.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<DepartmentRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiDepartmentDto>(
            new PagedResponse<MiDepartmentDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiDepartmentDto> CreateAsync(UpsertMiDepartmentRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Department Code and Name are required.");

        var code = req.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_Departments WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Department Code '{code}' already exists.");

        var (depth, path) = await ComputePathAndValidateParentAsync(scope.Connection, scope.Transaction, null, code, req.ParentId, ct);
        var docNo = await sequenceService.NextAsync("MI_DEPT", "DPT", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_Departments
                (Id, DocumentNumber, Code, Name, IsGroup, Level, ParentId, Depth, HierarchyPath, ShowInFinance,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @IsGroup, @Level, @ParentId, @Depth, @HierarchyPath, @ShowInFinance,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            Code = code,
            Name = req.Name.Trim(),
            req.IsGroup,
            Level = req.Level > 0 ? req.Level : depth + 1,
            req.ParentId,
            Depth = depth,
            HierarchyPath = path,
            req.ShowInFinance,
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction,
                new MiApprovalTarget(TableName, MenuCode, id, docNo, $"{code} — {req.Name.Trim()}", $"Path: {path} • Group: {(req.IsGroup ? "Yes" : "No")}"),
                null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiDepartmentDto> UpdateAsync(Guid id, UpsertMiDepartmentRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Department Code and Name are required.");

        var code = req.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Departments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Department not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)status}.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_Departments WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND Id <> @Id;",
            new { Code = code, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Department Code '{code}' already exists.");

        var (depth, path) = await ComputePathAndValidateParentAsync(scope.Connection, scope.Transaction, id, code, req.ParentId, ct);

        const string sql = """
            UPDATE dbo.MI_Departments
            SET Code = @Code, Name = @Name, IsGroup = @IsGroup, Level = @Level,
                ParentId = @ParentId, Depth = @Depth, HierarchyPath = @HierarchyPath, ShowInFinance = @ShowInFinance,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            Code = code,
            Name = req.Name.Trim(),
            req.IsGroup,
            Level = req.Level > 0 ? req.Level : depth + 1,
            req.ParentId,
            Depth = depth,
            HierarchyPath = path,
            req.ShowInFinance,
            User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Departments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Department not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' departments can be deleted.");

        var hasChildren = await scope.Connection.ExecuteScalarAsync<int>(
            new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Departments WHERE ParentId = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (hasChildren > 0)
            throw new ConflictException("Cannot delete a parent department that still has child departments.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Departments SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return true;
    }

    /// <summary>
    /// Modernized equivalent of ProductMI Department Restructure:
    /// Recalculates Depth, Level, and HierarchyPath across all active departments inside one transaction.
    /// </summary>
    public async Task<RestructureDepartmentResultDto> RestructureAsync(CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var nodes = (await scope.Connection.QueryAsync<(Guid Id, string Code, Guid? ParentId, int Depth, string HierarchyPath)>(
            new CommandDefinition("SELECT Id, Code, ParentId, Depth, HierarchyPath FROM dbo.MI_Departments WHERE IsDeleted = 0;", transaction: scope.Transaction, cancellationToken: ct))).ToList();

        var byId = nodes.ToDictionary(n => n.Id);
        int updated = 0;
        int maxDepth = 0;
        var user = currentUser.Username ?? "system";

        foreach (var node in nodes)
        {
            var visited = new HashSet<Guid> { node.Id };
            var chain = new Stack<string>();
            chain.Push(node.Code);
            var currParent = node.ParentId;
            int depth = 0;

            while (currParent.HasValue && byId.TryGetValue(currParent.Value, out var parent))
            {
                if (!visited.Add(parent.Id))
                    throw new ConflictException($"Circular hierarchy detected involving Department '{node.Code}'.");
                chain.Push(parent.Code);
                depth++;
                currParent = parent.ParentId;
            }

            var newPath = "/" + string.Join('/', chain);
            if (depth > maxDepth) maxDepth = depth;

            if (node.Depth != depth || !string.Equals(node.HierarchyPath, newPath, StringComparison.Ordinal))
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE dbo.MI_Departments SET Depth = @Depth, Level = @Level, HierarchyPath = @Path, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;",
                    new { Depth = depth, Level = depth + 1, Path = newPath, User = user, node.Id },
                    scope.Transaction, cancellationToken: ct));
                updated++;
            }
        }

        await scope.CommitAsync(ct);
        return new RestructureDepartmentResultDto(updated, maxDepth, DateTime.UtcNow);
    }

    public async Task<MiDepartmentDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiDepartmentDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiDepartmentDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiDepartmentDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.VoidAsync(scope.Connection, scope.Transaction, TableName, id, reason, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBulkActionResultDto> BulkActionAsync(MiBulkActionRequest req, CancellationToken ct = default)
    {
        var result = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, LoadSubmitTargetAsync, null, ct);
        return MiRepositoryHelpers.MapBulkResult(result);
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, string HierarchyPath, bool IsGroup)>(
            new CommandDefinition("SELECT DocumentNumber, Code, Name, HierarchyPath, IsGroup FROM dbo.MI_Departments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Department not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", $"Path: {row.HierarchyPath} • Group: {(row.IsGroup ? "Yes" : "No")}");
    }

    private static async Task<(int Depth, string HierarchyPath)> ComputePathAndValidateParentAsync(
        IDbConnection conn, IDbTransaction tx, Guid? selfId, string code, Guid? parentId, CancellationToken ct)
    {
        if (!parentId.HasValue)
            return (0, $"/{code}");

        if (selfId.HasValue && parentId.Value == selfId.Value)
            throw new ValidationException("Department cannot be its own parent.");

        var parent = await conn.QueryFirstOrDefaultAsync<(Guid Id, bool IsGroup, int Depth, string HierarchyPath, Guid? ParentId)>(
            new CommandDefinition("SELECT Id, IsGroup, Depth, HierarchyPath, ParentId FROM dbo.MI_Departments WHERE Id = @Id AND IsDeleted = 0;", new { Id = parentId.Value }, tx, cancellationToken: ct));

        if (parent.Id == Guid.Empty)
            throw new ValidationException("Selected Parent Department was not found.");
        if (!parent.IsGroup)
            throw new ValidationException("Parent Department must have 'Is Group' enabled.");

        // Cycle check walking up ancestors
        if (selfId.HasValue)
        {
            var cursor = parent.ParentId;
            var guard = 0;
            while (cursor.HasValue && guard++ < 50)
            {
                if (cursor.Value == selfId.Value)
                    throw new ValidationException("Circular department hierarchy is not allowed.");
                cursor = await conn.ExecuteScalarAsync<Guid?>(
                    new CommandDefinition("SELECT ParentId FROM dbo.MI_Departments WHERE Id = @Id;", new { Id = cursor.Value }, tx, cancellationToken: ct));
            }
        }

        var parentPath = string.IsNullOrWhiteSpace(parent.HierarchyPath) ? "" : parent.HierarchyPath.TrimEnd('/');
        return (parent.Depth + 1, $"{parentPath}/{code}");
    }

    private async Task<MiDepartmentDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, Services.ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT d.*, p.Code AS ParentCode, p.Name AS ParentName
            FROM dbo.MI_Departments d
            LEFT JOIN dbo.MI_Departments p ON p.Id = d.ParentId
            WHERE d.Id = @Id AND d.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<DepartmentRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Department not found.");
        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiDepartmentDto MapRow(DepartmentRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.IsGroup, r.Level, r.ParentId, r.ParentCode, r.ParentName,
        r.Depth, r.HierarchyPath, r.ShowInFinance,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class DepartmentRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool IsGroup { get; set; }
        public int Level { get; set; }
        public Guid? ParentId { get; set; }
        public string? ParentCode { get; set; }
        public string? ParentName { get; set; }
        public int Depth { get; set; }
        public string HierarchyPath { get; set; } = string.Empty;
        public bool ShowInFinance { get; set; }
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
