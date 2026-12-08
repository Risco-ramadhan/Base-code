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
// 0. Unified Lookups Repository for Sub 3 (Instruments & Market Data)
// =============================================================================
public sealed class MiInstrumentMarketLookupRepository(ISqlConnectionFactory connectionFactory)
{
    public async Task<MiInstrumentMarketLookupsDto> GetLookupsAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);

        const string sql = """
            SELECT Id, Code, Name, CAST(NULL AS NVARCHAR(200)) AS Extra
            FROM dbo.MI_Sectors
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT ss.Id, ss.Code, ss.Name, s.Code AS Extra
            FROM dbo.MI_SubSectors ss
            INNER JOIN dbo.MI_Sectors s ON s.Id = ss.SectorId
            WHERE ss.IsDeleted = 0 AND ss.ApprovalStatus = 2
            ORDER BY s.Code ASC, ss.Code ASC;

            SELECT ind.Id, ind.Code, ind.Name, ss.Code AS Extra
            FROM dbo.MI_Industries ind
            INNER JOIN dbo.MI_SubSectors ss ON ss.Id = ind.SubSectorId
            WHERE ind.IsDeleted = 0 AND ind.ApprovalStatus = 2
            ORDER BY ss.Code ASC, ind.Code ASC;

            SELECT si.Id, si.Code, si.Name, ind.Code AS Extra
            FROM dbo.MI_SubIndustries si
            INNER JOIN dbo.MI_Industries ind ON ind.Id = si.IndustryId
            WHERE si.IsDeleted = 0 AND si.ApprovalStatus = 2
            ORDER BY ind.Code ASC, si.Code ASC;

            SELECT Id, Code, Name, TypeCode, GroupType, BondType
            FROM dbo.MI_InstrumentTypes
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY GroupType ASC, Code ASC;

            SELECT Id, Code, Name, BoardType AS Extra
            FROM dbo.MI_Boards
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT i.Id, i.Code, i.Name, CAST(i.HoldingId AS NVARCHAR(50)) AS Extra
            FROM dbo.MI_Issuers i
            WHERE i.IsDeleted = 0 AND i.ApprovalStatus = 2
            ORDER BY i.Code ASC;

            SELECT Id, Code, Name, CAST(NULL AS NVARCHAR(200)) AS Extra
            FROM dbo.MI_Holdings
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT Id, Code, Name, BICode AS Extra
            FROM dbo.MI_Banks
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT bb.Id, bb.Code, bb.Name, CAST(bb.BankId AS NVARCHAR(50)) AS Extra
            FROM dbo.MI_BankBranches bb
            WHERE bb.IsDeleted = 0 AND bb.ApprovalStatus = 2 AND bb.IsEnabled = 1
            ORDER BY bb.Code ASC;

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

            SELECT i.Id, i.Code, i.Name, it.GroupType, it.Code AS InstrumentTypeCode, c.Code AS CurrencyCode
            FROM dbo.MI_Instruments i
            INNER JOIN dbo.MI_InstrumentTypes it ON it.Id = i.InstrumentTypeId
            INNER JOIN dbo.MI_Currencies c ON c.Id = i.CurrencyId
            WHERE i.IsDeleted = 0 AND i.ApprovalStatus = 2
            ORDER BY i.Code ASC;

            SELECT Id, Code, Name, Provider AS Extra
            FROM dbo.MI_Indices
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT CategoryCode, Code, DescOne AS Label, SubType
            FROM dbo.MI_MasterValues
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
              AND CategoryCode IN (
                  N'Country', N'BoardType', N'InterestDaysType', N'InterestPaymentType',
                  N'BondRating', N'RatingSource', N'InterestType', N'BondCouponFreq',
                  N'ReksadanaType', N'DepositCategory', N'FundFeeType', N'CompanyType'
              )
            ORDER BY CategoryCode ASC, Priority ASC, Code ASC;
            """;

        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: ct));

        var sectors = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var subSectors = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var industries = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var subIndustries = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var instrumentTypes = (await multi.ReadAsync<MiInstrumentTypeLookupDto>()).ToList();
        var boards = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var issuers = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var holdings = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var banks = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var bankBranches = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var markets = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var currencies = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var counterparts = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var instruments = (await multi.ReadAsync<MiInstrumentLookupDto>()).ToList();
        var indices = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var mvRows = (await multi.ReadAsync<(string CategoryCode, string Code, string Label, string? SubType)>()).ToList();

        var mvDict = mvRows
            .GroupBy(x => x.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<MiMasterValueOptionDto>)g.Select(x => new MiMasterValueOptionDto(x.Code, x.Label, x.SubType)).ToList(),
                StringComparer.OrdinalIgnoreCase);

        return new MiInstrumentMarketLookupsDto(
            sectors, subSectors, industries, subIndustries, instrumentTypes, boards,
            issuers, holdings, banks, bankBranches, markets, currencies, counterparts,
            instruments, indices, mvDict);
    }
}

