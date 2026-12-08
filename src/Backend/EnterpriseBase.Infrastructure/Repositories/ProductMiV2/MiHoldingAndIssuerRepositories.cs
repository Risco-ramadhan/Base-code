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
// 0. Unified Lookups Repository for Sub 2 (Bank & Counterparty)
// =============================================================================
public sealed class MiBankCounterpartyLookupRepository(ISqlConnectionFactory connectionFactory)
{
    public async Task<MiBankCounterpartyLookupsDto> GetLookupsAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);

        const string sql = """
            SELECT Id, Code, Name, CAST(NULL AS NVARCHAR(200)) AS Extra
            FROM dbo.MI_Holdings
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT i.Id, i.Code, i.Name, h.Code AS Extra
            FROM dbo.MI_Issuers i
            LEFT JOIN dbo.MI_Holdings h ON h.Id = i.HoldingId
            WHERE i.IsDeleted = 0 AND i.ApprovalStatus = 2
            ORDER BY i.Code ASC;

            SELECT Id, Code, Name, BICode AS Extra
            FROM dbo.MI_Banks
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT bb.Id, bb.Code, bb.Name, b.Code + N' • ' + bb.BranchType AS Extra
            FROM dbo.MI_BankBranches bb
            INNER JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE bb.IsDeleted = 0 AND bb.ApprovalStatus = 2 AND bb.IsEnabled = 1
            ORDER BY b.Code ASC, bb.Code ASC;

            SELECT Id, Code, Name, CountryCode AS Extra
            FROM dbo.MI_Markets
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT Id, Code, Name, Symbol AS Extra
            FROM dbo.MI_Currencies
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY IsBaseCurrency DESC, Code ASC;

            SELECT Id, Code, Name, CounterpartType AS Extra
            FROM dbo.MI_Counterparts
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT CategoryCode, Code, DescOne AS Label, SubType
            FROM dbo.MI_MasterValues
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
              AND CategoryCode IN (
                  N'Country', N'RoundingMode', N'BankCustodianType', N'InterestDaysType',
                  N'InterestPaymentType', N'PaymentModeOnMaturity', N'FundFeeType',
                  N'CounterpartType', N'BoardType', N'MVTaxType'
              )
            ORDER BY CategoryCode ASC, Priority ASC, Code ASC;
            """;

        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: ct));

        var holdings = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var issuers = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var banks = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var bankBranches = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var markets = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var currencies = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var counterparts = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var mvRows = (await multi.ReadAsync<(string CategoryCode, string Code, string Label, string? SubType)>()).ToList();

        var mvDict = mvRows
            .GroupBy(x => x.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<MiMasterValueOptionDto>)g.Select(x => new MiMasterValueOptionDto(x.Code, x.Label, x.SubType)).ToList(),
                StringComparer.OrdinalIgnoreCase);

        return new MiBankCounterpartyLookupsDto(
            holdings, issuers, banks, bankBranches, markets, currencies, counterparts, mvDict);
    }
}

