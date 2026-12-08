using System.Data;
using System.Globalization;
using ClosedXML.Excel;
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
// 7a. Master Index Repository (MI_Indices)
// =============================================================================
public sealed class MiIndexRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Indices";
    public const string MenuCode = "MI_INDICES";

    public async Task<MiListResultDto<MiIndexDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "idx.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND idx.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (idx.Code LIKE @Search OR idx.Name LIKE @Search OR idx.Provider LIKE @Search OR idx.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Indices idx WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<IndexRow>(new CommandDefinition($"""
            SELECT idx.*, (SELECT COUNT(1) FROM dbo.MI_InstrumentIndices ii WHERE ii.IndexId = idx.Id AND ii.IsDeleted = 0) AS ConstituentCount
            FROM dbo.MI_Indices idx WHERE {where}
            ORDER BY idx.Code ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiIndexDto>(
            new PagedResponse<MiIndexDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiIndexDto> CreateAsync(UpsertMiIndexRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Index Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Index Name is required.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Indices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code;", new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Index code '{code}' already exists.");

        var docNo = await sequenceService.NextAsync("MI_IDX", "IDX", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Indices (Id, DocumentNumber, Code, Name, Provider, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @Code, @Name, @Provider, @Description, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, Code = code, Name = req.Name.Trim(), Provider = req.Provider?.Trim(), Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Index {code} — {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiIndexDto> UpdateAsync(Guid id, UpsertMiIndexRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Index Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Index Name is required.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Indices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Index not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' indices can be edited.");
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Indices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND Id <> @Id;", new { Code = code, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Index code '{code}' already exists.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Indices SET Code = @Code, Name = @Name, Provider = @Provider, Description = @Description, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, Code = code, Name = req.Name.Trim(), Provider = req.Provider?.Trim(), Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Indices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Index not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' indices can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_Indices SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiIndexDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Indices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Index not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Index {m.Code} — {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Indices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Index not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Index {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiIndexDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<IndexRow>(new CommandDefinition("""
            SELECT idx.*, (SELECT COUNT(1) FROM dbo.MI_InstrumentIndices ii WHERE ii.IndexId = idx.Id AND ii.IsDeleted = 0) AS ConstituentCount
            FROM dbo.MI_Indices idx WHERE idx.Id = @Id AND idx.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Index not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiIndexDto MapRow(IndexRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.Provider, r.Description, r.ConstituentCount,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class IndexRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Provider { get; set; }
        public string? Description { get; set; }
        public int ConstituentCount { get; set; }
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
// 7b. Instrument Index Constituents Repository (MI_InstrumentIndices + Weight Check)
// =============================================================================
public sealed class MiInstrumentIndexRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_InstrumentIndices";
    public const string MenuCode = "MI_INDICES";

    public async Task<MiListResultDto<MiInstrumentIndexDto>> GetListAsync(
        ApprovalStatus? status, DateOnly? effectiveDate, Guid? indexId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "ii.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ii.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (effectiveDate.HasValue) { where += " AND ii.EffectiveDate = @EffectiveDate"; param.Add("EffectiveDate", effectiveDate.Value); }
        if (indexId.HasValue) { where += " AND ii.IndexId = @IndexId"; param.Add("IndexId", indexId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (idx.Code LIKE @Search OR i.Code LIKE @Search OR i.Name LIKE @Search OR ii.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_InstrumentIndices ii INNER JOIN dbo.MI_Indices idx ON idx.Id = ii.IndexId INNER JOIN dbo.MI_Instruments i ON i.Id = ii.InstrumentId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<InstIdxRow>(new CommandDefinition($"""
            SELECT ii.*, idx.Code AS IndexCode, idx.Name AS IndexName, i.Code AS InstrumentCode, i.Name AS InstrumentName
            FROM dbo.MI_InstrumentIndices ii
            INNER JOIN dbo.MI_Indices idx ON idx.Id = ii.IndexId
            INNER JOIN dbo.MI_Instruments i ON i.Id = ii.InstrumentId
            WHERE {where}
            ORDER BY ii.EffectiveDate DESC, idx.Code ASC, ii.WeightPercent DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiInstrumentIndexDto>(
            new PagedResponse<MiInstrumentIndexDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<IReadOnlyList<IndexWeightCheckDto>> CheckWeightsAsync(DateOnly effectiveDate, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<(Guid IndexId, string IndexCode, string IndexName, int ConstituentCount, decimal TotalWeightPercent)>(new CommandDefinition("""
            SELECT idx.Id AS IndexId, idx.Code AS IndexCode, idx.Name AS IndexName,
                   COUNT(ii.Id) AS ConstituentCount,
                   COALESCE(SUM(ii.WeightPercent), 0) AS TotalWeightPercent
            FROM dbo.MI_Indices idx
            LEFT JOIN dbo.MI_InstrumentIndices ii
                ON ii.IndexId = idx.Id AND ii.IsDeleted = 0 AND ii.ApprovalStatus = 2 AND ii.EffectiveDate = @Date
            WHERE idx.IsDeleted = 0 AND idx.ApprovalStatus = 2
            GROUP BY idx.Id, idx.Code, idx.Name
            ORDER BY idx.Code ASC;
            """, new { Date = effectiveDate }, cancellationToken: ct))).ToList();

        return rows.Select(r => new IndexWeightCheckDto(
            effectiveDate, r.IndexId, r.IndexCode, r.IndexName, r.ConstituentCount, r.TotalWeightPercent,
            Math.Abs(r.TotalWeightPercent - 100m) <= 0.01m)).ToList();
    }

    public async Task<MiInstrumentIndexDto> CreateAsync(UpsertMiInstrumentIndexRequest req, CancellationToken ct = default)
    {
        if (req.WeightPercent < 0 || req.WeightPercent > 100) throw new ValidationException("Weight Percent must be between 0% and 100%.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_InstrumentIndices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND EffectiveDate = @Date AND IndexId = @IndexId AND InstrumentId = @InstId;", new { Date = req.EffectiveDate, req.IndexId, InstId = req.InstrumentId }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("Duplicate active constituent entry for this date, index, and instrument.");

        var marketCap = req.MarketCap > 0 ? req.MarketCap : req.SharesForIndex * req.LastPrice;
        var docNo = await sequenceService.NextAsync("MI_IIX", "IIX", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_InstrumentIndices
                (Id, DocumentNumber, EffectiveDate, IndexId, InstrumentId, SharesForIndex, LastPrice, MarketCap, WeightPercent, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @EffectiveDate, @IndexId, @InstrumentId, @SharesForIndex, @LastPrice, @MarketCap, @WeightPercent, @Remarks,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.EffectiveDate, req.IndexId, req.InstrumentId, req.SharesForIndex, req.LastPrice, MarketCap = marketCap, req.WeightPercent, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Index Constituent ({req.EffectiveDate:yyyy-MM-dd})", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiInstrumentIndexDto> UpdateAsync(Guid id, UpsertMiInstrumentIndexRequest req, CancellationToken ct = default)
    {
        if (req.WeightPercent < 0 || req.WeightPercent > 100) throw new ValidationException("Weight Percent must be between 0% and 100%.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_InstrumentIndices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Instrument Index entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' constituent entries can be edited.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_InstrumentIndices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND EffectiveDate = @Date AND IndexId = @IndexId AND InstrumentId = @InstId AND Id <> @Id;", new { Date = req.EffectiveDate, req.IndexId, InstId = req.InstrumentId, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("Duplicate active constituent entry for this date, index, and instrument.");

        var marketCap = req.MarketCap > 0 ? req.MarketCap : req.SharesForIndex * req.LastPrice;
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_InstrumentIndices
            SET EffectiveDate = @EffectiveDate, IndexId = @IndexId, InstrumentId = @InstrumentId,
                SharesForIndex = @SharesForIndex, LastPrice = @LastPrice, MarketCap = @MarketCap,
                WeightPercent = @WeightPercent, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new { Id = id, req.EffectiveDate, req.IndexId, req.InstrumentId, req.SharesForIndex, req.LastPrice, MarketCap = marketCap, req.WeightPercent, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_InstrumentIndices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Instrument Index entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_InstrumentIndices SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiInstrumentIndexDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string IdxCode, string InstCode)>(new CommandDefinition("SELECT ii.DocumentNumber, idx.Code AS IdxCode, i.Code AS InstCode FROM dbo.MI_InstrumentIndices ii INNER JOIN dbo.MI_Indices idx ON idx.Id = ii.IndexId INNER JOIN dbo.MI_Instruments i ON i.Id = ii.InstrumentId WHERE ii.Id = @Id AND ii.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Entry not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"{m.IdxCode} / {m.InstCode}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string IdxCode, string InstCode)>(new CommandDefinition("SELECT ii.DocumentNumber, idx.Code AS IdxCode, i.Code AS InstCode FROM dbo.MI_InstrumentIndices ii INNER JOIN dbo.MI_Indices idx ON idx.Id = ii.IndexId INNER JOIN dbo.MI_Instruments i ON i.Id = ii.InstrumentId WHERE ii.Id = @Id AND ii.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Entry not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"{m.IdxCode} / {m.InstCode}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiInstrumentIndexDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<InstIdxRow>(new CommandDefinition("""
            SELECT ii.*, idx.Code AS IndexCode, idx.Name AS IndexName, i.Code AS InstrumentCode, i.Name AS InstrumentName
            FROM dbo.MI_InstrumentIndices ii
            INNER JOIN dbo.MI_Indices idx ON idx.Id = ii.IndexId
            INNER JOIN dbo.MI_Instruments i ON i.Id = ii.InstrumentId
            WHERE ii.Id = @Id AND ii.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Instrument Index entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiInstrumentIndexDto MapRow(InstIdxRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.EffectiveDate, r.IndexId, r.IndexCode, r.IndexName, r.InstrumentId, r.InstrumentCode, r.InstrumentName,
        r.SharesForIndex, r.LastPrice, r.MarketCap, r.WeightPercent, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class InstIdxRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly EffectiveDate { get; set; }
        public Guid IndexId { get; set; }
        public string IndexCode { get; set; } = string.Empty;
        public string IndexName { get; set; } = string.Empty;
        public Guid InstrumentId { get; set; }
        public string InstrumentCode { get; set; } = string.Empty;
        public string InstrumentName { get; set; } = string.Empty;
        public decimal SharesForIndex { get; set; }
        public decimal LastPrice { get; set; }
        public decimal MarketCap { get; set; }
        public decimal WeightPercent { get; set; }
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
// 8. Benchmark Index Repository (MI_BenchmarkIndices + Benchmark Control + Excel)
// =============================================================================
public sealed class MiBenchmarkIndexRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_BenchmarkIndices";
    public const string MenuCode = "MI_BENCHMARK_INDICES";

    public async Task<HolidayCheckResultDto> CheckHolidayAsync(DateOnly date, CancellationToken ct = default)
    {
        var isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var desc = await conn.ExecuteScalarAsync<string?>(new CommandDefinition("""
            SELECT TOP 1 CONCAT(m.Code, ': ', h.Description)
            FROM dbo.MI_MarketHolidays h INNER JOIN dbo.MI_Markets m ON m.Id = h.MarketId
            WHERE h.IsDeleted = 0 AND h.ApprovalStatus = 2 AND h.HolidayDate = @Date;
            """, new { Date = date }, cancellationToken: ct));
        return new HolidayCheckResultDto(!string.IsNullOrWhiteSpace(desc), isWeekend, desc);
    }

    public async Task<BenchmarkControlResultDto> GetControlAsync(DateOnly reportDate, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);

        const string sql = """
            SELECT COUNT(1) FROM dbo.MI_Indices WHERE IsDeleted = 0 AND ApprovalStatus = 2;

            SELECT idx.Id AS IndexId, idx.Code AS IndexCode, idx.Name AS IndexName,
                   lastB.PriceDate AS LastAvailableDate, lastB.CloseInd AS LastCloseInd
            FROM dbo.MI_Indices idx
            OUTER APPLY (
                SELECT TOP 1 b.PriceDate, b.CloseInd
                FROM dbo.MI_BenchmarkIndices b
                WHERE b.IndexId = idx.Id AND b.IsDeleted = 0 AND b.ApprovalStatus = 2 AND b.PriceDate < @ReportDate
                ORDER BY b.PriceDate DESC
            ) lastB
            WHERE idx.IsDeleted = 0 AND idx.ApprovalStatus = 2
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.MI_BenchmarkIndices cur
                  WHERE cur.IndexId = idx.Id AND cur.IsDeleted = 0 AND cur.ApprovalStatus IN (0, 1, 2) AND cur.PriceDate = @ReportDate
              )
            ORDER BY idx.Code ASC;

            SELECT PriceDate,
                   COUNT(1) AS SubmittedCount,
                   SUM(CASE WHEN ApprovalStatus = 2 THEN 1 ELSE 0 END) AS ApprovedCount
            FROM dbo.MI_BenchmarkIndices
            WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2)
              AND PriceDate >= DATEADD(DAY, -14, @ReportDate) AND PriceDate <= @ReportDate
            GROUP BY PriceDate
            ORDER BY PriceDate DESC;
            """;

        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, new { ReportDate = reportDate }, cancellationToken: ct));
        var totalActive = await multi.ReadFirstAsync<int>();
        var missing = (await multi.ReadAsync<BenchmarkMissingItemDto>()).ToList();
        var daily = (await multi.ReadAsync<BenchmarkDailyCountDto>()).ToList();

        return new BenchmarkControlResultDto(reportDate, totalActive, missing.Count, missing, daily);
    }

    public async Task<MiListResultDto<MiBenchmarkIndexDto>> GetListAsync(
        ApprovalStatus? status, DateOnly? fromDate, DateOnly? toDate, Guid? indexId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "b.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND b.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fromDate.HasValue) { where += " AND b.PriceDate >= @FromDate"; param.Add("FromDate", fromDate.Value); }
        if (toDate.HasValue) { where += " AND b.PriceDate <= @ToDate"; param.Add("ToDate", toDate.Value); }
        if (indexId.HasValue) { where += " AND b.IndexId = @IndexId"; param.Add("IndexId", indexId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (idx.Code LIKE @Search OR idx.Name LIKE @Search OR b.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_BenchmarkIndices b INNER JOIN dbo.MI_Indices idx ON idx.Id = b.IndexId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<BenchmarkRow>(new CommandDefinition($"""
            SELECT b.*, idx.Code AS IndexCode, idx.Name AS IndexName
            FROM dbo.MI_BenchmarkIndices b
            INNER JOIN dbo.MI_Indices idx ON idx.Id = b.IndexId
            WHERE {where}
            ORDER BY b.PriceDate DESC, idx.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiBenchmarkIndexDto>(
            new PagedResponse<MiBenchmarkIndexDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiBenchmarkIndexDto> CreateAsync(UpsertMiBenchmarkIndexRequest req, CancellationToken ct = default)
    {
        if (req.CloseInd <= 0) throw new ValidationException("Closing Index Level (CloseInd) must be greater than 0.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_BenchmarkIndices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND PriceDate = @PriceDate AND IndexId = @IndexId;", new { req.PriceDate, req.IndexId }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("An active Benchmark Index entry already exists for this date and index.");

        var docNo = await sequenceService.NextAsync("MI_BMK", "BMK", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_BenchmarkIndices (Id, DocumentNumber, PriceDate, IndexId, CloseInd, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @PriceDate, @IndexId, @CloseInd, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.PriceDate, req.IndexId, req.CloseInd, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Benchmark {req.PriceDate:yyyy-MM-dd}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBenchmarkIndexDto> UpdateAsync(Guid id, UpsertMiBenchmarkIndexRequest req, CancellationToken ct = default)
    {
        if (req.CloseInd <= 0) throw new ValidationException("Closing Index Level (CloseInd) must be greater than 0.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BenchmarkIndices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Benchmark Index entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' benchmark entries can be edited.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_BenchmarkIndices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND PriceDate = @PriceDate AND IndexId = @IndexId AND Id <> @Id;", new { req.PriceDate, req.IndexId, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("Duplicate active Benchmark Index entry for this date and index.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_BenchmarkIndices SET PriceDate = @PriceDate, IndexId = @IndexId, CloseInd = @CloseInd, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.PriceDate, req.IndexId, req.CloseInd, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BenchmarkIndices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Benchmark Index entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' benchmark entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_BenchmarkIndices SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiBenchmarkIndexDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly PriceDate, string Code)>(new CommandDefinition("SELECT b.DocumentNumber, b.PriceDate, idx.Code FROM dbo.MI_BenchmarkIndices b INNER JOIN dbo.MI_Indices idx ON idx.Id = b.IndexId WHERE b.Id = @Id AND b.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Benchmark Index not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Benchmark {m.Code} ({m.PriceDate:yyyy-MM-dd})", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly PriceDate, string Code)>(new CommandDefinition("SELECT b.DocumentNumber, b.PriceDate, idx.Code FROM dbo.MI_BenchmarkIndices b INNER JOIN dbo.MI_Indices idx ON idx.Id = b.IndexId WHERE b.Id = @Id AND b.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Benchmark Index not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Benchmark {m.Code} ({m.PriceDate:yyyy-MM-dd})", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    public byte[] BuildImportTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("BenchmarkIndices");
        ws.Cell(1, 1).Value = "PriceDate";
        ws.Cell(1, 2).Value = "IndexCode";
        ws.Cell(1, 3).Value = "CloseInd";
        ws.Cell(1, 4).Value = "Remarks";
        ws.Row(1).Style.Font.Bold = true;
        ws.Cell(2, 1).Value = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ws.Cell(2, 2).Value = "IHSG";
        ws.Cell(2, 3).Value = 7350.25m;
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<MiSimpleImportResultDto> ImportExcelAsync(Stream stream, bool submitImmediately, CancellationToken ct = default)
    {
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();
        var rows = ws.RangeUsed()?.RowsUsed().Skip(1).ToList() ?? [];
        var errors = new List<string>();
        var imported = 0;

        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var idxMap = (await conn.QueryAsync<(string Code, Guid Id)>(new CommandDefinition("SELECT Code, Id FROM dbo.MI_Indices WHERE IsDeleted = 0;", cancellationToken: ct)))
            .GroupBy(x => x.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            var rNum = row.RowNumber();
            var dateStr = row.Cell(1).GetFormattedString().Trim();
            var code = row.Cell(2).GetString().Trim().ToUpperInvariant();
            var closeStr = row.Cell(3).GetFormattedString().Trim();
            var remarks = row.Cell(4).GetString().Trim();
            if (string.IsNullOrWhiteSpace(dateStr) && string.IsNullOrWhiteSpace(code)) continue;

            if (!DateOnly.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var priceDate))
            { errors.Add($"Row {rNum}: Invalid PriceDate '{dateStr}'."); continue; }
            if (!idxMap.TryGetValue(code, out var idxId))
            { errors.Add($"Row {rNum}: Index '{code}' not found."); continue; }
            if (!decimal.TryParse(closeStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var closeInd))
            { errors.Add($"Row {rNum}: Invalid CloseInd '{closeStr}'."); continue; }

            try
            {
                await CreateAsync(new UpsertMiBenchmarkIndexRequest(priceDate, idxId, closeInd, remarks, submitImmediately), ct);
                imported++;
            }
            catch (Exception ex) { errors.Add($"Row {rNum}: {ex.Message}"); }
        }
        return new MiSimpleImportResultDto(rows.Count, imported, errors.Count, errors);
    }

    private async Task<MiBenchmarkIndexDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<BenchmarkRow>(new CommandDefinition("""
            SELECT b.*, idx.Code AS IndexCode, idx.Name AS IndexName
            FROM dbo.MI_BenchmarkIndices b INNER JOIN dbo.MI_Indices idx ON idx.Id = b.IndexId
            WHERE b.Id = @Id AND b.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Benchmark Index not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiBenchmarkIndexDto MapRow(BenchmarkRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.PriceDate, r.IndexId, r.IndexCode, r.IndexName, r.CloseInd, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class BenchmarkRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly PriceDate { get; set; }
        public Guid IndexId { get; set; }
        public string IndexCode { get; set; } = string.Empty;
        public string IndexName { get; set; } = string.Empty;
        public decimal CloseInd { get; set; }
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