// =============================================================================
// 1. Classification Repository (4-level hierarchy: Sector -> SubSector -> Industry -> SubIndustry)
// =============================================================================
public sealed class MiClassificationRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string MenuCode = "MI_CLASSIFICATIONS";

    // ------------------------- SECTORS -------------------------
    public async Task<MiListResultDto<MiSectorDto>> GetSectorsAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, "MI_Sectors", MenuCode, ct);

        var where = "s.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND s.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (s.Code LIKE @Search OR s.Name LIKE @Search OR s.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Sectors s WHERE {where};", param, cancellationToken: ct));
        var sql = $"""
            SELECT s.*,
                   (SELECT COUNT(1) FROM dbo.MI_SubSectors ss WHERE ss.SectorId = s.Id AND ss.IsDeleted = 0) AS SubSectorCount
            FROM dbo.MI_Sectors s
            WHERE {where}
            ORDER BY s.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        var rows = (await conn.QueryAsync<SectorRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiSectorDto>(
            new PagedResponse<MiSectorDto> { Items = rows.Select(r => MapSector(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiSectorDto> CreateSectorAsync(UpsertMiSectorRequest req, CancellationToken ct = default)
    {
        var code = RequireCode(req.Code, "Sector Code");
        var name = RequireName(req.Name, "Sector Name");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, "MI_Sectors", code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_SECTOR", "SEC", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Sectors (Id, DocumentNumber, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @Code, @Name, @Description, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, Code = code, Name = name, Description = req.Description?.Trim(), User = user }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget("MI_Sectors", MenuCode, id, docNo, $"Sector {code} — {name}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadSectorAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiSectorDto> UpdateSectorAsync(Guid id, UpsertMiSectorRequest req, CancellationToken ct = default)
    {
        var code = RequireCode(req.Code, "Sector Code");
        var name = RequireName(req.Name, "Sector Name");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureDraftAsync(scope.Connection, scope.Transaction, "MI_Sectors", id, "Sector", ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, "MI_Sectors", code, id, ct);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Sectors SET Code = @Code, Name = @Name, Description = @Description, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, Code = code, Name = name, Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadSectorAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public Task<bool> DeleteSectorAsync(Guid id, CancellationToken ct = default) => DeleteDraftSimpleAsync("MI_Sectors", id, "Sector", ct);
    public async Task<MiSectorDto> WorkflowSectorAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await ExecuteWorkflowAsync(scope.Connection, scope.Transaction, "MI_Sectors", "MiSector", id, action, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadSectorAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }
    public Task<MiBulkActionResultDto> BulkSectorAsync(MiBulkActionRequest req, CancellationToken ct = default) => BulkSimpleAsync("MI_Sectors", "MiSector", req, ct);

    // ------------------------- SUB SECTORS -------------------------
    public async Task<MiListResultDto<MiSubSectorDto>> GetSubSectorsAsync(
        ApprovalStatus? status, Guid? sectorId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, "MI_SubSectors", MenuCode, ct);

        var where = "ss.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ss.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (sectorId.HasValue) { where += " AND ss.SectorId = @SectorId"; param.Add("SectorId", sectorId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (ss.Code LIKE @Search OR ss.Name LIKE @Search OR s.Code LIKE @Search OR ss.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_SubSectors ss INNER JOIN dbo.MI_Sectors s ON s.Id = ss.SectorId WHERE {where};", param, cancellationToken: ct));
        var sql = $"""
            SELECT ss.*, s.Code AS SectorCode, s.Name AS SectorName,
                   (SELECT COUNT(1) FROM dbo.MI_Industries ind WHERE ind.SubSectorId = ss.Id AND ind.IsDeleted = 0) AS IndustryCount
            FROM dbo.MI_SubSectors ss
            INNER JOIN dbo.MI_Sectors s ON s.Id = ss.SectorId
            WHERE {where}
            ORDER BY s.Code ASC, ss.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        var rows = (await conn.QueryAsync<SubSectorRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiSubSectorDto>(
            new PagedResponse<MiSubSectorDto> { Items = rows.Select(r => MapSubSector(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiSubSectorDto> CreateSubSectorAsync(UpsertMiSubSectorRequest req, CancellationToken ct = default)
    {
        var code = RequireCode(req.Code, "Sub Sector Code");
        var name = RequireName(req.Name, "Sub Sector Name");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, "MI_SubSectors", code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_SUBSEC", "SSC", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_SubSectors (Id, DocumentNumber, SectorId, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @SectorId, @Code, @Name, @Description, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.SectorId, Code = code, Name = name, Description = req.Description?.Trim(), User = user }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget("MI_SubSectors", MenuCode, id, docNo, $"Sub Sector {code} — {name}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadSubSectorAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiSubSectorDto> UpdateSubSectorAsync(Guid id, UpsertMiSubSectorRequest req, CancellationToken ct = default)
    {
        var code = RequireCode(req.Code, "Sub Sector Code");
        var name = RequireName(req.Name, "Sub Sector Name");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureDraftAsync(scope.Connection, scope.Transaction, "MI_SubSectors", id, "Sub Sector", ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, "MI_SubSectors", code, id, ct);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_SubSectors SET SectorId = @SectorId, Code = @Code, Name = @Name, Description = @Description, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.SectorId, Code = code, Name = name, Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadSubSectorAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public Task<bool> DeleteSubSectorAsync(Guid id, CancellationToken ct = default) => DeleteDraftSimpleAsync("MI_SubSectors", id, "Sub Sector", ct);
    public async Task<MiSubSectorDto> WorkflowSubSectorAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await ExecuteWorkflowAsync(scope.Connection, scope.Transaction, "MI_SubSectors", "MiSubSector", id, action, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadSubSectorAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }
    public Task<MiBulkActionResultDto> BulkSubSectorAsync(MiBulkActionRequest req, CancellationToken ct = default) => BulkSimpleAsync("MI_SubSectors", "MiSubSector", req, ct);

    // ------------------------- INDUSTRIES -------------------------
    public async Task<MiListResultDto<MiIndustryDto>> GetIndustriesAsync(
        ApprovalStatus? status, Guid? subSectorId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, "MI_Industries", MenuCode, ct);

        var where = "ind.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ind.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (subSectorId.HasValue) { where += " AND ind.SubSectorId = @SubSectorId"; param.Add("SubSectorId", subSectorId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (ind.Code LIKE @Search OR ind.Name LIKE @Search OR ss.Code LIKE @Search OR ind.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Industries ind INNER JOIN dbo.MI_SubSectors ss ON ss.Id = ind.SubSectorId WHERE {where};", param, cancellationToken: ct));
        var sql = $"""
            SELECT ind.*, ss.Code AS SubSectorCode, ss.Name AS SubSectorName, s.Code AS SectorCode,
                   (SELECT COUNT(1) FROM dbo.MI_SubIndustries si WHERE si.IndustryId = ind.Id AND si.IsDeleted = 0) AS SubIndustryCount
            FROM dbo.MI_Industries ind
            INNER JOIN dbo.MI_SubSectors ss ON ss.Id = ind.SubSectorId
            INNER JOIN dbo.MI_Sectors s ON s.Id = ss.SectorId
            WHERE {where}
            ORDER BY ss.Code ASC, ind.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        var rows = (await conn.QueryAsync<IndustryRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiIndustryDto>(
            new PagedResponse<MiIndustryDto> { Items = rows.Select(r => MapIndustry(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiIndustryDto> CreateIndustryAsync(UpsertMiIndustryRequest req, CancellationToken ct = default)
    {
        var code = RequireCode(req.Code, "Industry Code");
        var name = RequireName(req.Name, "Industry Name");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, "MI_Industries", code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_INDUST", "IND", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Industries (Id, DocumentNumber, SubSectorId, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @SubSectorId, @Code, @Name, @Description, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.SubSectorId, Code = code, Name = name, Description = req.Description?.Trim(), User = user }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget("MI_Industries", MenuCode, id, docNo, $"Industry {code} — {name}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadIndustryAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiIndustryDto> UpdateIndustryAsync(Guid id, UpsertMiIndustryRequest req, CancellationToken ct = default)
    {
        var code = RequireCode(req.Code, "Industry Code");
        var name = RequireName(req.Name, "Industry Name");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureDraftAsync(scope.Connection, scope.Transaction, "MI_Industries", id, "Industry", ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, "MI_Industries", code, id, ct);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Industries SET SubSectorId = @SubSectorId, Code = @Code, Name = @Name, Description = @Description, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.SubSectorId, Code = code, Name = name, Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadIndustryAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public Task<bool> DeleteIndustryAsync(Guid id, CancellationToken ct = default) => DeleteDraftSimpleAsync("MI_Industries", id, "Industry", ct);
    public async Task<MiIndustryDto> WorkflowIndustryAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await ExecuteWorkflowAsync(scope.Connection, scope.Transaction, "MI_Industries", "MiIndustry", id, action, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadIndustryAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }
    public Task<MiBulkActionResultDto> BulkIndustryAsync(MiBulkActionRequest req, CancellationToken ct = default) => BulkSimpleAsync("MI_Industries", "MiIndustry", req, ct);

    // ------------------------- SUB INDUSTRIES -------------------------
    public async Task<MiListResultDto<MiSubIndustryDto>> GetSubIndustriesAsync(
        ApprovalStatus? status, Guid? industryId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, "MI_SubIndustries", MenuCode, ct);

        var where = "si.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND si.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (industryId.HasValue) { where += " AND si.IndustryId = @IndustryId"; param.Add("IndustryId", industryId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (si.Code LIKE @Search OR si.Name LIKE @Search OR ind.Code LIKE @Search OR si.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_SubIndustries si INNER JOIN dbo.MI_Industries ind ON ind.Id = si.IndustryId WHERE {where};", param, cancellationToken: ct));
        var sql = $"""
            SELECT si.*, ind.Code AS IndustryCode, ind.Name AS IndustryName, ss.Code AS SubSectorCode
            FROM dbo.MI_SubIndustries si
            INNER JOIN dbo.MI_Industries ind ON ind.Id = si.IndustryId
            INNER JOIN dbo.MI_SubSectors ss ON ss.Id = ind.SubSectorId
            WHERE {where}
            ORDER BY ind.Code ASC, si.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        var rows = (await conn.QueryAsync<SubIndustryRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiSubIndustryDto>(
            new PagedResponse<MiSubIndustryDto> { Items = rows.Select(r => MapSubIndustry(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiSubIndustryDto> CreateSubIndustryAsync(UpsertMiSubIndustryRequest req, CancellationToken ct = default)
    {
        var code = RequireCode(req.Code, "Sub Industry Code");
        var name = RequireName(req.Name, "Sub Industry Name");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, "MI_SubIndustries", code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_SUBIND", "SBI", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_SubIndustries (Id, DocumentNumber, IndustryId, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @IndustryId, @Code, @Name, @Description, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.IndustryId, Code = code, Name = name, Description = req.Description?.Trim(), User = user }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget("MI_SubIndustries", MenuCode, id, docNo, $"Sub Industry {code} — {name}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadSubIndustryAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiSubIndustryDto> UpdateSubIndustryAsync(Guid id, UpsertMiSubIndustryRequest req, CancellationToken ct = default)
    {
        var code = RequireCode(req.Code, "Sub Industry Code");
        var name = RequireName(req.Name, "Sub Industry Name");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureDraftAsync(scope.Connection, scope.Transaction, "MI_SubIndustries", id, "Sub Industry", ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, "MI_SubIndustries", code, id, ct);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_SubIndustries SET IndustryId = @IndustryId, Code = @Code, Name = @Name, Description = @Description, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.IndustryId, Code = code, Name = name, Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadSubIndustryAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public Task<bool> DeleteSubIndustryAsync(Guid id, CancellationToken ct = default) => DeleteDraftSimpleAsync("MI_SubIndustries", id, "Sub Industry", ct);
    public async Task<MiSubIndustryDto> WorkflowSubIndustryAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await ExecuteWorkflowAsync(scope.Connection, scope.Transaction, "MI_SubIndustries", "MiSubIndustry", id, action, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadSubIndustryAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }
    public Task<MiBulkActionResultDto> BulkSubIndustryAsync(MiBulkActionRequest req, CancellationToken ct = default) => BulkSimpleAsync("MI_SubIndustries", "MiSubIndustry", req, ct);

    // ------------------------- Shared Helpers -------------------------
    private async Task<bool> DeleteDraftSimpleAsync(string table, Guid id, string label, CancellationToken ct)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureDraftAsync(scope.Connection, scope.Transaction, table, id, label, ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            $"UPDATE dbo.{table} SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    private async Task ExecuteWorkflowAsync(IDbConnection conn, IDbTransaction tx, string table, string entityType, Guid id, string action, string? remarks, CancellationToken ct)
    {
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var meta = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(
                    new CommandDefinition($"SELECT DocumentNumber, Code, Name FROM dbo.{table} WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
                if (string.IsNullOrEmpty(meta.DocumentNumber)) throw new NotFoundException($"{entityType} not found.");
                await approvalEngine.SubmitAsync(conn, tx, new MiApprovalTarget(table, MenuCode, id, meta.DocumentNumber, $"{entityType} {meta.Code} — {meta.Name}", null), remarks, ct);
                break;
            case "approve":
                await approvalEngine.ApproveAsync(conn, tx, table, id, remarks, ct);
                break;
            case "reject":
                await approvalEngine.RejectAsync(conn, tx, table, id, remarks ?? string.Empty, ct);
                break;
            case "void":
                await approvalEngine.VoidAsync(conn, tx, table, id, remarks ?? string.Empty, ct);
                break;
            default:
                throw new ValidationException($"Unsupported workflow action '{action}'.");
        }
    }

    private async Task<MiBulkActionResultDto> BulkSimpleAsync(string table, string entityType, MiBulkActionRequest req, CancellationToken ct)
    {
        var result = await approvalEngine.BulkActionAsync(table, req.Ids, req.Action, req.Remarks,
            async (conn, tx, id, token) =>
            {
                var meta = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(
                    new CommandDefinition($"SELECT DocumentNumber, Code, Name FROM dbo.{table} WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
                if (string.IsNullOrEmpty(meta.DocumentNumber)) throw new NotFoundException($"{entityType} not found.");
                return new MiApprovalTarget(table, MenuCode, id, meta.DocumentNumber, $"{entityType} {meta.Code} — {meta.Name}", null);
            }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(result);
    }

    private static string RequireCode(string? raw, string field)
    {
        var v = (raw ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(v)) throw new ValidationException($"{field} is required.");
        return v;
    }

    private static string RequireName(string? raw, string field)
    {
        var v = (raw ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(v)) throw new ValidationException($"{field} is required.");
        return v;
    }

    private static async Task EnsureDraftAsync(IDbConnection conn, IDbTransaction tx, string table, Guid id, string label, CancellationToken ct)
    {
        var status = await conn.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition($"SELECT ApprovalStatus FROM dbo.{table} WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException($"{label} not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' {label} can be modified or deleted. Current status: {(ApprovalStatus)status}.");
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string table, string code, Guid? excludeId, CancellationToken ct)
    {
        var exists = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"""
            SELECT COUNT(1) FROM dbo.{table}
            WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2) AND Code = @Code AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """, new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (exists > 0) throw new ConflictException($"Code '{code}' already exists in an active record.");
    }

    private async Task<MiSectorDto> LoadSectorAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<SectorRow>(new CommandDefinition("""
            SELECT s.*, (SELECT COUNT(1) FROM dbo.MI_SubSectors ss WHERE ss.SectorId = s.Id AND ss.IsDeleted = 0) AS SubSectorCount
            FROM dbo.MI_Sectors s WHERE s.Id = @Id AND s.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Sector not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapSector(row, canApp);
    }

    private async Task<MiSubSectorDto> LoadSubSectorAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<SubSectorRow>(new CommandDefinition("""
            SELECT ss.*, s.Code AS SectorCode, s.Name AS SectorName,
                   (SELECT COUNT(1) FROM dbo.MI_Industries ind WHERE ind.SubSectorId = ss.Id AND ind.IsDeleted = 0) AS IndustryCount
            FROM dbo.MI_SubSectors ss INNER JOIN dbo.MI_Sectors s ON s.Id = ss.SectorId
            WHERE ss.Id = @Id AND ss.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Sub Sector not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapSubSector(row, canApp);
    }

    private async Task<MiIndustryDto> LoadIndustryAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<IndustryRow>(new CommandDefinition("""
            SELECT ind.*, ss.Code AS SubSectorCode, ss.Name AS SubSectorName, s.Code AS SectorCode,
                   (SELECT COUNT(1) FROM dbo.MI_SubIndustries si WHERE si.IndustryId = ind.Id AND si.IsDeleted = 0) AS SubIndustryCount
            FROM dbo.MI_Industries ind
            INNER JOIN dbo.MI_SubSectors ss ON ss.Id = ind.SubSectorId
            INNER JOIN dbo.MI_Sectors s ON s.Id = ss.SectorId
            WHERE ind.Id = @Id AND ind.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Industry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapIndustry(row, canApp);
    }

    private async Task<MiSubIndustryDto> LoadSubIndustryAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<SubIndustryRow>(new CommandDefinition("""
            SELECT si.*, ind.Code AS IndustryCode, ind.Name AS IndustryName, ss.Code AS SubSectorCode
            FROM dbo.MI_SubIndustries si
            INNER JOIN dbo.MI_Industries ind ON ind.Id = si.IndustryId
            INNER JOIN dbo.MI_SubSectors ss ON ss.Id = ind.SubSectorId
            WHERE si.Id = @Id AND si.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Sub Industry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapSubIndustry(row, canApp);
    }

    private static MiSectorDto MapSector(SectorRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.Description, r.SubSectorCount,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static MiSubSectorDto MapSubSector(SubSectorRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.SectorId, r.SectorCode, r.SectorName, r.Code, r.Name, r.Description, r.IndustryCount,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static MiIndustryDto MapIndustry(IndustryRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.SubSectorId, r.SubSectorCode, r.SubSectorName, r.SectorCode, r.Code, r.Name, r.Description, r.SubIndustryCount,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static MiSubIndustryDto MapSubIndustry(SubIndustryRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.IndustryId, r.IndustryCode, r.IndustryName, r.SubSectorCode, r.Code, r.Name, r.Description,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class SectorRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int SubSectorCount { get; set; }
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

    private sealed class SubSectorRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public Guid SectorId { get; set; }
        public string SectorCode { get; set; } = string.Empty;
        public string SectorName { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int IndustryCount { get; set; }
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

    private sealed class IndustryRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public Guid SubSectorId { get; set; }
        public string SubSectorCode { get; set; } = string.Empty;
        public string SubSectorName { get; set; } = string.Empty;
        public string SectorCode { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int SubIndustryCount { get; set; }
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

    private sealed class SubIndustryRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public Guid IndustryId { get; set; }
        public string IndustryCode { get; set; } = string.Empty;
        public string IndustryName { get; set; } = string.Empty;
        public string SubSectorCode { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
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
// 2a. Instrument Type Repository (MI_InstrumentTypes)
// =============================================================================
public sealed class MiInstrumentTypeRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_InstrumentTypes";
    public const string MenuCode = "MI_INSTRUMENT_TYPES_BOARDS";

    public static string GetGroupTypeName(int groupType) => groupType switch
    {
        1 => "Equity",
        2 => "Bond",
        3 => "Time Deposit",
        4 => "Mutual Fund",
        _ => "Other"
    };

    public async Task<MiListResultDto<MiInstrumentTypeDto>> GetListAsync(
        ApprovalStatus? status, int? groupType, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "t.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND t.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (groupType.HasValue) { where += " AND t.GroupType = @GroupType"; param.Add("GroupType", groupType.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (t.Code LIKE @Search OR t.Name LIKE @Search OR t.TypeCode LIKE @Search OR t.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_InstrumentTypes t WHERE {where};", param, cancellationToken: ct));
        var sql = $"""
            SELECT t.*,
                   (SELECT COUNT(1) FROM dbo.MI_Instruments i WHERE i.InstrumentTypeId = t.Id AND i.IsDeleted = 0) AS InstrumentCount
            FROM dbo.MI_InstrumentTypes t
            WHERE {where}
            ORDER BY t.GroupType ASC, t.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;
        var rows = (await conn.QueryAsync<InstrumentTypeRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiInstrumentTypeDto>(
            new PagedResponse<MiInstrumentTypeDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiInstrumentTypeDto> CreateAsync(UpsertMiInstrumentTypeRequest req, CancellationToken ct = default)
    {
        Validate(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var name = req.Name.Trim();
        var typeCode = req.TypeCode.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);
        var docNo = await sequenceService.NextAsync("MI_INSTTYPE", "ITY", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_InstrumentTypes
                (Id, DocumentNumber, Code, Name, TypeCode, GroupType, BondType, Description,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @Code, @Name, @TypeCode, @GroupType, @BondType, @Description,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new
        {
            Id = id, DocNo = docNo, Code = code, Name = name, TypeCode = typeCode,
            req.GroupType, BondType = req.GroupType == 2 ? req.BondType?.Trim() : null,
            Description = req.Description?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Instrument Type {code} — {name}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiInstrumentTypeDto> UpdateAsync(Guid id, UpsertMiInstrumentTypeRequest req, CancellationToken ct = default)
    {
        Validate(req);
        var code = req.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_InstrumentTypes WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Instrument Type not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' instrument types can be edited.");
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_InstrumentTypes
            SET Code = @Code, Name = @Name, TypeCode = @TypeCode, GroupType = @GroupType,
                BondType = @BondType, Description = @Description, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new
        {
            Id = id, Code = code, Name = req.Name.Trim(), TypeCode = req.TypeCode.Trim().ToUpperInvariant(),
            req.GroupType, BondType = req.GroupType == 2 ? req.BondType?.Trim() : null,
            Description = req.Description?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_InstrumentTypes WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Instrument Type not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' instrument types can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_InstrumentTypes SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiInstrumentTypeDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_InstrumentTypes WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Instrument Type not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Instrument Type {m.Code} — {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_InstrumentTypes WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Instrument Type not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Instrument Type {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static void Validate(UpsertMiInstrumentTypeRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Instrument Type Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Instrument Type Name is required.");
        if (string.IsNullOrWhiteSpace(req.TypeCode)) throw new ValidationException("Type Code is required.");
        if (req.GroupType is < 1 or > 4) throw new ValidationException("Group Type must be 1 (Equity), 2 (Bond), 3 (Time Deposit), or 4 (Mutual Fund).");
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var cnt = await conn.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_InstrumentTypes WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND (@ExcludeId IS NULL OR Id <> @ExcludeId);", new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (cnt > 0) throw new ConflictException($"Instrument Type code '{code}' already exists.");
    }

    private async Task<MiInstrumentTypeDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<InstrumentTypeRow>(new CommandDefinition("""
            SELECT t.*, (SELECT COUNT(1) FROM dbo.MI_Instruments i WHERE i.InstrumentTypeId = t.Id AND i.IsDeleted = 0) AS InstrumentCount
            FROM dbo.MI_InstrumentTypes t WHERE t.Id = @Id AND t.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Instrument Type not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiInstrumentTypeDto MapRow(InstrumentTypeRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.TypeCode, r.GroupType, GetGroupTypeName(r.GroupType), r.BondType, r.Description, r.InstrumentCount,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class InstrumentTypeRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string TypeCode { get; set; } = string.Empty;
        public int GroupType { get; set; }
        public string? BondType { get; set; }
        public string? Description { get; set; }
        public int InstrumentCount { get; set; }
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
// 2b. Board Repository (MI_Boards)
// =============================================================================
public sealed class MiBoardRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Boards";
    public const string MenuCode = "MI_INSTRUMENT_TYPES_BOARDS";

    public async Task<MiListResultDto<MiBoardDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "b.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND b.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (b.Code LIKE @Search OR b.Name LIKE @Search OR b.BoardType LIKE @Search OR b.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Boards b WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<BoardRow>(new CommandDefinition($"SELECT b.* FROM dbo.MI_Boards b WHERE {where} ORDER BY b.Code ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;", param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiBoardDto>(
            new PagedResponse<MiBoardDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiBoardDto> CreateAsync(UpsertMiBoardRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Board Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Board Name is required.");
        var code = req.Code.Trim().ToUpperInvariant();
        var boardType = string.IsNullOrWhiteSpace(req.BoardType) ? "RG" : req.BoardType.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Boards WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code;", new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Board code '{code}' already exists.");

        var docNo = await sequenceService.NextAsync("MI_BOARD", "BRD", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Boards (Id, DocumentNumber, Code, Name, BoardType, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @Code, @Name, @BoardType, @Description, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, Code = code, Name = req.Name.Trim(), BoardType = boardType, Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Board {code} — {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBoardDto> UpdateAsync(Guid id, UpsertMiBoardRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Board Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Board Name is required.");
        var code = req.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Boards WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Board not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' boards can be edited.");
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Boards WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND Id <> @Id;", new { Code = code, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Board code '{code}' already exists.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Boards SET Code = @Code, Name = @Name, BoardType = @BoardType, Description = @Description, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, Code = code, Name = req.Name.Trim(), BoardType = string.IsNullOrWhiteSpace(req.BoardType) ? "RG" : req.BoardType.Trim().ToUpperInvariant(), Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Boards WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Board not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' boards can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_Boards SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiBoardDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Boards WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Board not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Board {m.Code} — {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Boards WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Board not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Board {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiBoardDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<BoardRow>(new CommandDefinition("SELECT * FROM dbo.MI_Boards WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Board not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiBoardDto MapRow(BoardRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.BoardType, r.Description,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class BoardRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string BoardType { get; set; } = string.Empty;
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