// =============================================================================
// 1. Holding Repository (MI_Holdings) — 100% Dapper
// =============================================================================
public sealed class MiHoldingRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Holdings";
    public const string MenuCode = "MI_HOLDINGS";

    public async Task<MiListResultDto<MiHoldingDto>> GetListAsync(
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

        var where = "h.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND h.ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (h.Code LIKE @Search OR h.Name LIKE @Search OR h.DocumentNumber LIKE @Search OR h.Description LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Holdings h WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT
                h.*,
                (SELECT COUNT(1) FROM dbo.MI_Issuers i WHERE i.HoldingId = h.Id AND i.IsDeleted = 0) AS IssuerCount
            FROM dbo.MI_Holdings h
            WHERE {where}
            ORDER BY h.Code ASC, h.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<HoldingRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiHoldingDto>(
            new PagedResponse<MiHoldingDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiHoldingDto> CreateAsync(UpsertMiHoldingRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_HOLDING", "HLD", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_Holdings
                (Id, DocumentNumber, Code, Name, Description,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @Description,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            Code = code,
            Name = req.Name.Trim(),
            Description = TrimOrNull(req.Description),
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction,
                new MiApprovalTarget(TableName, MenuCode, id, docNo, $"{code} — {req.Name.Trim()}", TrimOrNull(req.Description)),
                null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiHoldingDto> UpdateAsync(Guid id, UpsertMiHoldingRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<(int ApprovalStatus, string DocumentNumber)>(
            new CommandDefinition("SELECT ApprovalStatus, DocumentNumber FROM dbo.MI_Holdings WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (string.IsNullOrEmpty(existing.DocumentNumber))
            throw new NotFoundException("Holding record not found.");
        if (existing.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)existing.ApprovalStatus}.");

        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Holdings
            SET Code = @Code, Name = @Name, Description = @Description, UpdatedAt = @Now, UpdatedBy = @User
            WHERE Id = @Id;
            """,
            new { Id = id, Code = code, Name = req.Name.Trim(), Description = TrimOrNull(req.Description), Now = DateTime.UtcNow, User = currentUser.Username ?? "system" },
            scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Holdings WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Holding record not found.");

        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' records can be deleted. Use Void for Approved records.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Holdings SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiHoldingDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiHoldingDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiHoldingDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiHoldingDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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

    private static void ValidateRequest(UpsertMiHoldingRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || req.Code.Trim().Length > 50)
            throw new ValidationException("Holding Code is required (max 50 characters).");
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Trim().Length > 200)
            throw new ValidationException("Holding Name is required (max 200 characters).");
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.MI_Holdings
            WHERE Code = @Code AND IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2)
              AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """, new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Holding Code '{code}' already exists in Draft, Pending, or Approved records.");
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, string? Description)>(
            new CommandDefinition("SELECT DocumentNumber, Code, Name, Description FROM dbo.MI_Holdings WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Holding record not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", row.Description);
    }

    private async Task<MiHoldingDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT
                h.*,
                (SELECT COUNT(1) FROM dbo.MI_Issuers i WHERE i.HoldingId = h.Id AND i.IsDeleted = 0) AS IssuerCount
            FROM dbo.MI_Holdings h
            WHERE h.Id = @Id AND h.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<HoldingRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Holding record not found.");

        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiHoldingDto MapRow(HoldingRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.Description, r.IssuerCount,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static string? TrimOrNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private sealed class HoldingRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int IssuerCount { get; set; }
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
// 2. Issuer Repository (MI_Issuers) — 100% Dapper
// =============================================================================
public sealed class MiIssuerRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Issuers";
    public const string MenuCode = "MI_ISSUERS";

    public async Task<MiListResultDto<MiIssuerDto>> GetListAsync(
        ApprovalStatus? status,
        Guid? holdingId,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApproval, stepCount) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "i.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND i.ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (holdingId.HasValue)
        {
            where += " AND i.HoldingId = @HoldingId";
            param.Add("HoldingId", holdingId.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (i.Code LIKE @Search OR i.Name LIKE @Search OR i.DocumentNumber LIKE @Search OR h.Code LIKE @Search OR h.Name LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"""
            SELECT COUNT(1)
            FROM dbo.MI_Issuers i
            LEFT JOIN dbo.MI_Holdings h ON h.Id = i.HoldingId
            WHERE {where};
            """, param, cancellationToken: ct));

        var sql = $"""
            SELECT
                i.*,
                h.Code AS HoldingCode,
                h.Name AS HoldingName
            FROM dbo.MI_Issuers i
            LEFT JOIN dbo.MI_Holdings h ON h.Id = i.HoldingId
            WHERE {where}
            ORDER BY i.Code ASC, i.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<IssuerRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiIssuerDto>(
            new PagedResponse<MiIssuerDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiIssuerDto> CreateAsync(UpsertMiIssuerRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_ISSUER", "ISS", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_Issuers
                (Id, DocumentNumber, Code, Name, HoldingId, Description,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @HoldingId, @Description,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            Code = code,
            Name = req.Name.Trim(),
            req.HoldingId,
            Description = TrimOrNull(req.Description),
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiIssuerDto> UpdateAsync(Guid id, UpsertMiIssuerRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<(int ApprovalStatus, string DocumentNumber)>(
            new CommandDefinition("SELECT ApprovalStatus, DocumentNumber FROM dbo.MI_Issuers WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (string.IsNullOrEmpty(existing.DocumentNumber))
            throw new NotFoundException("Issuer record not found.");
        if (existing.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)existing.ApprovalStatus}.");

        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Issuers
            SET Code = @Code, Name = @Name, HoldingId = @HoldingId, Description = @Description, UpdatedAt = @Now, UpdatedBy = @User
            WHERE Id = @Id;
            """,
            new { Id = id, Code = code, Name = req.Name.Trim(), req.HoldingId, Description = TrimOrNull(req.Description), Now = DateTime.UtcNow, User = currentUser.Username ?? "system" },
            scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Issuers WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Issuer record not found.");

        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' records can be deleted. Use Void for Approved records.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Issuers SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiIssuerDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiIssuerDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiIssuerDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiIssuerDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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

    private static void ValidateRequest(UpsertMiIssuerRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || req.Code.Trim().Length > 50)
            throw new ValidationException("Issuer Code is required (max 50 characters).");
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Trim().Length > 200)
            throw new ValidationException("Issuer Name is required (max 200 characters).");
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.MI_Issuers
            WHERE Code = @Code AND IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2)
              AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """, new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Issuer Code '{code}' already exists in Draft, Pending, or Approved records.");
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, string? HoldingCode)>(
            new CommandDefinition("""
                SELECT i.DocumentNumber, i.Code, i.Name, h.Code AS HoldingCode
                FROM dbo.MI_Issuers i
                LEFT JOIN dbo.MI_Holdings h ON h.Id = i.HoldingId
                WHERE i.Id = @Id AND i.IsDeleted = 0;
                """, new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Issuer record not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", $"Holding: {row.HoldingCode ?? "Standalone"}");
    }

    private async Task<MiIssuerDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT i.*, h.Code AS HoldingCode, h.Name AS HoldingName
            FROM dbo.MI_Issuers i
            LEFT JOIN dbo.MI_Holdings h ON h.Id = i.HoldingId
            WHERE i.Id = @Id AND i.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<IssuerRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Issuer record not found.");

        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiIssuerDto MapRow(IssuerRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.HoldingId, r.HoldingCode, r.HoldingName, r.Description,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static string? TrimOrNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private sealed class IssuerRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public Guid? HoldingId { get; set; }
        public string? HoldingCode { get; set; }
        public string? HoldingName { get; set; }
        public string? Description { get; set; }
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
