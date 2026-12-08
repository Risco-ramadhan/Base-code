using System.Data;
using System.Text;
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
// 7a. Investor Risk Profile Score Repository (MI_RiskProfileScores)
// =============================================================================
public sealed class MiRiskProfileScoreRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_RiskProfileScores";
    public const string MenuCode = "MI_RISK_SCORES";

    public static void ValidateRange(decimal fromValue, decimal toValue)
    {
        if (fromValue < 0 || toValue < 0) throw new ValidationException("Score range values cannot be negative.");
        if (fromValue > toValue) throw new ValidationException("From Value cannot exceed To Value.");
    }

    public async Task<MiListResultDto<MiRiskProfileScoreDto>> GetListAsync(
        ApprovalStatus? status, int? investorType, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (investorType.HasValue) { where += " AND InvestorType = @InvestorType"; param.Add("InvestorType", investorType.Value); }
        if (!string.IsNullOrWhiteSpace(search)) { where += " AND (RiskProfileCode LIKE @Search OR RiskProfileLabel LIKE @Search OR DocumentNumber LIKE @Search)"; param.Add("Search", $"%{search.Trim()}%"); }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_RiskProfileScores WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<ScoreRow>(new CommandDefinition($"SELECT * FROM dbo.MI_RiskProfileScores WHERE {where} ORDER BY InvestorType ASC, FromValue ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;", param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiRiskProfileScoreDto>(
            new PagedResponse<MiRiskProfileScoreDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiRiskProfileScoreDto> CreateAsync(UpsertMiRiskProfileScoreRequest req, CancellationToken ct = default)
    {
        ValidateRange(req.FromValue, req.ToValue);
        if (string.IsNullOrWhiteSpace(req.RiskProfileCode)) throw new ValidationException("Risk Profile Code is required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_RPS", "RPS", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_RiskProfileScores (Id, DocumentNumber, InvestorType, FromValue, ToValue, RiskProfileCode, RiskProfileLabel, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @InvestorType, @FromValue, @ToValue, @Code, @Label, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.InvestorType, req.FromValue, req.ToValue, Code = req.RiskProfileCode.Trim().ToUpperInvariant(), Label = string.IsNullOrWhiteSpace(req.RiskProfileLabel) ? req.RiskProfileCode.Trim() : req.RiskProfileLabel.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Risk Score {req.RiskProfileCode}", $"{req.FromValue}-{req.ToValue}"), null, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiRiskProfileScoreDto> UpdateAsync(Guid id, UpsertMiRiskProfileScoreRequest req, CancellationToken ct = default)
    {
        ValidateRange(req.FromValue, req.ToValue);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_RiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Risk Score not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be edited.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_RiskProfileScores SET InvestorType = @InvestorType, FromValue = @FromValue, ToValue = @ToValue,
                RiskProfileCode = @Code, RiskProfileLabel = @Label, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.InvestorType, req.FromValue, req.ToValue, Code = req.RiskProfileCode.Trim().ToUpperInvariant(), Label = req.RiskProfileLabel.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_RiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_RiskProfileScores SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiRiskProfileScoreDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code)>(new CommandDefinition("SELECT DocumentNumber, RiskProfileCode AS Code FROM dbo.MI_RiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Entry not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Risk Score {m.Code}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code)>(new CommandDefinition("SELECT DocumentNumber, RiskProfileCode AS Code FROM dbo.MI_RiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Risk Score {m.Code}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiRiskProfileScoreDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<ScoreRow>(new CommandDefinition("SELECT * FROM dbo.MI_RiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiRiskProfileScoreDto MapRow(ScoreRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.InvestorType, r.FromValue, r.ToValue, r.RiskProfileCode, r.RiskProfileLabel, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class ScoreRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public int InvestorType { get; set; }
        public decimal FromValue { get; set; }
        public decimal ToValue { get; set; }
        public string RiskProfileCode { get; set; } = string.Empty;
        public string RiskProfileLabel { get; set; } = string.Empty;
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
// 7b. AML / KYC CDD Risk Score Bands (MI_KycRiskProfileScores)
// =============================================================================
public sealed class MiKycRiskProfileScoreRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_KycRiskProfileScores";
    public const string MenuCode = "MI_RISK_SCORES";

    public async Task<MiListResultDto<MiKycRiskProfileScoreDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search)) { where += " AND (KycRiskLevelCode LIKE @Search OR KycRiskLevelLabel LIKE @Search OR DocumentNumber LIKE @Search)"; param.Add("Search", $"%{search.Trim()}%"); }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_KycRiskProfileScores WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<KycScoreRow>(new CommandDefinition($"SELECT * FROM dbo.MI_KycRiskProfileScores WHERE {where} ORDER BY FromValue ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;", param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiKycRiskProfileScoreDto>(
            new PagedResponse<MiKycRiskProfileScoreDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiKycRiskProfileScoreDto> CreateAsync(UpsertMiKycRiskProfileScoreRequest req, CancellationToken ct = default)
    {
        MiRiskProfileScoreRepository.ValidateRange(req.FromValue, req.ToValue);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_KRS", "KRS", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_KycRiskProfileScores (Id, DocumentNumber, FromValue, ToValue, KycRiskLevelCode, KycRiskLevelLabel, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @FromValue, @ToValue, @Code, @Label, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.FromValue, req.ToValue, Code = req.KycRiskLevelCode.Trim().ToUpperInvariant(), Label = req.KycRiskLevelLabel.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"AML CDD Band {req.KycRiskLevelCode}", null), null, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiKycRiskProfileScoreDto> UpdateAsync(Guid id, UpsertMiKycRiskProfileScoreRequest req, CancellationToken ct = default)
    {
        MiRiskProfileScoreRepository.ValidateRange(req.FromValue, req.ToValue);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_KycRiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be edited.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_KycRiskProfileScores SET FromValue = @FromValue, ToValue = @ToValue, KycRiskLevelCode = @Code,
                KycRiskLevelLabel = @Label, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.FromValue, req.ToValue, Code = req.KycRiskLevelCode.Trim().ToUpperInvariant(), Label = req.KycRiskLevelLabel.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_KycRiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_KycRiskProfileScores SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiKycRiskProfileScoreDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code)>(new CommandDefinition("SELECT DocumentNumber, KycRiskLevelCode AS Code FROM dbo.MI_KycRiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"AML CDD Band {m.Code}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code)>(new CommandDefinition("SELECT DocumentNumber, KycRiskLevelCode AS Code FROM dbo.MI_KycRiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"AML CDD Band {m.Code}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiKycRiskProfileScoreDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<KycScoreRow>(new CommandDefinition("SELECT * FROM dbo.MI_KycRiskProfileScores WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiKycRiskProfileScoreDto MapRow(KycScoreRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.FromValue, r.ToValue, r.KycRiskLevelCode, r.KycRiskLevelLabel, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class KycScoreRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public decimal FromValue { get; set; }
        public decimal ToValue { get; set; }
        public string KycRiskLevelCode { get; set; } = string.Empty;
        public string KycRiskLevelLabel { get; set; } = string.Empty;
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
// 7c. Fund Risk Profile Mapping (MI_FundRiskProfiles)
// =============================================================================
public sealed class MiFundRiskProfileRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_FundRiskProfiles";
    public const string MenuCode = "MI_RISK_SCORES";

    public async Task<MiListResultDto<MiFundRiskProfileDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "fr.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND fr.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search)) { where += " AND (f.Code LIKE @Search OR f.Name LIKE @Search OR fr.RiskProfileCode LIKE @Search)"; param.Add("Search", $"%{search.Trim()}%"); }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_FundRiskProfiles fr INNER JOIN dbo.MI_Funds f ON f.Id = fr.FundId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<FundRiskRow>(new CommandDefinition($"""
            SELECT fr.*, f.Code AS FundCode, f.Name AS FundName
            FROM dbo.MI_FundRiskProfiles fr INNER JOIN dbo.MI_Funds f ON f.Id = fr.FundId
            WHERE {where} ORDER BY f.Code ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiFundRiskProfileDto>(
            new PagedResponse<MiFundRiskProfileDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiFundRiskProfileDto> CreateAsync(UpsertMiFundRiskProfileRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_FundRiskProfiles WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND FundId = @FundId;",
            new { req.FundId }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("This Fund already has an active Risk Profile mapping.");

        var docNo = await sequenceService.NextAsync("MI_FRP", "FRP", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundRiskProfiles (Id, DocumentNumber, FundId, RiskProfileCode, RiskProfileLabel, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @FundId, @Code, @Label, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.FundId, Code = req.RiskProfileCode.Trim().ToUpperInvariant(), Label = req.RiskProfileLabel.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Fund Risk {req.RiskProfileCode}", null), null, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundRiskProfileDto> UpdateAsync(Guid id, UpsertMiFundRiskProfileRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundRiskProfiles WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be edited.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundRiskProfiles SET FundId = @FundId, RiskProfileCode = @Code, RiskProfileLabel = @Label,
                Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.FundId, Code = req.RiskProfileCode.Trim().ToUpperInvariant(), Label = req.RiskProfileLabel.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundRiskProfiles WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundRiskProfiles SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundRiskProfileDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string FCode)>(new CommandDefinition("SELECT fr.DocumentNumber, f.Code AS FCode FROM dbo.MI_FundRiskProfiles fr INNER JOIN dbo.MI_Funds f ON f.Id = fr.FundId WHERE fr.Id = @Id AND fr.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Fund Risk {m.FCode}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string FCode)>(new CommandDefinition("SELECT fr.DocumentNumber, f.Code AS FCode FROM dbo.MI_FundRiskProfiles fr INNER JOIN dbo.MI_Funds f ON f.Id = fr.FundId WHERE fr.Id = @Id AND fr.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Fund Risk {m.FCode}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiFundRiskProfileDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<FundRiskRow>(new CommandDefinition("SELECT fr.*, f.Code AS FundCode, f.Name AS FundName FROM dbo.MI_FundRiskProfiles fr INNER JOIN dbo.MI_Funds f ON f.Id = fr.FundId WHERE fr.Id = @Id AND fr.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiFundRiskProfileDto MapRow(FundRiskRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.FundId, r.FundCode, r.FundName, r.RiskProfileCode, r.RiskProfileLabel, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class FundRiskRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public Guid FundId { get; set; }
        public string FundCode { get; set; } = string.Empty;
        public string FundName { get; set; } = string.Empty;
        public string RiskProfileCode { get; set; } = string.Empty;
        public string RiskProfileLabel { get; set; } = string.Empty;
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
// 8. Risk Questionnaire & Child Answers (MI_RiskQuestionnaires)
// =============================================================================
public sealed class MiRiskQuestionnaireRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_RiskQuestionnaires";
    public const string MenuCode = "MI_RISK_QUESTIONNAIRES";

    public async Task<MiListResultDto<MiRiskQuestionnaireDto>> GetListAsync(
        ApprovalStatus? status, int? investorType, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (investorType.HasValue) { where += " AND InvestorType = @InvestorType"; param.Add("InvestorType", investorType.Value); }
        if (!string.IsNullOrWhiteSpace(search)) { where += " AND (QuestionIdText LIKE @Search OR QuestionEnText LIKE @Search OR DocumentNumber LIKE @Search)"; param.Add("Search", $"%{search.Trim()}%"); }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_RiskQuestionnaires WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<QRow>(new CommandDefinition($"SELECT * FROM dbo.MI_RiskQuestionnaires WHERE {where} ORDER BY InvestorType ASC, PriorityNo ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;", param, cancellationToken: ct))).ToList();
        var qIds = rows.Select(r => r.Id).ToArray();
        var ansMap = qIds.Length == 0
            ? new Dictionary<Guid, IReadOnlyList<MiRiskQuestionnaireAnswerDto>>()
            : (await conn.QueryAsync<MiRiskQuestionnaireAnswerDto>(new CommandDefinition("SELECT * FROM dbo.MI_RiskQuestionnaireAnswers WHERE QuestionnaireId IN @Ids ORDER BY PrefixAnswer ASC, Score ASC;", new { Ids = qIds }, cancellationToken: ct)))
                .GroupBy(a => a.QuestionnaireId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiRiskQuestionnaireAnswerDto>)g.ToList());

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiRiskQuestionnaireDto>(
            new PagedResponse<MiRiskQuestionnaireDto> { Items = rows.Select(r => MapRow(r, ansMap.GetValueOrDefault(r.Id) ?? [], r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<IReadOnlyList<MiRiskQuestionnaireDto>> GetActiveForInvestorTypeAsync(int investorType, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<QRow>(new CommandDefinition(
            "SELECT * FROM dbo.MI_RiskQuestionnaires WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND IsEnabled = 1 AND InvestorType = @InvType ORDER BY PriorityNo ASC;",
            new { InvType = investorType }, cancellationToken: ct))).ToList();
        var qIds = rows.Select(r => r.Id).ToArray();
        var ansMap = qIds.Length == 0
            ? new Dictionary<Guid, IReadOnlyList<MiRiskQuestionnaireAnswerDto>>()
            : (await conn.QueryAsync<MiRiskQuestionnaireAnswerDto>(new CommandDefinition("SELECT * FROM dbo.MI_RiskQuestionnaireAnswers WHERE QuestionnaireId IN @Ids ORDER BY PrefixAnswer ASC, Score ASC;", new { Ids = qIds }, cancellationToken: ct)))
                .GroupBy(a => a.QuestionnaireId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiRiskQuestionnaireAnswerDto>)g.ToList());
        return rows.Select(r => MapRow(r, ansMap.GetValueOrDefault(r.Id) ?? [], false)).ToList();
    }

    public async Task<MiRiskQuestionnaireDto> CreateAsync(UpsertMiRiskQuestionnaireRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.QuestionIdText)) throw new ValidationException("Question text is required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_RKQ", "RKQ", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_RiskQuestionnaires (Id, DocumentNumber, InvestorType, PriorityNo, QuestionIdText, QuestionEnText, Description, IsEnabled, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @InvestorType, @PriorityNo, @QuestionIdText, @QuestionEnText, @Description, @IsEnabled, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.InvestorType, req.PriorityNo, QuestionIdText = req.QuestionIdText.Trim(), QuestionEnText = req.QuestionEnText?.Trim(), Description = req.Description?.Trim(), req.IsEnabled, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Risk Q#{req.PriorityNo}", req.QuestionIdText.Trim()), null, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiRiskQuestionnaireDto> UpdateAsync(Guid id, UpsertMiRiskQuestionnaireRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.QuestionIdText)) throw new ValidationException("Question text is required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_RiskQuestionnaires WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Questionnaire not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Questionnaires can be edited.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_RiskQuestionnaires SET InvestorType = @InvestorType, PriorityNo = @PriorityNo, QuestionIdText = @QuestionIdText,
                QuestionEnText = @QuestionEnText, Description = @Description, IsEnabled = @IsEnabled, Remarks = @Remarks,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.InvestorType, req.PriorityNo, QuestionIdText = req.QuestionIdText.Trim(), QuestionEnText = req.QuestionEnText?.Trim(), Description = req.Description?.Trim(), req.IsEnabled, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiRiskQuestionnaireAnswerDto> AddAnswerAsync(Guid questionnaireId, UpsertMiRiskQuestionnaireAnswerRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.PrefixAnswer) || string.IsNullOrWhiteSpace(req.AnswerIdText))
            throw new ValidationException("Prefix and Answer text are required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_RiskQuestionnaireAnswers (Id, QuestionnaireId, PrefixAnswer, AnswerIdText, AnswerEnText, Score, CreatedAt, CreatedBy)
            VALUES (@Id, @QId, @Prefix, @AnsId, @AnsEn, @Score, SYSUTCDATETIME(), @User);
            """, new { Id = id, QId = questionnaireId, Prefix = req.PrefixAnswer.Trim().ToUpperInvariant(), AnsId = req.AnswerIdText.Trim(), AnsEn = req.AnswerEnText?.Trim(), req.Score, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        var dto = await scope.Connection.QueryFirstAsync<MiRiskQuestionnaireAnswerDto>(new CommandDefinition("SELECT * FROM dbo.MI_RiskQuestionnaireAnswers WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAnswerAsync(Guid questionnaireId, Guid answerId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition("DELETE FROM dbo.MI_RiskQuestionnaireAnswers WHERE Id = @Id AND QuestionnaireId = @QId;", new { Id = answerId, QId = questionnaireId }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_RiskQuestionnaires WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_RiskQuestionnaires SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiRiskQuestionnaireDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Text)>(new CommandDefinition("SELECT DocumentNumber, QuestionIdText AS Text FROM dbo.MI_RiskQuestionnaires WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Questionnaire {m.DocumentNumber}", m.Text), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Text)>(new CommandDefinition("SELECT DocumentNumber, QuestionIdText AS Text FROM dbo.MI_RiskQuestionnaires WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Questionnaire {m.DocumentNumber}", m.Text);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiRiskQuestionnaireDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<QRow>(new CommandDefinition("SELECT * FROM dbo.MI_RiskQuestionnaires WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Entry not found.");
        var answers = (await conn.QueryAsync<MiRiskQuestionnaireAnswerDto>(new CommandDefinition("SELECT * FROM dbo.MI_RiskQuestionnaireAnswers WHERE QuestionnaireId = @Id ORDER BY PrefixAnswer ASC, Score ASC;", new { Id = id }, tx, cancellationToken: ct))).ToList();
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, answers, canApp);
    }

    private static MiRiskQuestionnaireDto MapRow(QRow r, IReadOnlyList<MiRiskQuestionnaireAnswerDto> answers, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.InvestorType, r.PriorityNo, r.QuestionIdText, r.QuestionEnText, r.Description, r.IsEnabled, r.Remarks, answers,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class QRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public int InvestorType { get; set; }
        public int PriorityNo { get; set; }
        public string QuestionIdText { get; set; } = string.Empty;
        public string? QuestionEnText { get; set; }
        public string? Description { get; set; }
        public bool IsEnabled { get; set; }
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
// 9a. AML Watchlist & Fuzzy Screening + AML CDD Risk Engine (MI_BlackListNames)
// =============================================================================
public sealed class MiBlackListNameRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_BlackListNames";
    public const string MenuCode = "MI_AML_WATCHLIST";

    /// <summary>
    /// Normalized Levenshtein string similarity (0..100%) matching CORE's Fgetpercentageoftwostringmatching semantics.
    /// Strips non-alphanumeric characters and compares case-insensitively.
    /// </summary>
    public static decimal CalculateSimilarityPercent(string? left, string? right)
    {
        var a = NormalizeToken(left);
        var b = NormalizeToken(right);
        if (a.Length == 0 || b.Length == 0) return 0m;
        if (a == b) return 100m;

        var maxLen = Math.Max(a.Length, b.Length);
        var d = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++) d[i, 0] = i;
        for (var j = 0; j <= b.Length; j++) d[0, j] = j;

        for (var i = 1; i <= a.Length; i++)
        {
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + cost);
            }
        }

        var similarity = (1m - (decimal)d[a.Length, b.Length] / maxLen) * 100m;
        return Math.Round(Math.Max(0m, similarity), 2);
    }

    /// <summary>
    /// AML CDD Weighted Score Formula matching CORE FundClientReps.GenerateFundClientRiskProfileAsync:
    /// PEP escalates primary factor via (primaryScore + 9) / 2, then averages 4 components * 0.25.
    /// </summary>
    public static decimal CalculateAmlCddScore(bool isPep, decimal primaryScore, decimal domicileScore, decimal fundRiskScore = 3m, decimal saScore = 4.5m)
    {
        var effectivePrimary = isPep ? (primaryScore + 9m) / 2m : primaryScore;
        return Math.Round((effectivePrimary + fundRiskScore + domicileScore + saScore) * 0.25m, 2);
    }

    private static string NormalizeToken(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var sb = new StringBuilder(input.Length);
        foreach (var ch in input)
        {
            if (char.IsLetterOrDigit(ch)) sb.Append(char.ToUpperInvariant(ch));
        }
        return sb.ToString();
    }

    public async Task<MiListResultDto<MiBlackListNameDto>> GetListAsync(
        ApprovalStatus? status, string? watchlistType, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(watchlistType)) { where += " AND WatchlistTypeCode = @Type"; param.Add("Type", watchlistType.Trim()); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (Name LIKE @Search OR NameAlias LIKE @Search OR IdentityNumber LIKE @Search OR PassportNumber LIKE @Search OR RefDocNo LIKE @Search OR DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_BlackListNames WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<BlackListRow>(new CommandDefinition($"SELECT * FROM dbo.MI_BlackListNames WHERE {where} ORDER BY CreatedAt DESC, Name ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;", param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiBlackListNameDto>(
            new PagedResponse<MiBlackListNameDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<IReadOnlyList<MiAmlScreeningLogDto>> GetScreeningLogsAsync(int top = 100, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<MiAmlScreeningLogDto>(new CommandDefinition(
            $"SELECT TOP ({Math.Clamp(top, 1, 500)}) * FROM dbo.MI_AmlScreeningLogs ORDER BY ScreenedAt DESC;",
            cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<AmlScreeningRunSummaryDto> RunScreeningAsync(RunAmlScreeningRequest req, CancellationToken ct = default)
    {
        var scopeMode = string.IsNullOrWhiteSpace(req.TargetScope) ? "ALL" : req.TargetScope.Trim().ToUpperInvariant();
        var threshold = Math.Clamp(req.ThresholdPercent, 10m, 100m);
        var batchCode = $"SCR-{DateTime.UtcNow:yyyyMMddHHmmss}";
        var user = currentUser.Username ?? "system";

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var watchlist = (await scope.Connection.QueryAsync<BlackListRow>(new CommandDefinition("""
            SELECT * FROM dbo.MI_BlackListNames
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
              AND (@Type IS NULL OR WatchlistTypeCode = @Type);
            """, new { Type = string.IsNullOrWhiteSpace(req.WatchlistTypeCode) ? null : req.WatchlistTypeCode.Trim() }, scope.Transaction, cancellationToken: ct))).ToList();

        var hrValues = (await scope.Connection.QueryAsync<(string ParameterCategory, string Code, string Label, bool IsHighRisk, decimal KycScore)>(new CommandDefinition(
            "SELECT ParameterCategory, Code, Label, IsHighRisk, KycScore FROM dbo.MI_HighRiskValues WHERE IsDeleted = 0 AND ApprovalStatus = 2;",
            transaction: scope.Transaction, cancellationToken: ct))).ToList();

        var kycBands = (await scope.Connection.QueryAsync<(decimal FromValue, decimal ToValue, string KycRiskLevelCode)>(new CommandDefinition(
            "SELECT FromValue, ToValue, KycRiskLevelCode FROM dbo.MI_KycRiskProfileScores WHERE IsDeleted = 0 AND ApprovalStatus = 2 ORDER BY FromValue ASC;",
            transaction: scope.Transaction, cancellationToken: ct))).ToList();

        decimal LookupHrScore(string cat, string? code, decimal fallback)
            => hrValues.FirstOrDefault(h => h.ParameterCategory.Equals(cat, StringComparison.OrdinalIgnoreCase) && h.Code.Equals(code ?? "", StringComparison.OrdinalIgnoreCase)) is var m && !string.IsNullOrEmpty(m.Code) ? m.KycScore : fallback;

        bool IsHrFlag(string cat, string? code)
            => hrValues.Any(h => h.ParameterCategory.Equals(cat, StringComparison.OrdinalIgnoreCase) && h.Code.Equals(code ?? "", StringComparison.OrdinalIgnoreCase) && h.IsHighRisk);

        string ResolveRiskLevel(decimal score)
            => kycBands.FirstOrDefault(b => score >= b.FromValue && score <= b.ToValue).KycRiskLevelCode
               ?? (score >= 6m ? "HIGH" : score >= 3m ? "MEDIUM" : "LOW");

        var targets = new List<(Guid? DirectId, Guid? AperdId, string Code, string Name, int InvType, string? IdNo, string Country, string? Province, string? Occupation, string? CompanyType, bool IsPep)>();

        if (scopeMode is "ALL" or "DIRECT")
        {
            var directs = await scope.Connection.QueryAsync<(Guid Id, string ClientCode, string Name, int InvestorType, string? IdentityNumber, string CountryCode, string? ProvinceCode, string? OccupationCode, string? CompanyTypeCode, bool IsPep)>(
                new CommandDefinition("SELECT Id, ClientCode, Name, InvestorType, IdentityNumber, CountryCode, ProvinceCode, OccupationCode, CompanyTypeCode, IsPep FROM dbo.MI_FundClientMasters WHERE IsDeleted = 0 AND ApprovalStatus = 2;", transaction: scope.Transaction, cancellationToken: ct));
            targets.AddRange(directs.Select(d => ((Guid?)d.Id, (Guid?)null, d.ClientCode, d.Name, d.InvestorType, d.IdentityNumber, d.CountryCode, d.ProvinceCode, d.OccupationCode, d.CompanyTypeCode, d.IsPep)));
        }

        if (scopeMode is "ALL" or "APERD")
        {
            var aperds = await scope.Connection.QueryAsync<(Guid Id, string ClientCode, string Name, int InvestorType, string? IdentityNumber, string NationalityCode, string? ProvinceCode, string? OccupationCode, bool IsPep)>(
                new CommandDefinition("SELECT Id, ClientCode, Name, InvestorType, IdentityNumber, NationalityCode, ProvinceCode, OccupationCode, IsPep FROM dbo.MI_FundClientAperds WHERE IsDeleted = 0 AND ApprovalStatus = 2;", transaction: scope.Transaction, cancellationToken: ct));
            targets.AddRange(aperds.Select(a => ((Guid?)null, (Guid?)a.Id, a.ClientCode, a.Name, a.InvestorType, a.IdentityNumber, a.NationalityCode, a.ProvinceCode, a.OccupationCode, (string?)null, a.IsPep)));
        }

        var findings = new List<MiAmlScreeningLogDto>();
        var hitCount = 0;
        var highRiskCount = 0;

        foreach (var t in targets)
        {
            var reasons = new List<string>();
            if (t.IsPep) reasons.Add("PEP Flagged");
            if (IsHrFlag("SDICountry", t.Country)) reasons.Add($"High-Risk Country ({t.Country})");
            if (t.InvType == 1 && IsHrFlag("Occupation", t.Occupation)) reasons.Add($"High-Risk Occupation ({t.Occupation})");
            if (t.InvType == 2 && IsHrFlag("CompanyType", t.CompanyType)) reasons.Add($"High-Risk CompanyType ({t.CompanyType})");

            var primaryScore = t.InvType == 1
                ? LookupHrScore("Occupation", t.Occupation, 2m)
                : LookupHrScore("CompanyType", t.CompanyType, 2m);
            var domicileScore = t.Country.Equals("ID", StringComparison.OrdinalIgnoreCase)
                ? LookupHrScore("Province", t.Province, 2m)
                : LookupHrScore("SDICountry", t.Country, 4m);

            var amlScore = CalculateAmlCddScore(t.IsPep, primaryScore, domicileScore);
            var riskLevel = ResolveRiskLevel(amlScore);

            BlackListRow? bestMatch = null;
            decimal bestSim = 0m;
            foreach (var w in watchlist)
            {
                var simName = CalculateSimilarityPercent(t.Name, w.Name);
                var simAlias = CalculateSimilarityPercent(t.Name, w.NameAlias);
                var simId = (!string.IsNullOrWhiteSpace(t.IdNo) && !string.IsNullOrWhiteSpace(w.IdentityNumber) &&
                             NormalizeToken(t.IdNo) == NormalizeToken(w.IdentityNumber)) ? 100m : 0m;
                var sim = Math.Max(simId, Math.Max(simName, simAlias));
                if (sim >= threshold && sim > bestSim)
                {
                    bestSim = sim;
                    bestMatch = w;
                }
            }

            if (bestMatch is not null)
            {
                hitCount++;
                reasons.Add($"Watchlist Match [{bestMatch.WatchlistTypeCode}] {bestMatch.Name} ({bestSim:F1}%)");
                riskLevel = "HIGH";
            }

            var hasAlert = bestMatch is not null || riskLevel.Equals("HIGH", StringComparison.OrdinalIgnoreCase) || reasons.Count > 0;
            if (hasAlert) highRiskCount++;

            if (t.DirectId.HasValue)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE dbo.MI_FundClientMasters
                    SET AmlRiskScore = @Score, KycRiskProfileCode = @Level, HasAmlAlert = @Alert, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
                    WHERE Id = @Id;
                    """, new { Id = t.DirectId.Value, Score = amlScore, Level = riskLevel, Alert = hasAlert, User = user }, scope.Transaction, cancellationToken: ct));
            }
            else if (t.AperdId.HasValue)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE dbo.MI_FundClientAperds
                    SET KycRiskProfileCode = @Level, HasAmlAlert = @Alert, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
                    WHERE Id = @Id;
                    """, new { Id = t.AperdId.Value, Level = riskLevel, Alert = hasAlert, User = user }, scope.Transaction, cancellationToken: ct));
            }

            if (hasAlert)
            {
                var logId = Guid.NewGuid();
                var reasonText = string.Join(" | ", reasons);
                var now = DateTime.UtcNow;
                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO dbo.MI_AmlScreeningLogs
                        (Id, BatchCode, TargetScope, FundClientMasterId, FundClientAperdId, ClientCode, ClientName,
                         MatchedWatchlistId, MatchedWatchlistName, MatchedWatchlistType, SimilarityPercent, ThresholdUsed,
                         HighRiskReasons, CalculatedAmlScore, CalculatedRiskLevel, ScreenedAt, ScreenedBy)
                    VALUES
                        (@Id, @BatchCode, @TargetScope, @DirectId, @AperdId, @ClientCode, @ClientName,
                         @MatchedId, @MatchedName, @MatchedType, @Sim, @Threshold,
                         @Reasons, @Score, @Level, @Now, @User);
                    """, new
                {
                    Id = logId, BatchCode = batchCode, TargetScope = scopeMode, t.DirectId, t.AperdId,
                    ClientCode = t.Code, ClientName = t.Name,
                    MatchedId = bestMatch?.Id, MatchedName = bestMatch?.Name, MatchedType = bestMatch?.WatchlistTypeCode,
                    Sim = bestSim, Threshold = threshold, Reasons = reasonText, Score = amlScore, Level = riskLevel,
                    Now = now, User = user
                }, scope.Transaction, cancellationToken: ct));

                findings.Add(new MiAmlScreeningLogDto(
                    logId, batchCode, scopeMode, t.DirectId, t.AperdId, t.Code, t.Name,
                    bestMatch?.Id, bestMatch?.Name, bestMatch?.WatchlistTypeCode, bestSim, threshold,
                    reasonText, amlScore, riskLevel, now, user));
            }
        }

        await scope.CommitAsync(ct);
        return new AmlScreeningRunSummaryDto(batchCode, scopeMode, threshold, targets.Count, hitCount, highRiskCount, findings);
    }

    public byte[] GenerateTemplateExcel()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("AML_Watchlist");
        string[] cols = ["WatchlistTypeCode", "RefDocNo", "Name", "NameAlias", "IdentityNumber", "PassportNumber", "NationalityCode", "SourceData", "Description"];
        for (var i = 0; i < cols.Length; i++) ws.Cell(1, i + 1).Value = cols[i];
        ws.Cell(2, 1).Value = "DTTOT";
        ws.Cell(2, 2).Value = "DTTOT-2026-900";
        ws.Cell(2, 3).Value = "CONTOH NAMA WATCHLIST";
        ws.Cell(2, 4).Value = "ALIAS CONTOH";
        ws.Cell(2, 5).Value = "3174000000000001";
        ws.Cell(2, 6).Value = "P000001";
        ws.Cell(2, 7).Value = "ID";
        ws.Cell(2, 8).Value = "PPATK";
        ws.Cell(2, 9).Value = "Sample row";
        ws.Columns().AdjustToContents();
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    public async Task<MiSimpleImportResultDto> ImportExcelAsync(Stream stream, bool submitImmediately, CancellationToken ct = default)
    {
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.First();
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        var errors = new List<string>();
        var imported = 0;

        for (var r = 2; r <= lastRow; r++)
        {
            var typeCode = ws.Cell(r, 1).GetString().Trim().ToUpperInvariant();
            var name = ws.Cell(r, 3).GetString().Trim();
            if (string.IsNullOrWhiteSpace(typeCode) && string.IsNullOrWhiteSpace(name)) continue;
            try
            {
                await CreateAsync(new UpsertMiBlackListNameRequest(
                    ws.Cell(r, 2).GetString().Trim(),
                    string.IsNullOrWhiteSpace(typeCode) ? "PPATK" : typeCode,
                    name,
                    ws.Cell(r, 4).GetString().Trim(),
                    "KTP",
                    ws.Cell(r, 5).GetString().Trim(),
                    ws.Cell(r, 6).GetString().Trim(),
                    null, null, null,
                    ws.Cell(r, 7).GetString().Trim(),
                    null, null, null, null, null,
                    ws.Cell(r, 8).GetString().Trim(),
                    DateOnly.FromDateTime(DateTime.UtcNow),
                    null,
                    ws.Cell(r, 9).GetString().Trim(),
                    submitImmediately), ct);
                imported++;
            }
            catch (Exception ex)
            {
                errors.Add($"Row {r}: {ex.Message}");
            }
        }

        return new MiSimpleImportResultDto(Math.Max(0, lastRow - 1), imported, errors.Count, errors);
    }

    public async Task<MiBlackListNameDto> CreateAsync(UpsertMiBlackListNameRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.WatchlistTypeCode)) throw new ValidationException("Watchlist Type is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Subject Name is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_BLN", "BLN", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_BlackListNames (
                Id, DocumentNumber, RefDocNo, WatchlistTypeCode, Name, NameAlias, IdentityTypeCode, IdentityNumber,
                PassportNumber, NpwpNo, BirthPlace, BirthDate, NationalityCode, GenderCode, Occupation, Address,
                BankName, BankAccountNo, SourceData, ListedDate, ExpiredDate, Description,
                ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted
            ) VALUES (
                @Id, @DocNo, @RefDocNo, @Type, @Name, @Alias, @IdType, @IdNo,
                @Passport, @Npwp, @BirthPlace, @BirthDate, @Nat, @Gender, @Occ, @Addr,
                @Bank, @BankAcc, @Source, @Listed, @Exp, @Desc,
                0, 0, 0, SYSUTCDATETIME(), @User, 0
            );
            """, new
        {
            Id = id, DocNo = docNo, RefDocNo = req.RefDocNo?.Trim(), Type = req.WatchlistTypeCode.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(), Alias = req.NameAlias?.Trim(), IdType = req.IdentityTypeCode?.Trim(),
            IdNo = req.IdentityNumber?.Trim(), Passport = req.PassportNumber?.Trim(), Npwp = req.NpwpNo?.Trim(),
            BirthPlace = req.BirthPlace?.Trim(), req.BirthDate, Nat = req.NationalityCode?.Trim(), Gender = req.GenderCode?.Trim(),
            Occ = req.Occupation?.Trim(), Addr = req.Address?.Trim(), Bank = req.BankName?.Trim(), BankAcc = req.BankAccountNo?.Trim(),
            Source = req.SourceData?.Trim(), Listed = req.ListedDate, Exp = req.ExpiredDate, Desc = req.Description?.Trim(),
            User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Watchlist [{req.WatchlistTypeCode}] {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBlackListNameDto> UpdateAsync(Guid id, UpsertMiBlackListNameRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Subject Name is required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BlackListNames WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Watchlist entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Watchlist entries can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_BlackListNames SET
                RefDocNo = @RefDocNo, WatchlistTypeCode = @Type, Name = @Name, NameAlias = @Alias,
                IdentityTypeCode = @IdType, IdentityNumber = @IdNo, PassportNumber = @Passport, NpwpNo = @Npwp,
                BirthPlace = @BirthPlace, BirthDate = @BirthDate, NationalityCode = @Nat, GenderCode = @Gender,
                Occupation = @Occ, Address = @Addr, BankName = @Bank, BankAccountNo = @BankAcc,
                SourceData = @Source, ListedDate = @Listed, ExpiredDate = @Exp, Description = @Desc,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new
        {
            Id = id, RefDocNo = req.RefDocNo?.Trim(), Type = req.WatchlistTypeCode.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(), Alias = req.NameAlias?.Trim(), IdType = req.IdentityTypeCode?.Trim(),
            IdNo = req.IdentityNumber?.Trim(), Passport = req.PassportNumber?.Trim(), Npwp = req.NpwpNo?.Trim(),
            BirthPlace = req.BirthPlace?.Trim(), req.BirthDate, Nat = req.NationalityCode?.Trim(), Gender = req.GenderCode?.Trim(),
            Occ = req.Occupation?.Trim(), Addr = req.Address?.Trim(), Bank = req.BankName?.Trim(), BankAcc = req.BankAccountNo?.Trim(),
            Source = req.SourceData?.Trim(), Listed = req.ListedDate, Exp = req.ExpiredDate, Desc = req.Description?.Trim(),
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
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BlackListNames WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_BlackListNames SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiBlackListNameDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Type, string Name)>(new CommandDefinition("SELECT DocumentNumber, WatchlistTypeCode AS Type, Name FROM dbo.MI_BlackListNames WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Watchlist [{m.Type}] {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Type, string Name)>(new CommandDefinition("SELECT DocumentNumber, WatchlistTypeCode AS Type, Name FROM dbo.MI_BlackListNames WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Watchlist [{m.Type}] {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiBlackListNameDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<BlackListRow>(new CommandDefinition("SELECT * FROM dbo.MI_BlackListNames WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiBlackListNameDto MapRow(BlackListRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.RefDocNo, r.WatchlistTypeCode, r.Name, r.NameAlias, r.IdentityTypeCode, r.IdentityNumber,
        r.PassportNumber, r.NpwpNo, r.BirthPlace, r.BirthDate, r.NationalityCode, r.GenderCode, r.Occupation, r.Address,
        r.BankName, r.BankAccountNo, r.SourceData, r.ListedDate, r.ExpiredDate, r.Description,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class BlackListRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string? RefDocNo { get; set; }
        public string WatchlistTypeCode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? NameAlias { get; set; }
        public string? IdentityTypeCode { get; set; }
        public string? IdentityNumber { get; set; }
        public string? PassportNumber { get; set; }
        public string? NpwpNo { get; set; }
        public string? BirthPlace { get; set; }
        public DateOnly? BirthDate { get; set; }
        public string? NationalityCode { get; set; }
        public string? GenderCode { get; set; }
        public string? Occupation { get; set; }
        public string? Address { get; set; }
        public string? BankName { get; set; }
        public string? BankAccountNo { get; set; }
        public string? SourceData { get; set; }
        public DateOnly? ListedDate { get; set; }
        public DateOnly? ExpiredDate { get; set; }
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

// =============================================================================
// 9b. High-Risk Parameter Setup (MI_HighRiskValues)
// =============================================================================
public sealed class MiHighRiskValueRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_HighRiskValues";
    public const string MenuCode = "MI_AML_WATCHLIST";

    public async Task<MiListResultDto<MiHighRiskValueDto>> GetListAsync(
        ApprovalStatus? status, string? category, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(category)) { where += " AND ParameterCategory = @Cat"; param.Add("Cat", category.Trim()); }
        if (!string.IsNullOrWhiteSpace(search)) { where += " AND (Code LIKE @Search OR Label LIKE @Search OR ParameterCategory LIKE @Search)"; param.Add("Search", $"%{search.Trim()}%"); }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_HighRiskValues WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<HrvRow>(new CommandDefinition($"SELECT * FROM dbo.MI_HighRiskValues WHERE {where} ORDER BY ParameterCategory ASC, KycScore DESC, Code ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;", param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiHighRiskValueDto>(
            new PagedResponse<MiHighRiskValueDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiHighRiskValueDto> CreateAsync(UpsertMiHighRiskValueRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.ParameterCategory) || string.IsNullOrWhiteSpace(req.Code))
            throw new ValidationException("Category and Code are required.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_HRV", "HRV", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_HighRiskValues (Id, DocumentNumber, ParameterCategory, Code, Label, IsHighRisk, KycScore, RiskCddLevel, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @Cat, @Code, @Label, @IsHighRisk, @KycScore, @Cdd, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, Cat = req.ParameterCategory.Trim(), Code = req.Code.Trim().ToUpperInvariant(), Label = req.Label.Trim(), req.IsHighRisk, req.KycScore, Cdd = string.IsNullOrWhiteSpace(req.RiskCddLevel) ? "STANDARD" : req.RiskCddLevel.Trim().ToUpperInvariant(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"HR Param [{req.ParameterCategory}] {req.Code}", null), null, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiHighRiskValueDto> UpdateAsync(Guid id, UpsertMiHighRiskValueRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_HighRiskValues WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be edited.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_HighRiskValues SET ParameterCategory = @Cat, Code = @Code, Label = @Label, IsHighRisk = @IsHighRisk,
                KycScore = @KycScore, RiskCddLevel = @Cdd, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, Cat = req.ParameterCategory.Trim(), Code = req.Code.Trim().ToUpperInvariant(), Label = req.Label.Trim(), req.IsHighRisk, req.KycScore, Cdd = req.RiskCddLevel.Trim().ToUpperInvariant(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_HighRiskValues WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_HighRiskValues SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiHighRiskValueDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code)>(new CommandDefinition("SELECT DocumentNumber, Code FROM dbo.MI_HighRiskValues WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"HR Param {m.Code}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code)>(new CommandDefinition("SELECT DocumentNumber, Code FROM dbo.MI_HighRiskValues WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"HR Param {m.Code}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiHighRiskValueDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<HrvRow>(new CommandDefinition("SELECT * FROM dbo.MI_HighRiskValues WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiHighRiskValueDto MapRow(HrvRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.ParameterCategory, r.Code, r.Label, r.IsHighRisk, r.KycScore, r.RiskCddLevel, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class HrvRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string ParameterCategory { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
        public bool IsHighRisk { get; set; }
        public decimal KycScore { get; set; }
        public string RiskCddLevel { get; set; } = "STANDARD";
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
// 9c. Compliance Alert PIC Setup (MI_HighRiskAlertPics)
// =============================================================================
public sealed class MiHighRiskAlertPicRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_HighRiskAlertPics";
    public const string MenuCode = "MI_AML_WATCHLIST";

    public async Task<MiListResultDto<MiHighRiskAlertPicDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "p.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND p.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search)) { where += " AND (f.Code LIKE @Search OR u.Username LIKE @Search OR u.FullName LIKE @Search)"; param.Add("Search", $"%{search.Trim()}%"); }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_HighRiskAlertPics p INNER JOIN dbo.MI_Funds f ON f.Id = p.FundId INNER JOIN dbo.AppUsers u ON u.Id = p.UserId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<PicRow>(new CommandDefinition($"""
            SELECT p.*, f.Code AS FundCode, f.Name AS FundName, u.Username, u.FullName
            FROM dbo.MI_HighRiskAlertPics p
            INNER JOIN dbo.MI_Funds f ON f.Id = p.FundId
            INNER JOIN dbo.AppUsers u ON u.Id = p.UserId
            WHERE {where} ORDER BY f.Code ASC, u.Username ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiHighRiskAlertPicDto>(
            new PagedResponse<MiHighRiskAlertPicDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiHighRiskAlertPicDto> CreateAsync(UpsertMiHighRiskAlertPicRequest req, CancellationToken ct = default)
    {
        var cat = string.IsNullOrWhiteSpace(req.AlertCategory) ? "AML_HIGH_RISK" : req.AlertCategory.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_HighRiskAlertPics WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND FundId = @FundId AND UserId = @UserId AND AlertCategory = @Cat;",
            new { req.FundId, req.UserId, Cat = cat }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("This Fund & User PIC assignment already exists.");

        var docNo = await sequenceService.NextAsync("MI_HRP", "HRP", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_HighRiskAlertPics (Id, DocumentNumber, FundId, UserId, AlertCategory, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @FundId, @UserId, @Cat, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.FundId, req.UserId, Cat = cat, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Compliance PIC {docNo}", cat), null, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiHighRiskAlertPicDto> UpdateAsync(Guid id, UpsertMiHighRiskAlertPicRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_HighRiskAlertPics WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be edited.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_HighRiskAlertPics SET FundId = @FundId, UserId = @UserId, AlertCategory = @Cat, Remarks = @Remarks,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.FundId, req.UserId, Cat = req.AlertCategory.Trim().ToUpperInvariant(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_HighRiskAlertPics WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_HighRiskAlertPics SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiHighRiskAlertPicDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Cat)>(new CommandDefinition("SELECT DocumentNumber, AlertCategory AS Cat FROM dbo.MI_HighRiskAlertPics WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Compliance PIC {m.DocumentNumber}", m.Cat), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Cat)>(new CommandDefinition("SELECT DocumentNumber, AlertCategory AS Cat FROM dbo.MI_HighRiskAlertPics WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Compliance PIC {m.DocumentNumber}", m.Cat);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiHighRiskAlertPicDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<PicRow>(new CommandDefinition("SELECT p.*, f.Code AS FundCode, f.Name AS FundName, u.Username, u.FullName FROM dbo.MI_HighRiskAlertPics p INNER JOIN dbo.MI_Funds f ON f.Id = p.FundId INNER JOIN dbo.AppUsers u ON u.Id = p.UserId WHERE p.Id = @Id AND p.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiHighRiskAlertPicDto MapRow(PicRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.FundId, r.FundCode, r.FundName, r.UserId, r.Username, r.FullName, r.AlertCategory, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class PicRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public Guid FundId { get; set; }
        public string FundCode { get; set; } = string.Empty;
        public string FundName { get; set; } = string.Empty;
        public Guid UserId { get; set; }
        public string Username { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string AlertCategory { get; set; } = "AML_HIGH_RISK";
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
