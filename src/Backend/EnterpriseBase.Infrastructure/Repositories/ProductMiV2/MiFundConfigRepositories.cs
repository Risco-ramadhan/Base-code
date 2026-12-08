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
// 3a. Fund Index Assignment Repository (MI_FundIndices)
// =============================================================================
public sealed class MiFundIndexRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_FundIndices";
    public const string MenuCode = "MI_FUND_INDICES";

    public async Task<MiListResultDto<MiFundIndexDto>> GetListAsync(
        ApprovalStatus? status, Guid? fundId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "fi.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND fi.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fundId.HasValue) { where += " AND fi.FundId = @FundId"; param.Add("FundId", fundId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (f.Code LIKE @Search OR idx.Code LIKE @Search OR fi.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_FundIndices fi INNER JOIN dbo.MI_Funds f ON f.Id = fi.FundId INNER JOIN dbo.MI_Indices idx ON idx.Id = fi.IndexId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<FundIndexRow>(new CommandDefinition($"""
            SELECT fi.*, f.Code AS FundCode, f.Name AS FundName, idx.Code AS IndexCode, idx.Name AS IndexName
            FROM dbo.MI_FundIndices fi
            INNER JOIN dbo.MI_Funds f ON f.Id = fi.FundId
            INNER JOIN dbo.MI_Indices idx ON idx.Id = fi.IndexId
            WHERE {where}
            ORDER BY f.Code ASC, fi.IsPrimary DESC, idx.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiFundIndexDto>(
            new PagedResponse<MiFundIndexDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiFundIndexDto> CreateAsync(UpsertMiFundIndexRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_FundIndices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND FundId = @FundId AND IndexId = @IndexId;", new { req.FundId, req.IndexId }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("This Fund & Index pairing already exists.");

        if (req.IsPrimary)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundIndices SET IsPrimary = 0 WHERE FundId = @FundId AND IsDeleted = 0;", new { req.FundId }, scope.Transaction, cancellationToken: ct));
        }

        var docNo = await sequenceService.NextAsync("MI_FIX", "FIX", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundIndices (Id, DocumentNumber, FundId, IndexId, IsPrimary, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @FundId, @IndexId, @IsPrimary, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.FundId, req.IndexId, req.IsPrimary, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Fund Index {docNo}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundIndexDto> UpdateAsync(Guid id, UpsertMiFundIndexRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundIndices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Fund Index not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Fund Index entries can be edited.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_FundIndices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND FundId = @FundId AND IndexId = @IndexId AND Id <> @Id;", new { req.FundId, req.IndexId, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("Duplicate active Fund & Index pairing.");

        if (req.IsPrimary)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundIndices SET IsPrimary = 0 WHERE FundId = @FundId AND Id <> @Id AND IsDeleted = 0;", new { req.FundId, Id = id }, scope.Transaction, cancellationToken: ct));
        }

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundIndices SET FundId = @FundId, IndexId = @IndexId, IsPrimary = @IsPrimary, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.FundId, req.IndexId, req.IsPrimary, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundIndices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Fund Index not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundIndices SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundIndexDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string FCode, string ICode)>(new CommandDefinition("SELECT fi.DocumentNumber, f.Code AS FCode, idx.Code AS ICode FROM dbo.MI_FundIndices fi INNER JOIN dbo.MI_Funds f ON f.Id = fi.FundId INNER JOIN dbo.MI_Indices idx ON idx.Id = fi.IndexId WHERE fi.Id = @Id AND fi.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Fund Index not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Fund Index {m.FCode} / {m.ICode}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string FCode, string ICode)>(new CommandDefinition("SELECT fi.DocumentNumber, f.Code AS FCode, idx.Code AS ICode FROM dbo.MI_FundIndices fi INNER JOIN dbo.MI_Funds f ON f.Id = fi.FundId INNER JOIN dbo.MI_Indices idx ON idx.Id = fi.IndexId WHERE fi.Id = @Id AND fi.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Fund Index not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Fund Index {m.FCode} / {m.ICode}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiFundIndexDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<FundIndexRow>(new CommandDefinition("SELECT fi.*, f.Code AS FundCode, f.Name AS FundName, idx.Code AS IndexCode, idx.Name AS IndexName FROM dbo.MI_FundIndices fi INNER JOIN dbo.MI_Funds f ON f.Id = fi.FundId INNER JOIN dbo.MI_Indices idx ON idx.Id = fi.IndexId WHERE fi.Id = @Id AND fi.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Fund Index not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiFundIndexDto MapRow(FundIndexRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.FundId, r.FundCode, r.FundName, r.IndexId, r.IndexCode, r.IndexName, r.IsPrimary, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class FundIndexRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public Guid FundId { get; set; }
        public string FundCode { get; set; } = string.Empty;
        public string FundName { get; set; } = string.Empty;
        public Guid IndexId { get; set; }
        public string IndexCode { get; set; } = string.Empty;
        public string IndexName { get; set; } = string.Empty;
        public bool IsPrimary { get; set; }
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
// 3b. Composite Benchmark Weight Setup Repository (MI_FundIndexSetups)
// =============================================================================
public sealed class MiFundIndexSetupRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_FundIndexSetups";
    public const string MenuCode = "MI_FUND_INDICES";

    public async Task<MiListResultDto<MiFundIndexSetupDto>> GetListAsync(
        ApprovalStatus? status, DateOnly? effectiveDate, Guid? fundId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "fis.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND fis.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (effectiveDate.HasValue) { where += " AND fis.EffectiveDate = @EffectiveDate"; param.Add("EffectiveDate", effectiveDate.Value); }
        if (fundId.HasValue) { where += " AND fis.FundId = @FundId"; param.Add("FundId", fundId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (f.Code LIKE @Search OR idx.Code LIKE @Search OR fis.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_FundIndexSetups fis INNER JOIN dbo.MI_Funds f ON f.Id = fis.FundId INNER JOIN dbo.MI_Indices idx ON idx.Id = fis.IndexId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<FundIndexSetupRow>(new CommandDefinition($"""
            SELECT fis.*, f.Code AS FundCode, f.Name AS FundName, idx.Code AS IndexCode, idx.Name AS IndexName
            FROM dbo.MI_FundIndexSetups fis
            INNER JOIN dbo.MI_Funds f ON f.Id = fis.FundId
            INNER JOIN dbo.MI_Indices idx ON idx.Id = fis.IndexId
            WHERE {where}
            ORDER BY fis.EffectiveDate DESC, f.Code ASC, fis.WeightPercent DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiFundIndexSetupDto>(
            new PagedResponse<MiFundIndexSetupDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<IReadOnlyList<FundIndexWeightCheckDto>> CheckWeightsAsync(DateOnly effectiveDate, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<(Guid FundId, string FundCode, string FundName, int IndexCount, decimal TotalWeightPercent)>(new CommandDefinition("""
            SELECT f.Id AS FundId, f.Code AS FundCode, f.Name AS FundName,
                   COUNT(fis.Id) AS IndexCount,
                   COALESCE(SUM(fis.WeightPercent), 0) AS TotalWeightPercent
            FROM dbo.MI_Funds f
            LEFT JOIN dbo.MI_FundIndexSetups fis
                ON fis.FundId = f.Id AND fis.IsDeleted = 0 AND fis.ApprovalStatus = 2 AND fis.EffectiveDate = @Date
            WHERE f.IsDeleted = 0 AND f.ApprovalStatus = 2
            GROUP BY f.Id, f.Code, f.Name
            ORDER BY f.Code ASC;
            """, new { Date = effectiveDate }, cancellationToken: ct))).ToList();

        return rows.Select(r => new FundIndexWeightCheckDto(
            effectiveDate, r.FundId, r.FundCode, r.FundName, r.IndexCount, r.TotalWeightPercent,
            Math.Abs(r.TotalWeightPercent - 100m) <= 0.01m)).ToList();
    }

    public async Task<MiFundIndexSetupDto> CreateAsync(UpsertMiFundIndexSetupRequest req, CancellationToken ct = default)
    {
        if (req.WeightPercent is < 0 or > 100) throw new ValidationException("Weight Percent must be between 0% and 100%.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_FundIndexSetups WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND EffectiveDate = @EffectiveDate AND FundId = @FundId AND IndexId = @IndexId;", new { req.EffectiveDate, req.FundId, req.IndexId }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("Duplicate active benchmark weight entry for this Date, Fund, and Index.");

        var docNo = await sequenceService.NextAsync("MI_FIS", "FIS", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundIndexSetups (Id, DocumentNumber, EffectiveDate, FundId, IndexId, WeightPercent, TaxPercent, AdditionalPercent, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @EffectiveDate, @FundId, @IndexId, @WeightPercent, @TaxPercent, @AdditionalPercent, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.EffectiveDate, req.FundId, req.IndexId, req.WeightPercent, req.TaxPercent, req.AdditionalPercent, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Benchmark Weight ({req.EffectiveDate:yyyy-MM-dd})", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundIndexSetupDto> UpdateAsync(Guid id, UpsertMiFundIndexSetupRequest req, CancellationToken ct = default)
    {
        if (req.WeightPercent is < 0 or > 100) throw new ValidationException("Weight Percent must be between 0% and 100%.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundIndexSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Benchmark weight setup not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundIndexSetups
            SET EffectiveDate = @EffectiveDate, FundId = @FundId, IndexId = @IndexId,
                WeightPercent = @WeightPercent, TaxPercent = @TaxPercent, AdditionalPercent = @AdditionalPercent,
                Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new { Id = id, req.EffectiveDate, req.FundId, req.IndexId, req.WeightPercent, req.TaxPercent, req.AdditionalPercent, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundIndexSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundIndexSetups SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundIndexSetupDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string FCode, string ICode)>(new CommandDefinition("SELECT fis.DocumentNumber, f.Code AS FCode, idx.Code AS ICode FROM dbo.MI_FundIndexSetups fis INNER JOIN dbo.MI_Funds f ON f.Id = fis.FundId INNER JOIN dbo.MI_Indices idx ON idx.Id = fis.IndexId WHERE fis.Id = @Id AND fis.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Entry not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Benchmark {m.FCode} / {m.ICode}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string FCode, string ICode)>(new CommandDefinition("SELECT fis.DocumentNumber, f.Code AS FCode, idx.Code AS ICode FROM dbo.MI_FundIndexSetups fis INNER JOIN dbo.MI_Funds f ON f.Id = fis.FundId INNER JOIN dbo.MI_Indices idx ON idx.Id = fis.IndexId WHERE fis.Id = @Id AND fis.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Entry not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Benchmark {m.FCode} / {m.ICode}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiFundIndexSetupDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<FundIndexSetupRow>(new CommandDefinition("SELECT fis.*, f.Code AS FundCode, f.Name AS FundName, idx.Code AS IndexCode, idx.Name AS IndexName FROM dbo.MI_FundIndexSetups fis INNER JOIN dbo.MI_Funds f ON f.Id = fis.FundId INNER JOIN dbo.MI_Indices idx ON idx.Id = fis.IndexId WHERE fis.Id = @Id AND fis.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiFundIndexSetupDto MapRow(FundIndexSetupRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.EffectiveDate, r.FundId, r.FundCode, r.FundName, r.IndexId, r.IndexCode, r.IndexName,
        r.WeightPercent, r.TaxPercent, r.AdditionalPercent, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class FundIndexSetupRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly EffectiveDate { get; set; }
        public Guid FundId { get; set; }
        public string FundCode { get; set; } = string.Empty;
        public string FundName { get; set; } = string.Empty;
        public Guid IndexId { get; set; }
        public string IndexCode { get; set; } = string.Empty;
        public string IndexName { get; set; } = string.Empty;
        public decimal WeightPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal AdditionalPercent { get; set; }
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
// 4. Fund Cash Reference Repository (MI_FundCashRefs)
// =============================================================================
public sealed class MiFundCashRefRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_FundCashRefs";
    public const string MenuCode = "MI_FUND_CASH_REFS";

    public async Task<MiListResultDto<MiFundCashRefDto>> GetListAsync(
        ApprovalStatus? status, Guid? fundId, string? accountType, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "fcr.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND fcr.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fundId.HasValue) { where += " AND fcr.FundId = @FundId"; param.Add("FundId", fundId.Value); }
        if (!string.IsNullOrWhiteSpace(accountType)) { where += " AND fcr.AccountType = @AccountType"; param.Add("AccountType", accountType.Trim()); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (fcr.Code LIKE @Search OR fcr.Name LIKE @Search OR fcr.BankAccountNo LIKE @Search OR f.Code LIKE @Search OR fcr.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_FundCashRefs fcr INNER JOIN dbo.MI_Funds f ON f.Id = fcr.FundId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<FundCashRefRow>(new CommandDefinition($"""
            SELECT fcr.*, f.Code AS FundCode, f.Name AS FundName, c.Code AS CurrencyCode,
                   bb.Code AS BankBranchCode, bb.Name AS BankBranchName, a.Code AS AgentCode
            FROM dbo.MI_FundCashRefs fcr
            INNER JOIN dbo.MI_Funds f ON f.Id = fcr.FundId
            INNER JOIN dbo.MI_Currencies c ON c.Id = fcr.CurrencyId
            INNER JOIN dbo.MI_BankBranches bb ON bb.Id = fcr.BankBranchId
            LEFT JOIN dbo.MI_Agents a ON a.Id = fcr.AgentId
            WHERE {where}
            ORDER BY f.Code ASC, fcr.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiFundCashRefDto>(
            new PagedResponse<MiFundCashRefDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiFundCashRefDto> CreateAsync(UpsertMiFundCashRefRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Cash Ref Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Cash Ref Name is required.");
        if (string.IsNullOrWhiteSpace(req.BankAccountNo)) throw new ValidationException("Bank Account No is required.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_FundCashRefs WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND FundId = @FundId AND Code = @Code;", new { req.FundId, Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Cash Ref code '{code}' already exists for this Fund.");

        var docNo = await sequenceService.NextAsync("MI_FCR", "FCR", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundCashRefs
                (Id, DocumentNumber, Code, Name, FundId, AccountType, CurrencyId, BankBranchId, BankAccountNo, BankAccountName,
                 SafeKeepingAccountNo, AgentId, FundJournalAccountLabel, IsPublic, IsDefaultInvestment, DefaultAutoDebit, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @Code, @Name, @FundId, @AccountType, @CurrencyId, @BankBranchId, @BankAccountNo, @BankAccountName,
                 @SafeKeepingAccountNo, @AgentId, @FundJournalAccountLabel, @IsPublic, @IsDefaultInvestment, @DefaultAutoDebit, @Remarks,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new
        {
            Id = id, DocNo = docNo, Code = code, Name = req.Name.Trim(), req.FundId,
            AccountType = string.IsNullOrWhiteSpace(req.AccountType) ? "Operating" : req.AccountType.Trim(),
            req.CurrencyId, req.BankBranchId, BankAccountNo = req.BankAccountNo.Trim(), BankAccountName = req.BankAccountName?.Trim(),
            SafeKeepingAccountNo = req.SafeKeepingAccountNo?.Trim(), req.AgentId, FundJournalAccountLabel = req.FundJournalAccountLabel?.Trim(),
            req.IsPublic, req.IsDefaultInvestment, req.DefaultAutoDebit, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Cash Ref {code} — {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundCashRefDto> UpdateAsync(Guid id, UpsertMiFundCashRefRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Cash Ref Code is required.");
        if (string.IsNullOrWhiteSpace(req.BankAccountNo)) throw new ValidationException("Bank Account No is required.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundCashRefs WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Fund Cash Ref not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Cash Ref records can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundCashRefs SET
                Code = @Code, Name = @Name, FundId = @FundId, AccountType = @AccountType, CurrencyId = @CurrencyId,
                BankBranchId = @BankBranchId, BankAccountNo = @BankAccountNo, BankAccountName = @BankAccountName,
                SafeKeepingAccountNo = @SafeKeepingAccountNo, AgentId = @AgentId, FundJournalAccountLabel = @FundJournalAccountLabel,
                IsPublic = @IsPublic, IsDefaultInvestment = @IsDefaultInvestment, DefaultAutoDebit = @DefaultAutoDebit,
                Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new
        {
            Id = id, Code = code, Name = req.Name.Trim(), req.FundId, AccountType = req.AccountType.Trim(),
            req.CurrencyId, req.BankBranchId, BankAccountNo = req.BankAccountNo.Trim(), BankAccountName = req.BankAccountName?.Trim(),
            SafeKeepingAccountNo = req.SafeKeepingAccountNo?.Trim(), req.AgentId, FundJournalAccountLabel = req.FundJournalAccountLabel?.Trim(),
            req.IsPublic, req.IsDefaultInvestment, req.DefaultAutoDebit, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundCashRefs WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Fund Cash Ref not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Cash Ref records can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundCashRefs SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundCashRefDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_FundCashRefs WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Fund Cash Ref not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Cash Ref {m.Code} — {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_FundCashRefs WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Fund Cash Ref not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Cash Ref {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiFundCashRefDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<FundCashRefRow>(new CommandDefinition("""
            SELECT fcr.*, f.Code AS FundCode, f.Name AS FundName, c.Code AS CurrencyCode,
                   bb.Code AS BankBranchCode, bb.Name AS BankBranchName, a.Code AS AgentCode
            FROM dbo.MI_FundCashRefs fcr
            INNER JOIN dbo.MI_Funds f ON f.Id = fcr.FundId
            INNER JOIN dbo.MI_Currencies c ON c.Id = fcr.CurrencyId
            INNER JOIN dbo.MI_BankBranches bb ON bb.Id = fcr.BankBranchId
            LEFT JOIN dbo.MI_Agents a ON a.Id = fcr.AgentId
            WHERE fcr.Id = @Id AND fcr.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Fund Cash Ref not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiFundCashRefDto MapRow(FundCashRefRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.FundId, r.FundCode, r.FundName, r.AccountType,
        r.CurrencyId, r.CurrencyCode, r.BankBranchId, r.BankBranchCode, r.BankBranchName,
        r.BankAccountNo, r.BankAccountName, r.SafeKeepingAccountNo, r.AgentId, r.AgentCode,
        r.FundJournalAccountLabel, r.IsPublic, r.IsDefaultInvestment, r.DefaultAutoDebit, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class FundCashRefRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public Guid FundId { get; set; }
        public string FundCode { get; set; } = string.Empty;
        public string FundName { get; set; } = string.Empty;
        public string AccountType { get; set; } = string.Empty;
        public Guid CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public Guid BankBranchId { get; set; }
        public string BankBranchCode { get; set; } = string.Empty;
        public string BankBranchName { get; set; } = string.Empty;
        public string BankAccountNo { get; set; } = string.Empty;
        public string? BankAccountName { get; set; }
        public string? SafeKeepingAccountNo { get; set; }
        public Guid? AgentId { get; set; }
        public string? AgentCode { get; set; }
        public string? FundJournalAccountLabel { get; set; }
        public bool IsPublic { get; set; }
        public bool IsDefaultInvestment { get; set; }
        public bool DefaultAutoDebit { get; set; }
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
// 5a. Switching Fund Matrix Repository (MI_SwitchingFunds)
// =============================================================================
public sealed class MiSwitchingFundRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_SwitchingFunds";
    public const string MenuCode = "MI_SWITCHING_CUTOFF";

    public static void ValidateRequest(UpsertMiSwitchingFundRequest req)
    {
        if (req.FundFromId == req.FundToId)
            throw new ValidationException("Fund From and Fund To cannot be the same Fund.");
    }

    public async Task<MiListResultDto<MiSwitchingFundDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "sw.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND sw.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (ff.Code LIKE @Search OR ft.Code LIKE @Search OR sw.SwitchType LIKE @Search OR sw.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_SwitchingFunds sw INNER JOIN dbo.MI_Funds ff ON ff.Id = sw.FundFromId INNER JOIN dbo.MI_Funds ft ON ft.Id = sw.FundToId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<SwitchingRow>(new CommandDefinition($"""
            SELECT sw.*, ff.Code AS FundFromCode, ff.Name AS FundFromName, ft.Code AS FundToCode, ft.Name AS FundToName
            FROM dbo.MI_SwitchingFunds sw
            INNER JOIN dbo.MI_Funds ff ON ff.Id = sw.FundFromId
            INNER JOIN dbo.MI_Funds ft ON ft.Id = sw.FundToId
            WHERE {where}
            ORDER BY ff.Code ASC, ft.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiSwitchingFundDto>(
            new PagedResponse<MiSwitchingFundDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiSwitchingFundDto> CreateAsync(UpsertMiSwitchingFundRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var swType = string.IsNullOrWhiteSpace(req.SwitchType) ? "APERD" : req.SwitchType.Trim();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_SwitchingFunds WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND FundFromId = @FundFromId AND FundToId = @FundToId AND SwitchType = @SwitchType;", new { req.FundFromId, req.FundToId, SwitchType = swType }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("This Fund switching pair already exists.");

        var docNo = await sequenceService.NextAsync("MI_SWF", "SWF", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_SwitchingFunds (Id, DocumentNumber, FundFromId, FundToId, SwitchType, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @FundFromId, @FundToId, @SwitchType, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.FundFromId, req.FundToId, SwitchType = swType, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Switching Rule {docNo}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiSwitchingFundDto> UpdateAsync(Guid id, UpsertMiSwitchingFundRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_SwitchingFunds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Switching rule not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' switching rules can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_SwitchingFunds SET FundFromId = @FundFromId, FundToId = @FundToId, SwitchType = @SwitchType, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.FundFromId, req.FundToId, SwitchType = req.SwitchType.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_SwitchingFunds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Switching rule not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' switching rules can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_SwitchingFunds SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiSwitchingFundDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string FFrom, string FTo)>(new CommandDefinition("SELECT sw.DocumentNumber, ff.Code AS FFrom, ft.Code AS FTo FROM dbo.MI_SwitchingFunds sw INNER JOIN dbo.MI_Funds ff ON ff.Id = sw.FundFromId INNER JOIN dbo.MI_Funds ft ON ft.Id = sw.FundToId WHERE sw.Id = @Id AND sw.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Switching rule not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Switch {m.FFrom} -> {m.FTo}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string FFrom, string FTo)>(new CommandDefinition("SELECT sw.DocumentNumber, ff.Code AS FFrom, ft.Code AS FTo FROM dbo.MI_SwitchingFunds sw INNER JOIN dbo.MI_Funds ff ON ff.Id = sw.FundFromId INNER JOIN dbo.MI_Funds ft ON ft.Id = sw.FundToId WHERE sw.Id = @Id AND sw.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Switching rule not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Switch {m.FFrom} -> {m.FTo}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiSwitchingFundDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<SwitchingRow>(new CommandDefinition("SELECT sw.*, ff.Code AS FundFromCode, ff.Name AS FundFromName, ft.Code AS FundToCode, ft.Name AS FundToName FROM dbo.MI_SwitchingFunds sw INNER JOIN dbo.MI_Funds ff ON ff.Id = sw.FundFromId INNER JOIN dbo.MI_Funds ft ON ft.Id = sw.FundToId WHERE sw.Id = @Id AND sw.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Switching rule not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiSwitchingFundDto MapRow(SwitchingRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.FundFromId, r.FundFromCode, r.FundFromName, r.FundToId, r.FundToCode, r.FundToName, r.SwitchType, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class SwitchingRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public Guid FundFromId { get; set; }
        public string FundFromCode { get; set; } = string.Empty;
        public string FundFromName { get; set; } = string.Empty;
        public Guid FundToId { get; set; }
        public string FundToCode { get; set; } = string.Empty;
        public string FundToName { get; set; } = string.Empty;
        public string SwitchType { get; set; } = string.Empty;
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
// 5b. APERD / DSC Cut-Off Date Repository (MI_CutOffDateAperdDscs)
// =============================================================================
public sealed class MiCutOffDateAperdDscRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_CutOffDateAperdDscs";
    public const string MenuCode = "MI_SWITCHING_CUTOFF";

    public async Task<MiListResultDto<MiCutOffDateAperdDscDto>> GetListAsync(
        ApprovalStatus? status, Guid? agentId, Guid? fundId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "c.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND c.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (agentId.HasValue) { where += " AND c.AgentId = @AgentId"; param.Add("AgentId", agentId.Value); }
        if (fundId.HasValue) { where += " AND c.FundId = @FundId"; param.Add("FundId", fundId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (a.Code LIKE @Search OR f.Code LIKE @Search OR c.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_CutOffDateAperdDscs c INNER JOIN dbo.MI_Agents a ON a.Id = c.AgentId INNER JOIN dbo.MI_Funds f ON f.Id = c.FundId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<CutoffRow>(new CommandDefinition($"""
            SELECT c.*, a.Code AS AgentCode, a.Name AS AgentName, f.Code AS FundCode, f.Name AS FundName
            FROM dbo.MI_CutOffDateAperdDscs c
            INNER JOIN dbo.MI_Agents a ON a.Id = c.AgentId
            INNER JOIN dbo.MI_Funds f ON f.Id = c.FundId
            WHERE {where}
            ORDER BY c.CutoffDate DESC, a.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiCutOffDateAperdDscDto>(
            new PagedResponse<MiCutOffDateAperdDscDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiCutOffDateAperdDscDto> CreateAsync(UpsertMiCutOffDateAperdDscRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_CutOffDateAperdDscs WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND CutoffDate = @CutoffDate AND AgentId = @AgentId AND FundId = @FundId;", new { req.CutoffDate, req.AgentId, req.FundId }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("Duplicate active Cut-Off Date rule for this Date, Agent, and Fund.");

        var docNo = await sequenceService.NextAsync("MI_CUT", "CUT", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_CutOffDateAperdDscs (Id, DocumentNumber, CutoffDate, AgentId, FundId, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @CutoffDate, @AgentId, @FundId, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.CutoffDate, req.AgentId, req.FundId, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"APERD Cut-Off ({req.CutoffDate:yyyy-MM-dd})", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCutOffDateAperdDscDto> UpdateAsync(Guid id, UpsertMiCutOffDateAperdDscRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_CutOffDateAperdDscs WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Cut-Off Date entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_CutOffDateAperdDscs SET CutoffDate = @CutoffDate, AgentId = @AgentId, FundId = @FundId, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.CutoffDate, req.AgentId, req.FundId, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_CutOffDateAperdDscs WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Cut-Off Date entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_CutOffDateAperdDscs SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiCutOffDateAperdDscDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly CutoffDate, string ACode)>(new CommandDefinition("SELECT c.DocumentNumber, c.CutoffDate, a.Code AS ACode FROM dbo.MI_CutOffDateAperdDscs c INNER JOIN dbo.MI_Agents a ON a.Id = c.AgentId WHERE c.Id = @Id AND c.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Cut-Off entry not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Cut-Off {m.ACode} ({m.CutoffDate:yyyy-MM-dd})", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly CutoffDate, string ACode)>(new CommandDefinition("SELECT c.DocumentNumber, c.CutoffDate, a.Code AS ACode FROM dbo.MI_CutOffDateAperdDscs c INNER JOIN dbo.MI_Agents a ON a.Id = c.AgentId WHERE c.Id = @Id AND c.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Cut-Off entry not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Cut-Off {m.ACode} ({m.CutoffDate:yyyy-MM-dd})", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiCutOffDateAperdDscDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<CutoffRow>(new CommandDefinition("SELECT c.*, a.Code AS AgentCode, a.Name AS AgentName, f.Code AS FundCode, f.Name AS FundName FROM dbo.MI_CutOffDateAperdDscs c INNER JOIN dbo.MI_Agents a ON a.Id = c.AgentId INNER JOIN dbo.MI_Funds f ON f.Id = c.FundId WHERE c.Id = @Id AND c.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Cut-Off entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiCutOffDateAperdDscDto MapRow(CutoffRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.CutoffDate, r.AgentId, r.AgentCode, r.AgentName, r.FundId, r.FundCode, r.FundName, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class CutoffRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly CutoffDate { get; set; }
        public Guid AgentId { get; set; }
        public string AgentCode { get; set; } = string.Empty;
        public string AgentName { get; set; } = string.Empty;
        public Guid FundId { get; set; }
        public string FundCode { get; set; } = string.Empty;
        public string FundName { get; set; } = string.Empty;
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
