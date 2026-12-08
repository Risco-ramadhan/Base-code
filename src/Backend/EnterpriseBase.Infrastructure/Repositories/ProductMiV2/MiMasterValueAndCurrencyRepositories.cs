using System.Data;
using Dapper;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Common.Models;
using EnterpriseBase.Application.Features.ProductMiV2;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;

namespace EnterpriseBase.Infrastructure.Repositories.ProductMiV2;

// =============================================================================
// 3. Master Value Repository (MI_MasterValues) — 100% Dapper
// =============================================================================
public sealed class MiMasterValueRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_MasterValues";
    public const string MenuCode = "MI_MASTER_VALUES";

    public async Task<IReadOnlyList<string>> GetCategoriesAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        const string sql = """
            SELECT DISTINCT CategoryCode
            FROM dbo.MI_MasterValues
            WHERE IsDeleted = 0
            ORDER BY CategoryCode ASC;
            """;
        return (await conn.QueryAsync<string>(new CommandDefinition(sql, cancellationToken: ct))).ToList();
    }

    public async Task<MiListResultDto<MiMasterValueDto>> GetListAsync(
        ApprovalStatus? status,
        string? categoryCode,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApproval, stepCount) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (!string.IsNullOrWhiteSpace(categoryCode))
        {
            where += " AND CategoryCode = @CategoryCode";
            param.Add("CategoryCode", categoryCode.Trim());
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (CategoryCode LIKE @Search OR Code LIKE @Search OR DescOne LIKE @Search OR DescTwo LIKE @Search OR DocumentNumber LIKE @Search OR FrontCode LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_MasterValues WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT *
            FROM dbo.MI_MasterValues
            WHERE {where}
            ORDER BY CategoryCode ASC, Priority ASC, Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<MasterValueRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiMasterValueDto>(
            new PagedResponse<MiMasterValueDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiMasterValueDto> CreateAsync(UpsertMiMasterValueRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var cat = req.CategoryCode.Trim();
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_MasterValues WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND CategoryCode = @Cat AND Code = @Code;",
            new { Cat = cat, Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Master Value ({cat} / {code}) already exists.");

        var docNo = await sequenceService.NextAsync("MI_MASTERVAL", "MVR", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_MasterValues
                (Id, DocumentNumber, CategoryCode, SubType, Code, ParentCode, DescOne, DescTwo, DescThree,
                 Priority, Score, IsHighRisk, FrontCode, FrontSync,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @CategoryCode, @SubType, @Code, @ParentCode, @DescOne, @DescTwo, @DescThree,
                 @Priority, @Score, @IsHighRisk, @FrontCode, @FrontSync,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            CategoryCode = cat,
            SubType = TrimOrNull(req.SubType),
            Code = code,
            ParentCode = TrimOrNull(req.ParentCode),
            DescOne = req.DescOne.Trim(),
            DescTwo = TrimOrNull(req.DescTwo),
            DescThree = TrimOrNull(req.DescThree),
            req.Priority,
            req.Score,
            req.IsHighRisk,
            FrontCode = TrimOrNull(req.FrontCode),
            req.FrontSync,
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction,
                new MiApprovalTarget(TableName, MenuCode, id, docNo, $"{cat}: {code} — {req.DescOne.Trim()}", $"HighRisk: {(req.IsHighRisk ? "Yes" : "No")} • Score: {req.Score?.ToString("0.00") ?? "-"}"),
                null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMasterValueDto> UpdateAsync(Guid id, UpsertMiMasterValueRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var cat = req.CategoryCode.Trim();
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_MasterValues WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Master Value not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)status}.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_MasterValues WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND CategoryCode = @Cat AND Code = @Code AND Id <> @Id;",
            new { Cat = cat, Code = code, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Master Value ({cat} / {code}) already exists.");

        const string sql = """
            UPDATE dbo.MI_MasterValues
            SET CategoryCode = @CategoryCode, SubType = @SubType, Code = @Code, ParentCode = @ParentCode,
                DescOne = @DescOne, DescTwo = @DescTwo, DescThree = @DescThree,
                Priority = @Priority, Score = @Score, IsHighRisk = @IsHighRisk,
                FrontCode = @FrontCode, FrontSync = @FrontSync,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            CategoryCode = cat,
            SubType = TrimOrNull(req.SubType),
            Code = code,
            ParentCode = TrimOrNull(req.ParentCode),
            DescOne = req.DescOne.Trim(),
            DescTwo = TrimOrNull(req.DescTwo),
            DescThree = TrimOrNull(req.DescThree),
            req.Priority,
            req.Score,
            req.IsHighRisk,
            FrontCode = TrimOrNull(req.FrontCode),
            req.FrontSync,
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
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_MasterValues WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Master Value not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' records can be deleted.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_MasterValues SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiMasterValueDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMasterValueDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMasterValueDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMasterValueDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string CategoryCode, string Code, string DescOne, bool IsHighRisk)>(
            new CommandDefinition("SELECT DocumentNumber, CategoryCode, Code, DescOne, IsHighRisk FROM dbo.MI_MasterValues WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Master Value not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.CategoryCode}: {row.Code} — {row.DescOne}", $"HighRisk: {(row.IsHighRisk ? "Yes" : "No")}");
    }

    private static void ValidateRequest(UpsertMiMasterValueRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.CategoryCode) || string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.DescOne))
            throw new ValidationException("Category, Code, and Description 1 are required.");
    }

    private static string? TrimOrNull(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private async Task<MiMasterValueDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, Services.ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<MasterValueRow>(
            new CommandDefinition("SELECT * FROM dbo.MI_MasterValues WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Master Value not found.");
        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiMasterValueDto MapRow(MasterValueRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.CategoryCode, r.SubType, r.Code, r.ParentCode, r.DescOne, r.DescTwo, r.DescThree,
        r.Priority, r.Score, r.IsHighRisk, r.FrontCode, r.FrontSync,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class MasterValueRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string CategoryCode { get; set; } = string.Empty;
        public string? SubType { get; set; }
        public string Code { get; set; } = string.Empty;
        public string? ParentCode { get; set; }
        public string DescOne { get; set; } = string.Empty;
        public string? DescTwo { get; set; }
        public string? DescThree { get; set; }
        public int Priority { get; set; }
        public decimal? Score { get; set; }
        public bool IsHighRisk { get; set; }
        public string? FrontCode { get; set; }
        public bool FrontSync { get; set; }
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
// 4. Currency Repository (MI_Currencies) — 100% Dapper
// =============================================================================
public sealed class MiCurrencyRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Currencies";
    public const string MenuCode = "MI_CURRENCIES";

    public async Task<IReadOnlyList<MiLookupOptionDto>> GetApprovedLookupAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        const string sql = """
            SELECT Id, Code, Name, CASE WHEN IsBaseCurrency = 1 THEN 'BASE' ELSE Symbol END AS Extra
            FROM dbo.MI_Currencies
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY IsBaseCurrency DESC, Code ASC;
            """;
        return (await conn.QueryAsync<MiLookupOptionDto>(new CommandDefinition(sql, cancellationToken: ct))).ToList();
    }

    public async Task<MiListResultDto<MiCurrencyDto>> GetListAsync(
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

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (Code LIKE @Search OR Name LIKE @Search OR DocumentNumber LIKE @Search OR Symbol LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Currencies WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT *
            FROM dbo.MI_Currencies
            WHERE {where}
            ORDER BY IsBaseCurrency DESC, Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<CurrencyRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiCurrencyDto>(
            new PagedResponse<MiCurrencyDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiCurrencyDto> CreateAsync(UpsertMiCurrencyRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueAndBaseRulesAsync(scope.Connection, scope.Transaction, code, req.IsBaseCurrency, null, ct);

        var docNo = await sequenceService.NextAsync("MI_CURRENCY", "CUR", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_Currencies
                (Id, DocumentNumber, Code, Name, Symbol, DecimalPrecision, IsBaseCurrency,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @Symbol, @DecimalPrecision, @IsBaseCurrency,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            Code = code,
            Name = req.Name.Trim(),
            Symbol = string.IsNullOrWhiteSpace(req.Symbol) ? null : req.Symbol.Trim(),
            req.DecimalPrecision,
            req.IsBaseCurrency,
            Now = now,
            User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction,
                new MiApprovalTarget(TableName, MenuCode, id, docNo, $"{code} — {req.Name.Trim()}", $"Precision: {req.DecimalPrecision} • Base: {(req.IsBaseCurrency ? "Yes" : "No")}"),
                null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCurrencyDto> UpdateAsync(Guid id, UpsertMiCurrencyRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Currencies WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Currency not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)status}.");

        await EnsureUniqueAndBaseRulesAsync(scope.Connection, scope.Transaction, code, req.IsBaseCurrency, id, ct);

        const string sql = """
            UPDATE dbo.MI_Currencies
            SET Code = @Code, Name = @Name, Symbol = @Symbol, DecimalPrecision = @DecimalPrecision, IsBaseCurrency = @IsBaseCurrency,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            Code = code,
            Name = req.Name.Trim(),
            Symbol = string.IsNullOrWhiteSpace(req.Symbol) ? null : req.Symbol.Trim(),
            req.DecimalPrecision,
            req.IsBaseCurrency,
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
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Currencies WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Currency not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' currencies can be deleted.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Currencies SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiCurrencyDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCurrencyDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await GuardBaseCurrencyOnApproveAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCurrencyDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCurrencyDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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
        var result = await approvalEngine.BulkActionAsync(TableName, req.Ids, req.Action, req.Remarks, LoadSubmitTargetAsync, GuardBaseCurrencyOnApproveAsync, ct);
        return MiRepositoryHelpers.MapBulkResult(result);
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, bool IsBaseCurrency)>(
            new CommandDefinition("SELECT DocumentNumber, Code, Name, IsBaseCurrency FROM dbo.MI_Currencies WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Currency not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", $"Base Currency: {(row.IsBaseCurrency ? "Yes" : "No")}");
    }

    private static async Task GuardBaseCurrencyOnApproveAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var isBase = await conn.ExecuteScalarAsync<bool>(
            new CommandDefinition("SELECT IsBaseCurrency FROM dbo.MI_Currencies WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (!isBase) return;

        var existing = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Currencies WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND IsBaseCurrency = 1 AND Id <> @Id;", new { Id = id }, tx, cancellationToken: ct));
        if (existing > 0)
            throw new ConflictException("Another active Approved Base Currency already exists. Void it before approving a new Base Currency.");
    }

    private static async Task EnsureUniqueAndBaseRulesAsync(IDbConnection conn, IDbTransaction tx, string code, bool isBase, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_Currencies WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND (@ExcludeId IS NULL OR Id <> @ExcludeId);",
            new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Currency Code '{code}' already exists.");

        if (isBase)
        {
            var existing = await conn.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM dbo.MI_Currencies WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND IsBaseCurrency = 1 AND (@ExcludeId IS NULL OR Id <> @ExcludeId);",
                new { ExcludeId = excludeId }, tx, cancellationToken: ct));
            if (existing > 0)
                throw new ConflictException("An Approved Base Currency already exists.");
        }
    }

    private static void ValidateRequest(UpsertMiCurrencyRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || req.Code.Trim().Length is < 3 or > 10)
            throw new ValidationException("Currency Code must be 3–10 characters (e.g. IDR, USD, SGD).");
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Currency Name is required.");
        if (req.DecimalPrecision > 6)
            throw new ValidationException("Decimal Precision must be between 0 and 6.");
    }

    private async Task<MiCurrencyDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, Services.ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<CurrencyRow>(
            new CommandDefinition("SELECT * FROM dbo.MI_Currencies WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Currency not found.");
        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiCurrencyDto MapRow(CurrencyRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.Symbol, r.DecimalPrecision, r.IsBaseCurrency,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class CurrencyRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Symbol { get; set; }
        public byte DecimalPrecision { get; set; }
        public bool IsBaseCurrency { get; set; }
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
