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
// 9a. Close Price Repository (MI_ClosePrices + Holiday Check + Excel Import)
// =============================================================================
public sealed class MiClosePriceRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_ClosePrices";
    public const string MenuCode = "MI_CLOSE_PRICES";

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

    public async Task<MiListResultDto<MiClosePriceDto>> GetListAsync(
        ApprovalStatus? status, DateOnly? fromDate, DateOnly? toDate, Guid? instrumentId, string? priceSource,
        string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "cp.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND cp.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fromDate.HasValue) { where += " AND cp.PriceDate >= @FromDate"; param.Add("FromDate", fromDate.Value); }
        if (toDate.HasValue) { where += " AND cp.PriceDate <= @ToDate"; param.Add("ToDate", toDate.Value); }
        if (instrumentId.HasValue) { where += " AND cp.InstrumentId = @InstrumentId"; param.Add("InstrumentId", instrumentId.Value); }
        if (!string.IsNullOrWhiteSpace(priceSource)) { where += " AND cp.PriceSource = @PriceSource"; param.Add("PriceSource", priceSource.Trim()); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (i.Code LIKE @Search OR i.Name LIKE @Search OR cp.PriceSource LIKE @Search OR cp.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_ClosePrices cp INNER JOIN dbo.MI_Instruments i ON i.Id = cp.InstrumentId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<ClosePriceRow>(new CommandDefinition($"""
            SELECT cp.*, i.Code AS InstrumentCode, i.Name AS InstrumentName, it.Code AS InstrumentTypeCode
            FROM dbo.MI_ClosePrices cp
            INNER JOIN dbo.MI_Instruments i ON i.Id = cp.InstrumentId
            INNER JOIN dbo.MI_InstrumentTypes it ON it.Id = i.InstrumentTypeId
            WHERE {where}
            ORDER BY cp.PriceDate DESC, i.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiClosePriceDto>(
            new PagedResponse<MiClosePriceDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiClosePriceDto> CreateAsync(UpsertMiClosePriceRequest req, CancellationToken ct = default)
    {
        if (req.ClosePriceValue < 0) throw new ValidationException("Close Price cannot be negative.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_ClosePrices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND PriceDate = @PriceDate AND InstrumentId = @InstrumentId;", new { req.PriceDate, req.InstrumentId }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("An active Close Price already exists for this date and instrument.");

        var docNo = await sequenceService.NextAsync("MI_CPR", "CPR", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var src = string.IsNullOrWhiteSpace(req.PriceSource) ? "Manual" : req.PriceSource.Trim();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_ClosePrices
                (Id, DocumentNumber, PriceDate, InstrumentId, ClosePriceValue, LowPriceValue, HighPriceValue,
                 MidPrice, IbpaPriceValue, TotalNavReksadana, PriceSource, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @PriceDate, @InstrumentId, @ClosePriceValue, @LowPriceValue, @HighPriceValue,
                 @MidPrice, @IbpaPriceValue, @TotalNavReksadana, @PriceSource, @Remarks,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new
        {
            Id = id, DocNo = docNo, req.PriceDate, req.InstrumentId, req.ClosePriceValue, req.LowPriceValue, req.HighPriceValue,
            req.MidPrice, req.IbpaPriceValue, req.TotalNavReksadana, PriceSource = src, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Close Price {req.PriceDate:yyyy-MM-dd}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiClosePriceDto> UpdateAsync(Guid id, UpsertMiClosePriceRequest req, CancellationToken ct = default)
    {
        if (req.ClosePriceValue < 0) throw new ValidationException("Close Price cannot be negative.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_ClosePrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Close Price not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' close prices can be edited.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_ClosePrices WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND PriceDate = @PriceDate AND InstrumentId = @InstrumentId AND Id <> @Id;", new { req.PriceDate, req.InstrumentId, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("Duplicate active Close Price for this date and instrument.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_ClosePrices
            SET PriceDate = @PriceDate, InstrumentId = @InstrumentId, ClosePriceValue = @ClosePriceValue,
                LowPriceValue = @LowPriceValue, HighPriceValue = @HighPriceValue, MidPrice = @MidPrice,
                IbpaPriceValue = @IbpaPriceValue, TotalNavReksadana = @TotalNavReksadana,
                PriceSource = @PriceSource, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new
        {
            Id = id, req.PriceDate, req.InstrumentId, req.ClosePriceValue, req.LowPriceValue, req.HighPriceValue,
            req.MidPrice, req.IbpaPriceValue, req.TotalNavReksadana,
            PriceSource = string.IsNullOrWhiteSpace(req.PriceSource) ? "Manual" : req.PriceSource.Trim(),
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
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_ClosePrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Close Price not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' close prices can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_ClosePrices SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiClosePriceDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly PriceDate, string Code)>(new CommandDefinition("SELECT cp.DocumentNumber, cp.PriceDate, i.Code FROM dbo.MI_ClosePrices cp INNER JOIN dbo.MI_Instruments i ON i.Id = cp.InstrumentId WHERE cp.Id = @Id AND cp.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Close Price not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Close Price {m.Code} ({m.PriceDate:yyyy-MM-dd})", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly PriceDate, string Code)>(new CommandDefinition("SELECT cp.DocumentNumber, cp.PriceDate, i.Code FROM dbo.MI_ClosePrices cp INNER JOIN dbo.MI_Instruments i ON i.Id = cp.InstrumentId WHERE cp.Id = @Id AND cp.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Close Price not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Close Price {m.Code} ({m.PriceDate:yyyy-MM-dd})", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    public byte[] BuildImportTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("ClosePrices");
        ws.Cell(1, 1).Value = "PriceDate";
        ws.Cell(1, 2).Value = "InstrumentCode";
        ws.Cell(1, 3).Value = "ClosePriceValue";
        ws.Cell(1, 4).Value = "LowPriceValue";
        ws.Cell(1, 5).Value = "HighPriceValue";
        ws.Cell(1, 6).Value = "MidPrice";
        ws.Cell(1, 7).Value = "IbpaPriceValue";
        ws.Cell(1, 8).Value = "TotalNavReksadana";
        ws.Cell(1, 9).Value = "PriceSource";
        ws.Row(1).Style.Font.Bold = true;
        ws.Cell(2, 1).Value = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ws.Cell(2, 2).Value = "BBCA";
        ws.Cell(2, 3).Value = 10200m;
        ws.Cell(2, 4).Value = 10050m;
        ws.Cell(2, 5).Value = 10300m;
        ws.Cell(2, 6).Value = 10175m;
        ws.Cell(2, 7).Value = 0m;
        ws.Cell(2, 8).Value = 0m;
        ws.Cell(2, 9).Value = "IDX";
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
        var instMap = (await conn.QueryAsync<(string Code, Guid Id)>(new CommandDefinition("SELECT Code, Id FROM dbo.MI_Instruments WHERE IsDeleted = 0;", cancellationToken: ct)))
            .GroupBy(x => x.Code, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            var rNum = row.RowNumber();
            var dateStr = row.Cell(1).GetFormattedString().Trim();
            var code = row.Cell(2).GetString().Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(dateStr) && string.IsNullOrWhiteSpace(code)) continue;

            if (!DateOnly.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var priceDate))
            { errors.Add($"Row {rNum}: Invalid PriceDate '{dateStr}'."); continue; }
            if (!instMap.TryGetValue(code, out var instId))
            { errors.Add($"Row {rNum}: Instrument '{code}' not found."); continue; }
            if (!TryDec(row.Cell(3), out var closeVal))
            { errors.Add($"Row {rNum}: Invalid ClosePriceValue."); continue; }

            TryDec(row.Cell(4), out var lowVal);
            TryDec(row.Cell(5), out var highVal);
            TryDec(row.Cell(6), out var midVal);
            TryDec(row.Cell(7), out var ibpaVal);
            TryDec(row.Cell(8), out var navVal);
            var source = row.Cell(9).GetString().Trim();
            if (string.IsNullOrWhiteSpace(source)) source = "ExcelImport";

            try
            {
                await CreateAsync(new UpsertMiClosePriceRequest(priceDate, instId, closeVal, lowVal, highVal, midVal, ibpaVal, navVal, source, null, submitImmediately), ct);
                imported++;
            }
            catch (Exception ex) { errors.Add($"Row {rNum}: {ex.Message}"); }
        }
        return new MiSimpleImportResultDto(rows.Count, imported, errors.Count, errors);
    }

    private static bool TryDec(IXLCell cell, out decimal val)
    {
        var raw = cell.GetFormattedString().Trim();
        if (string.IsNullOrEmpty(raw)) { val = 0; return true; }
        return decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out val);
    }

    private async Task<MiClosePriceDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<ClosePriceRow>(new CommandDefinition("""
            SELECT cp.*, i.Code AS InstrumentCode, i.Name AS InstrumentName, it.Code AS InstrumentTypeCode
            FROM dbo.MI_ClosePrices cp
            INNER JOIN dbo.MI_Instruments i ON i.Id = cp.InstrumentId
            INNER JOIN dbo.MI_InstrumentTypes it ON it.Id = i.InstrumentTypeId
            WHERE cp.Id = @Id AND cp.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Close Price not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiClosePriceDto MapRow(ClosePriceRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.PriceDate, r.InstrumentId, r.InstrumentCode, r.InstrumentName, r.InstrumentTypeCode,
        r.ClosePriceValue, r.LowPriceValue, r.HighPriceValue, r.MidPrice, r.IbpaPriceValue, r.TotalNavReksadana, r.PriceSource, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class ClosePriceRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly PriceDate { get; set; }
        public Guid InstrumentId { get; set; }
        public string InstrumentCode { get; set; } = string.Empty;
        public string InstrumentName { get; set; } = string.Empty;
        public string InstrumentTypeCode { get; set; } = string.Empty;
        public decimal ClosePriceValue { get; set; }
        public decimal LowPriceValue { get; set; }
        public decimal HighPriceValue { get; set; }
        public decimal MidPrice { get; set; }
        public decimal IbpaPriceValue { get; set; }
        public decimal TotalNavReksadana { get; set; }
        public string PriceSource { get; set; } = string.Empty;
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
// 9b. Internal Close Price Repository (MI_InternalClosePrices)
// =============================================================================
public sealed class MiInternalClosePriceRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_InternalClosePrices";
    public const string MenuCode = "MI_CLOSE_PRICES";

    public async Task<MiListResultDto<MiInternalClosePriceDto>> GetListAsync(
        ApprovalStatus? status, DateOnly? fromDate, DateOnly? toDate, Guid? instrumentId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "icp.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND icp.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fromDate.HasValue) { where += " AND icp.PriceDate >= @FromDate"; param.Add("FromDate", fromDate.Value); }
        if (toDate.HasValue) { where += " AND icp.PriceDate <= @ToDate"; param.Add("ToDate", toDate.Value); }
        if (instrumentId.HasValue) { where += " AND icp.InstrumentId = @InstrumentId"; param.Add("InstrumentId", instrumentId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (i.Code LIKE @Search OR icp.FundLabel LIKE @Search OR icp.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_InternalClosePrices icp INNER JOIN dbo.MI_Instruments i ON i.Id = icp.InstrumentId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<IcpRow>(new CommandDefinition($"""
            SELECT icp.*, i.Code AS InstrumentCode, i.Name AS InstrumentName
            FROM dbo.MI_InternalClosePrices icp INNER JOIN dbo.MI_Instruments i ON i.Id = icp.InstrumentId
            WHERE {where}
            ORDER BY icp.PriceDate DESC, i.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiInternalClosePriceDto>(
            new PagedResponse<MiInternalClosePriceDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiInternalClosePriceDto> CreateAsync(UpsertMiInternalClosePriceRequest req, CancellationToken ct = default)
    {
        if (req.ClosePriceValue < 0) throw new ValidationException("Close Price cannot be negative.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_ICP", "ICP", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var fundLabel = string.IsNullOrWhiteSpace(req.FundLabel) ? "Global Default" : req.FundLabel.Trim();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_InternalClosePrices
                (Id, DocumentNumber, PriceDate, FundId, FundLabel, InstrumentId, ClosePriceValue, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @PriceDate, @FundId, @FundLabel, @InstrumentId, @ClosePriceValue, @Remarks,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.PriceDate, req.FundId, FundLabel = fundLabel, req.InstrumentId, req.ClosePriceValue, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Internal Price {req.PriceDate:yyyy-MM-dd} ({fundLabel})", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiInternalClosePriceDto> UpdateAsync(Guid id, UpsertMiInternalClosePriceRequest req, CancellationToken ct = default)
    {
        if (req.ClosePriceValue < 0) throw new ValidationException("Close Price cannot be negative.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_InternalClosePrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Internal Close Price not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' internal prices can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_InternalClosePrices
            SET PriceDate = @PriceDate, FundId = @FundId, FundLabel = @FundLabel, InstrumentId = @InstrumentId,
                ClosePriceValue = @ClosePriceValue, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new { Id = id, req.PriceDate, req.FundId, FundLabel = string.IsNullOrWhiteSpace(req.FundLabel) ? "Global Default" : req.FundLabel.Trim(), req.InstrumentId, req.ClosePriceValue, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_InternalClosePrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Internal Close Price not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' internal prices can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_InternalClosePrices SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiInternalClosePriceDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly PriceDate, string Code)>(new CommandDefinition("SELECT icp.DocumentNumber, icp.PriceDate, i.Code FROM dbo.MI_InternalClosePrices icp INNER JOIN dbo.MI_Instruments i ON i.Id = icp.InstrumentId WHERE icp.Id = @Id AND icp.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Internal Close Price not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Internal Price {m.Code} ({m.PriceDate:yyyy-MM-dd})", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly PriceDate, string Code)>(new CommandDefinition("SELECT icp.DocumentNumber, icp.PriceDate, i.Code FROM dbo.MI_InternalClosePrices icp INNER JOIN dbo.MI_Instruments i ON i.Id = icp.InstrumentId WHERE icp.Id = @Id AND icp.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Record not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Internal Price {m.Code} ({m.PriceDate:yyyy-MM-dd})", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiInternalClosePriceDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<IcpRow>(new CommandDefinition("""
            SELECT icp.*, i.Code AS InstrumentCode, i.Name AS InstrumentName
            FROM dbo.MI_InternalClosePrices icp INNER JOIN dbo.MI_Instruments i ON i.Id = icp.InstrumentId
            WHERE icp.Id = @Id AND icp.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Internal Close Price not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiInternalClosePriceDto MapRow(IcpRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.PriceDate, r.FundId, r.FundLabel, r.InstrumentId, r.InstrumentCode, r.InstrumentName, r.ClosePriceValue, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class IcpRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly PriceDate { get; set; }
        public Guid? FundId { get; set; }
        public string FundLabel { get; set; } = string.Empty;
        public Guid InstrumentId { get; set; }
        public string InstrumentCode { get; set; } = string.Empty;
        public string InstrumentName { get; set; } = string.Empty;
        public decimal ClosePriceValue { get; set; }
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
// 9c. Range Price Repository (MI_RangePrices + Pure Out-of-Range Guard)
// =============================================================================
public sealed class MiRangePriceRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_RangePrices";
    public const string MenuCode = "MI_CLOSE_PRICES";

    // Pure Range Guard used by MiBondPriceRepository and Unit Tests
    public static bool IsPriceOutOfRange(
        decimal lastPrice, decimal todayPrice,
        decimal minPrice, decimal maxPrice,
        decimal minPricePercent, decimal maxPricePercent)
    {
        if (maxPrice > 0 && (todayPrice < minPrice || todayPrice > maxPrice))
            return true;

        if (lastPrice > 0 && (minPricePercent != 0 || maxPricePercent != 0))
        {
            var pctChange = ((todayPrice - lastPrice) / lastPrice) * 100m;
            if (pctChange < minPricePercent || pctChange > maxPricePercent)
                return true;
        }
        return false;
    }

    public async Task<MiListResultDto<MiRangePriceDto>> GetListAsync(
        ApprovalStatus? status, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_RangePrices WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<RangePriceRow>(new CommandDefinition($"SELECT * FROM dbo.MI_RangePrices WHERE {where} ORDER BY CreatedAt DESC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;", param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiRangePriceDto>(
            new PagedResponse<MiRangePriceDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiRangePriceDto> CreateAsync(UpsertMiRangePriceRequest req, CancellationToken ct = default)
    {
        if (req.MaxPrice > 0 && req.MinPrice > req.MaxPrice) throw new ValidationException("Min Price cannot exceed Max Price.");
        if (req.MinPricePercent > req.MaxPricePercent) throw new ValidationException("Min Price % cannot exceed Max Price %.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_RPR", "RPR", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_RangePrices (Id, DocumentNumber, MinPrice, MaxPrice, MinPricePercent, MaxPricePercent, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @MinPrice, @MaxPrice, @MinPricePercent, @MaxPricePercent, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.MinPrice, req.MaxPrice, req.MinPricePercent, req.MaxPricePercent, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Range Price [{req.MinPrice}..{req.MaxPrice}]", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiRangePriceDto> UpdateAsync(Guid id, UpsertMiRangePriceRequest req, CancellationToken ct = default)
    {
        if (req.MaxPrice > 0 && req.MinPrice > req.MaxPrice) throw new ValidationException("Min Price cannot exceed Max Price.");
        if (req.MinPricePercent > req.MaxPricePercent) throw new ValidationException("Min Price % cannot exceed Max Price %.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_RangePrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Range Price rule not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' range price rules can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_RangePrices SET MinPrice = @MinPrice, MaxPrice = @MaxPrice, MinPricePercent = @MinPricePercent, MaxPricePercent = @MaxPricePercent, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.MinPrice, req.MaxPrice, req.MinPricePercent, req.MaxPricePercent, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_RangePrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Range Price rule not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' range price rules can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_RangePrices SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiRangePriceDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var docNo = await scope.Connection.QueryFirstOrDefaultAsync<string?>(new CommandDefinition("SELECT DocumentNumber FROM dbo.MI_RangePrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
                    ?? throw new NotFoundException("Range Price rule not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Range Price {docNo}", null), remarks, ct);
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

    private async Task<MiRangePriceDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<RangePriceRow>(new CommandDefinition("SELECT * FROM dbo.MI_RangePrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Range Price rule not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiRangePriceDto MapRow(RangePriceRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.MinPrice, r.MaxPrice, r.MinPricePercent, r.MaxPricePercent, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class RangePriceRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public decimal MinPrice { get; set; }
        public decimal MaxPrice { get; set; }
        public decimal MinPricePercent { get; set; }
        public decimal MaxPricePercent { get; set; }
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
// 9d. MI Bond Price Repository (MI_BondPrices + MI_BondPriceDetails + Range Guard)
// =============================================================================
public sealed class MiBondPriceRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_BondPrices";
    public const string MenuCode = "MI_CLOSE_PRICES";

    public async Task<MiListResultDto<MiBondPriceDto>> GetListAsync(
        ApprovalStatus? status, DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "bp.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND bp.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fromDate.HasValue) { where += " AND bp.PriceDate >= @FromDate"; param.Add("FromDate", fromDate.Value); }
        if (toDate.HasValue) { where += " AND bp.PriceDate <= @ToDate"; param.Add("ToDate", toDate.Value); }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_BondPrices bp WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<BondPriceRow>(new CommandDefinition($"""
            SELECT bp.* FROM dbo.MI_BondPrices bp WHERE {where}
            ORDER BY bp.PriceDate DESC, bp.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var detailMap = await LoadDetailsMapAsync(conn, null, rows.Select(r => r.Id).ToList(), ct);
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiBondPriceDto>(
            new PagedResponse<MiBondPriceDto>
            {
                Items = rows.Select(r => MapRow(r, detailMap.GetValueOrDefault(r.Id) ?? [], r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
                Page = p, PageSize = ps, TotalCount = total
            },
            counts, reqApp, stepCnt);
    }

    public async Task<MiBondPriceDto> CreateAsync(UpsertMiBondPriceRequest req, CancellationToken ct = default)
    {
        if (req.Details is null || req.Details.Count == 0)
            throw new ValidationException("At least one Bond Price detail line is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var activeRange = await LoadLatestApprovedRangeAsync(scope.Connection, scope.Transaction, ct);

        var docNo = await sequenceService.NextAsync("MI_BPR", "BPR", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        var computed = ComputeDetails(id, req.Details, activeRange);
        var totalChange = computed.Sum(x => x.ChangeAmount);
        var oorCount = computed.Count(x => x.IsOutOfRange);
        var logMsg = string.IsNullOrWhiteSpace(req.LogMessage)
            ? (oorCount > 0 ? $"WARNING: {oorCount} bond price line(s) exceeded Range Price tolerance." : "All bond price lines within Range Price tolerance.")
            : req.LogMessage.Trim();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_BondPrices (Id, DocumentNumber, PriceDate, LogMessage, TotalChangeAmount, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @PriceDate, @LogMessage, @TotalChangeAmount, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.PriceDate, LogMessage = logMsg, TotalChangeAmount = totalChange, Remarks = req.Remarks?.Trim(), User = user }, scope.Transaction, cancellationToken: ct));

        await InsertDetailsAsync(scope.Connection, scope.Transaction, computed, ct);

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"MI Bond Price {req.PriceDate:yyyy-MM-dd} ({oorCount} alert)", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBondPriceDto> UpdateAsync(Guid id, UpsertMiBondPriceRequest req, CancellationToken ct = default)
    {
        if (req.Details is null || req.Details.Count == 0)
            throw new ValidationException("At least one Bond Price detail line is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BondPrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("MI Bond Price batch not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' MI Bond Price batches can be edited.");

        var activeRange = await LoadLatestApprovedRangeAsync(scope.Connection, scope.Transaction, ct);
        var computed = ComputeDetails(id, req.Details, activeRange);
        var totalChange = computed.Sum(x => x.ChangeAmount);
        var oorCount = computed.Count(x => x.IsOutOfRange);
        var logMsg = string.IsNullOrWhiteSpace(req.LogMessage)
            ? (oorCount > 0 ? $"WARNING: {oorCount} bond price line(s) exceeded Range Price tolerance." : "All bond price lines within Range Price tolerance.")
            : req.LogMessage.Trim();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_BondPrices
            SET PriceDate = @PriceDate, LogMessage = @LogMessage, TotalChangeAmount = @TotalChangeAmount,
                Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            DELETE FROM dbo.MI_BondPriceDetails WHERE BondPriceId = @Id;
            """, new { Id = id, req.PriceDate, LogMessage = logMsg, TotalChangeAmount = totalChange, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        await InsertDetailsAsync(scope.Connection, scope.Transaction, computed, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BondPrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("MI Bond Price batch not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' MI Bond Price batches can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_BondPrices SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiBondPriceDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly PriceDate)>(new CommandDefinition("SELECT DocumentNumber, PriceDate FROM dbo.MI_BondPrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("MI Bond Price batch not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"MI Bond Price {m.PriceDate:yyyy-MM-dd}", null), remarks, ct);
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

    private sealed record ComputedDetail(Guid Id, Guid BondPriceId, Guid? FundId, string FundLabel, Guid InstrumentId, decimal Holding, decimal LastPrice, decimal TodayPrice, decimal ChangePrice, decimal ChangeAmount, bool IsOutOfRange);

    private static List<ComputedDetail> ComputeDetails(
        Guid bondPriceId,
        IReadOnlyList<UpsertMiBondPriceDetailItem> items,
        (decimal MinPrice, decimal MaxPrice, decimal MinPricePercent, decimal MaxPricePercent)? rule)
    {
        var list = new List<ComputedDetail>(items.Count);
        foreach (var d in items)
        {
            var chgPrice = d.TodayPrice - d.LastPrice;
            var chgAmount = Math.Round(d.Holding * chgPrice / 100m, 4);
            var oor = rule.HasValue && MiRangePriceRepository.IsPriceOutOfRange(
                d.LastPrice, d.TodayPrice, rule.Value.MinPrice, rule.Value.MaxPrice, rule.Value.MinPricePercent, rule.Value.MaxPricePercent);
            list.Add(new ComputedDetail(
                Guid.NewGuid(), bondPriceId, d.FundId,
                string.IsNullOrWhiteSpace(d.FundLabel) ? "Global Bond Pool" : d.FundLabel.Trim(),
                d.InstrumentId, d.Holding, d.LastPrice, d.TodayPrice, chgPrice, chgAmount, oor));
        }
        return list;
    }

    private static async Task<(decimal MinPrice, decimal MaxPrice, decimal MinPricePercent, decimal MaxPricePercent)?> LoadLatestApprovedRangeAsync(IDbConnection conn, IDbTransaction tx, CancellationToken ct)
    {
        return await conn.QueryFirstOrDefaultAsync<(decimal MinPrice, decimal MaxPrice, decimal MinPricePercent, decimal MaxPricePercent)?>(new CommandDefinition("""
            SELECT TOP 1 MinPrice, MaxPrice, MinPricePercent, MaxPricePercent
            FROM dbo.MI_RangePrices
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY FinalizedAt DESC, CreatedAt DESC;
            """, transaction: tx, cancellationToken: ct));
    }

    private static async Task InsertDetailsAsync(IDbConnection conn, IDbTransaction tx, IReadOnlyList<ComputedDetail> details, CancellationToken ct)
    {
        const string sql = """
            INSERT INTO dbo.MI_BondPriceDetails
                (Id, BondPriceId, FundId, FundLabel, InstrumentId, Holding, LastPrice, TodayPrice, ChangePrice, ChangeAmount, IsOutOfRange)
            VALUES
                (@Id, @BondPriceId, @FundId, @FundLabel, @InstrumentId, @Holding, @LastPrice, @TodayPrice, @ChangePrice, @ChangeAmount, @IsOutOfRange);
            """;
        await conn.ExecuteAsync(new CommandDefinition(sql, details, tx, cancellationToken: ct));
    }

    private static async Task<Dictionary<Guid, IReadOnlyList<MiBondPriceDetailDto>>> LoadDetailsMapAsync(IDbConnection conn, IDbTransaction? tx, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var rows = (await conn.QueryAsync<MiBondPriceDetailDto>(new CommandDefinition("""
            SELECT d.Id, d.BondPriceId, d.FundId, d.FundLabel, d.InstrumentId, i.Code AS InstrumentCode, i.Name AS InstrumentName,
                   d.Holding, d.LastPrice, d.TodayPrice, d.ChangePrice, d.ChangeAmount, d.IsOutOfRange
            FROM dbo.MI_BondPriceDetails d
            INNER JOIN dbo.MI_Instruments i ON i.Id = d.InstrumentId
            WHERE d.BondPriceId IN @Ids
            ORDER BY d.IsOutOfRange DESC, i.Code ASC;
            """, new { Ids = ids }, tx, cancellationToken: ct))).ToList();
        return rows.GroupBy(x => x.BondPriceId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiBondPriceDetailDto>)g.ToList());
    }

    private async Task<MiBondPriceDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<BondPriceRow>(new CommandDefinition("SELECT * FROM dbo.MI_BondPrices WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("MI Bond Price batch not found.");
        var details = (await LoadDetailsMapAsync(conn, tx, [id], ct)).GetValueOrDefault(id) ?? [];
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, details, canApp);
    }

    private static MiBondPriceDto MapRow(BondPriceRow r, IReadOnlyList<MiBondPriceDetailDto> details, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.PriceDate, r.LogMessage, r.TotalChangeAmount, details.Count, details.Count(d => d.IsOutOfRange), details, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class BondPriceRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly PriceDate { get; set; }
        public string? LogMessage { get; set; }
        public decimal TotalChangeAmount { get; set; }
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
// 10. Market AUM Repository (MI_MarketAums + Holiday Check + Excel Import)
// =============================================================================
public sealed class MiMarketAumRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_MarketAums";
    public const string MenuCode = "MI_MARKET_AUM";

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

    public async Task<MiListResultDto<MiMarketAumDto>> GetListAsync(
        ApprovalStatus? status, DateOnly? fromDate, DateOnly? toDate, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fromDate.HasValue) { where += " AND AumDate >= @FromDate"; param.Add("FromDate", fromDate.Value); }
        if (toDate.HasValue) { where += " AND AumDate <= @ToDate"; param.Add("ToDate", toDate.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (DocumentNumber LIKE @Search OR Source LIKE @Search OR Remarks LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_MarketAums WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<MarketAumRow>(new CommandDefinition($"SELECT * FROM dbo.MI_MarketAums WHERE {where} ORDER BY AumDate DESC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;", param, cancellationToken: ct))).ToList();
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiMarketAumDto>(
            new PagedResponse<MiMarketAumDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiMarketAumDto> CreateAsync(UpsertMiMarketAumRequest req, CancellationToken ct = default)
    {
        if (req.Amount < 0) throw new ValidationException("Market AUM Amount cannot be negative.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_MarketAums WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND AumDate = @AumDate;", new { req.AumDate }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"An active Market AUM entry already exists for {req.AumDate:yyyy-MM-dd}.");

        var docNo = await sequenceService.NextAsync("MI_AUM", "AUM", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var src = string.IsNullOrWhiteSpace(req.Source) ? "Manual" : req.Source.Trim();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_MarketAums (Id, DocumentNumber, AumDate, Amount, Source, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @AumDate, @Amount, @Source, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.AumDate, req.Amount, Source = src, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Market AUM {req.AumDate:yyyy-MM-dd}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMarketAumDto> UpdateAsync(Guid id, UpsertMiMarketAumRequest req, CancellationToken ct = default)
    {
        if (req.Amount < 0) throw new ValidationException("Market AUM Amount cannot be negative.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_MarketAums WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Market AUM entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Market AUM entries can be edited.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_MarketAums WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND AumDate = @AumDate AND Id <> @Id;", new { req.AumDate, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Duplicate active Market AUM entry for {req.AumDate:yyyy-MM-dd}.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_MarketAums SET AumDate = @AumDate, Amount = @Amount, Source = @Source, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.AumDate, req.Amount, Source = string.IsNullOrWhiteSpace(req.Source) ? "Manual" : req.Source.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_MarketAums WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Market AUM entry not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Market AUM entries can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_MarketAums SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiMarketAumDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly AumDate)>(new CommandDefinition("SELECT DocumentNumber, AumDate FROM dbo.MI_MarketAums WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Market AUM entry not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Market AUM {m.AumDate:yyyy-MM-dd}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly AumDate)>(new CommandDefinition("SELECT DocumentNumber, AumDate FROM dbo.MI_MarketAums WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Market AUM entry not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Market AUM {m.AumDate:yyyy-MM-dd}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    public byte[] BuildImportTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("MarketAUM");
        ws.Cell(1, 1).Value = "AumDate";
        ws.Cell(1, 2).Value = "Amount";
        ws.Cell(1, 3).Value = "Source";
        ws.Cell(1, 4).Value = "Remarks";
        ws.Row(1).Style.Font.Bold = true;
        ws.Cell(2, 1).Value = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ws.Cell(2, 2).Value = 515000000000000m;
        ws.Cell(2, 3).Value = "OJK";
        ws.Cell(2, 4).Value = "Industry Mutual Fund AUM (IDR)";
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

        foreach (var row in rows)
        {
            var rNum = row.RowNumber();
            var dateStr = row.Cell(1).GetFormattedString().Trim();
            var amtStr = row.Cell(2).GetFormattedString().Trim();
            var src = row.Cell(3).GetString().Trim();
            var remarks = row.Cell(4).GetString().Trim();
            if (string.IsNullOrWhiteSpace(dateStr) && string.IsNullOrWhiteSpace(amtStr)) continue;

            if (!DateOnly.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var aumDate))
            { errors.Add($"Row {rNum}: Invalid AumDate '{dateStr}'."); continue; }
            if (!decimal.TryParse(amtStr, NumberStyles.Any, CultureInfo.InvariantCulture, out var amt))
            { errors.Add($"Row {rNum}: Invalid Amount '{amtStr}'."); continue; }

            try
            {
                await CreateAsync(new UpsertMiMarketAumRequest(aumDate, amt, string.IsNullOrWhiteSpace(src) ? "ExcelImport" : src, remarks, submitImmediately), ct);
                imported++;
            }
            catch (Exception ex) { errors.Add($"Row {rNum}: {ex.Message}"); }
        }
        return new MiSimpleImportResultDto(rows.Count, imported, errors.Count, errors);
    }

    private async Task<MiMarketAumDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<MarketAumRow>(new CommandDefinition("SELECT * FROM dbo.MI_MarketAums WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Market AUM entry not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiMarketAumDto MapRow(MarketAumRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.AumDate, r.Amount, r.Source, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class MarketAumRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly AumDate { get; set; }
        public decimal Amount { get; set; }
        public string Source { get; set; } = string.Empty;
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
