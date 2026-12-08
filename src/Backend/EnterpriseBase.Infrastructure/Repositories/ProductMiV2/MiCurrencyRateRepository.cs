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

namespace EnterpriseBase.Infrastructure.Repositories.ProductMiV2;

// =============================================================================
// 5. Currency Rate Repository (MI_CurrencyRates) — 100% Dapper + Excel/CSV Import
// =============================================================================
public sealed class MiCurrencyRateRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_CurrencyRates";
    public const string MenuCode = "MI_CURRENCY_RATES";

    public async Task<HolidayCheckResultDto> CheckHolidayAsync(DateOnly date, CancellationToken ct = default)
    {
        var isWeekend = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);

        const string sql = """
            SELECT TOP 1 CONCAT(m.Code, ': ', h.Description)
            FROM dbo.MI_MarketHolidays h
            INNER JOIN dbo.MI_Markets m ON m.Id = h.MarketId
            WHERE h.IsDeleted = 0
              AND h.ApprovalStatus = 2
              AND h.HolidayDate = @Date
            ORDER BY CASE WHEN m.Code IN ('BI', 'IDX') THEN 0 ELSE 1 END;
            """;

        var desc = await conn.ExecuteScalarAsync<string?>(new CommandDefinition(sql, new { Date = date }, cancellationToken: ct));
        return new HolidayCheckResultDto(!string.IsNullOrWhiteSpace(desc), isWeekend, desc);
    }

    public async Task<MiListResultDto<MiCurrencyRateDto>> GetListAsync(
        ApprovalStatus? status,
        DateOnly? fromDate,
        DateOnly? toDate,
        Guid? fromCurrencyId,
        Guid? toCurrencyId,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApproval, stepCount) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "r.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND r.ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (fromDate.HasValue)
        {
            where += " AND r.RateDate >= @FromDate";
            param.Add("FromDate", fromDate.Value);
        }
        if (toDate.HasValue)
        {
            where += " AND r.RateDate <= @ToDate";
            param.Add("ToDate", toDate.Value);
        }
        if (fromCurrencyId.HasValue)
        {
            where += " AND r.FromCurrencyId = @FromCurrencyId";
            param.Add("FromCurrencyId", fromCurrencyId.Value);
        }
        if (toCurrencyId.HasValue)
        {
            where += " AND r.ToCurrencyId = @ToCurrencyId";
            param.Add("ToCurrencyId", toCurrencyId.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (r.DocumentNumber LIKE @Search OR fc.Code LIKE @Search OR tc.Code LIKE @Search OR r.RateSource LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var totalSql = $"""
            SELECT COUNT(1)
            FROM dbo.MI_CurrencyRates r
            INNER JOIN dbo.MI_Currencies fc ON fc.Id = r.FromCurrencyId
            INNER JOIN dbo.MI_Currencies tc ON tc.Id = r.ToCurrencyId
            WHERE {where};
            """;

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition(totalSql, param, cancellationToken: ct));

        var sql = $"""
            SELECT
                r.*,
                fc.Code AS FromCurrencyCode,
                fc.Name AS FromCurrencyName,
                tc.Code AS ToCurrencyCode,
                tc.Name AS ToCurrencyName
            FROM dbo.MI_CurrencyRates r
            INNER JOIN dbo.MI_Currencies fc ON fc.Id = r.FromCurrencyId
            INNER JOIN dbo.MI_Currencies tc ON tc.Id = r.ToCurrencyId
            WHERE {where}
            ORDER BY r.RateDate DESC, fc.Code ASC, tc.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<CurrencyRateRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiCurrencyRateDto>(
            new PagedResponse<MiCurrencyRateDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiCurrencyRateDto> CreateAsync(UpsertMiCurrencyRateRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureNoDuplicateAsync(scope.Connection, scope.Transaction, req.RateDate, req.FromCurrencyId, req.ToCurrencyId, null, ct);

        var docNo = await sequenceService.NextAsync("MI_CURRATE", "CRT", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";
        var source = NormalizeSource(req.RateSource);

        const string sql = """
            INSERT INTO dbo.MI_CurrencyRates
                (Id, DocumentNumber, RateDate, FromCurrencyId, ToCurrencyId, Rate, RateSource,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @RateDate, @FromCurrencyId, @ToCurrencyId, @Rate, @RateSource,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            req.RateDate,
            req.FromCurrencyId,
            req.ToCurrencyId,
            req.Rate,
            RateSource = source,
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

    public async Task<MiCurrencyRateDto> UpdateAsync(Guid id, UpsertMiCurrencyRateRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_CurrencyRates WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Currency Rate not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' currency rates can be edited. Current status: {(ApprovalStatus)status}.");

        await EnsureNoDuplicateAsync(scope.Connection, scope.Transaction, req.RateDate, req.FromCurrencyId, req.ToCurrencyId, id, ct);

        const string sql = """
            UPDATE dbo.MI_CurrencyRates
            SET RateDate = @RateDate, FromCurrencyId = @FromCurrencyId, ToCurrencyId = @ToCurrencyId,
                Rate = @Rate, RateSource = @RateSource,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            req.RateDate,
            req.FromCurrencyId,
            req.ToCurrencyId,
            req.Rate,
            RateSource = NormalizeSource(req.RateSource),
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
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_CurrencyRates WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Currency Rate not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' currency rates can be deleted.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_CurrencyRates SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiCurrencyRateDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCurrencyRateDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCurrencyRateDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCurrencyRateDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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

    /// <summary>
    /// Generates downloadable Excel (.xlsx) template for either Standard or BI Middle Rate import.
    /// </summary>
    public byte[] GenerateTemplateExcel(string templateType)
    {
        using var wb = new XLWorkbook();
        var isBi = templateType.Equals("BIMiddleRate", StringComparison.OrdinalIgnoreCase);
        var ws = wb.Worksheets.Add(isBi ? "BI_Middle_Rate" : "Currency_Rates");

        if (isBi)
        {
            ws.Cell(1, 1).Value = "RateDate (YYYY-MM-DD)";
            ws.Cell(1, 2).Value = "FromCurrency";
            ws.Cell(1, 3).Value = "ToCurrency";
            ws.Cell(1, 4).Value = "BuyRate";
            ws.Cell(1, 5).Value = "SellRate";
            ws.Cell(1, 6).Value = "MiddleRate (Optional, auto-avg if blank)";

            ws.Cell(2, 1).Value = DateTime.Today.ToString("yyyy-MM-dd");
            ws.Cell(2, 2).Value = "USD";
            ws.Cell(2, 3).Value = "IDR";
            ws.Cell(2, 4).Value = 15800;
            ws.Cell(2, 5).Value = 15900;
            ws.Cell(2, 6).Value = 15850;
        }
        else
        {
            ws.Cell(1, 1).Value = "RateDate (YYYY-MM-DD)";
            ws.Cell(1, 2).Value = "FromCurrency";
            ws.Cell(1, 3).Value = "ToCurrency";
            ws.Cell(1, 4).Value = "Rate";

            ws.Cell(2, 1).Value = DateTime.Today.ToString("yyyy-MM-dd");
            ws.Cell(2, 2).Value = "USD";
            ws.Cell(2, 3).Value = "IDR";
            ws.Cell(2, 4).Value = 15850.25;
        }

        ws.Row(1).Style.Font.Bold = true;
        ws.Columns().AdjustToContents();

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }

    /// <summary>
    /// Imports Currency Rates from .xlsx or .csv (supports Standard and BI Middle Rate templates).
    /// All imported rows start in Draft (or Submitted if submitImmediately = true) so full approval is preserved.
    /// </summary>
    public async Task<ImportCurrencyRateResultDto> ImportAsync(
        Stream fileStream,
        string fileName,
        string importMode,
        bool submitImmediately,
        CancellationToken ct = default)
    {
        var isBi = importMode.Equals("BIMiddleRate", StringComparison.OrdinalIgnoreCase);
        var rateSource = isBi ? "BIMiddleRate" : "Import";
        var parsedRows = ParseImportFile(fileStream, fileName, isBi);
        if (parsedRows.Count == 0)
            throw new ValidationException("Uploaded file contains no data rows.");

        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var currencies = (await conn.QueryAsync<(Guid Id, string Code)>(
            new CommandDefinition("SELECT Id, Code FROM dbo.MI_Currencies WHERE IsDeleted = 0 AND ApprovalStatus = 2;", cancellationToken: ct)))
            .ToDictionary(x => x.Code.ToUpperInvariant(), x => x.Id);

        var results = new List<ImportCurrencyRateRowResultDto>(parsedRows.Count);
        var user = currentUser.Username ?? "system";

        foreach (var row in parsedRows)
        {
            if (row.ParseError is not null)
            {
                results.Add(new ImportCurrencyRateRowResultDto(row.RowNumber, row.RawDate, row.FromCode, row.ToCode, row.Rate, false, row.ParseError, null));
                continue;
            }

            if (!currencies.TryGetValue(row.FromCode!.ToUpperInvariant(), out var fromId))
            {
                results.Add(new ImportCurrencyRateRowResultDto(row.RowNumber, row.RawDate, row.FromCode, row.ToCode, row.Rate, false, $"Approved currency '{row.FromCode}' not found.", null));
                continue;
            }
            if (!currencies.TryGetValue(row.ToCode!.ToUpperInvariant(), out var toId))
            {
                results.Add(new ImportCurrencyRateRowResultDto(row.RowNumber, row.RawDate, row.FromCode, row.ToCode, row.Rate, false, $"Approved currency '{row.ToCode}' not found.", null));
                continue;
            }
            if (fromId == toId)
            {
                results.Add(new ImportCurrencyRateRowResultDto(row.RowNumber, row.RawDate, row.FromCode, row.ToCode, row.Rate, false, "FromCurrency and ToCurrency cannot be the same.", null));
                continue;
            }

            try
            {
                await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
                await EnsureNoDuplicateAsync(scope.Connection, scope.Transaction, row.RateDate!.Value, fromId, toId, null, ct);

                var docNo = await sequenceService.NextAsync("MI_CURRATE", "CRT", scope.Connection, scope.Transaction, ct);
                var id = Guid.NewGuid();
                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO dbo.MI_CurrencyRates
                        (Id, DocumentNumber, RateDate, FromCurrencyId, ToCurrencyId, Rate, RateSource,
                         ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
                    VALUES
                        (@Id, @DocumentNumber, @RateDate, @FromCurrencyId, @ToCurrencyId, @Rate, @RateSource,
                         0, 0, 0, SYSUTCDATETIME(), @User, 0);
                    """,
                    new
                    {
                        Id = id,
                        DocumentNumber = docNo,
                        RateDate = row.RateDate.Value,
                        FromCurrencyId = fromId,
                        ToCurrencyId = toId,
                        Rate = row.Rate!.Value,
                        RateSource = rateSource,
                        User = user
                    }, scope.Transaction, cancellationToken: ct));

                if (submitImmediately)
                {
                    var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
                    await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, $"Imported via {rateSource}", ct);
                }

                await scope.CommitAsync(ct);
                results.Add(new ImportCurrencyRateRowResultDto(row.RowNumber, row.RateDate.Value.ToString("yyyy-MM-dd"), row.FromCode, row.ToCode, row.Rate, true, submitImmediately ? "Imported & Submitted" : "Imported as Draft", docNo));
            }
            catch (Exception ex) when (ex is DomainException or InvalidOperationException)
            {
                results.Add(new ImportCurrencyRateRowResultDto(row.RowNumber, row.RawDate, row.FromCode, row.ToCode, row.Rate, false, ex.Message, null));
            }
        }

        var imported = results.Count(r => r.Success);
        return new ImportCurrencyRateResultDto(results.Count, imported, results.Count - imported, results);
    }

    private static List<ParsedImportRow> ParseImportFile(Stream stream, string fileName, bool isBi)
    {
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        if (ext == ".csv")
            return ParseCsv(stream, isBi);
        if (ext is ".xlsx" or ".xlsm")
            return ParseXlsx(stream, isBi);
        throw new ValidationException("Unsupported file format. Please upload an .xlsx or .csv file.");
    }

    private static List<ParsedImportRow> ParseCsv(Stream stream, bool isBi)
    {
        var rows = new List<ParsedImportRow>();
        using var reader = new StreamReader(stream);
        int rowNo = 0;
        while (!reader.EndOfStream)
        {
            var line = reader.ReadLine();
            rowNo++;
            if (rowNo == 1 || string.IsNullOrWhiteSpace(line)) continue;
            var cols = line.Split([',', ';']).Select(c => c.Trim().Trim('"')).ToArray();
            rows.Add(BuildParsedRow(rowNo, cols, isBi));
        }
        return rows;
    }

    private static List<ParsedImportRow> ParseXlsx(Stream stream, bool isBi)
    {
        var rows = new List<ParsedImportRow>();
        using var wb = new XLWorkbook(stream);
        var ws = wb.Worksheets.FirstOrDefault() ?? throw new ValidationException("Excel workbook has no worksheets.");
        var lastRow = ws.LastRowUsed()?.RowNumber() ?? 1;
        for (int r = 2; r <= lastRow; r++)
        {
            var c1 = ws.Cell(r, 1).GetFormattedString().Trim();
            var c2 = ws.Cell(r, 2).GetString().Trim();
            var c3 = ws.Cell(r, 3).GetString().Trim();
            var c4 = ws.Cell(r, 4).GetFormattedString().Trim();
            var c5 = ws.Cell(r, 5).GetFormattedString().Trim();
            var c6 = ws.Cell(r, 6).GetFormattedString().Trim();
            if (string.IsNullOrWhiteSpace(c1) && string.IsNullOrWhiteSpace(c2) && string.IsNullOrWhiteSpace(c3))
                continue;
            var cols = isBi ? new[] { c1, c2, c3, c4, c5, c6 } : new[] { c1, c2, c3, c4 };
            rows.Add(BuildParsedRow(r, cols, isBi));
        }
        return rows;
    }

    private static ParsedImportRow BuildParsedRow(int rowNo, string[] cols, bool isBi)
    {
        if (cols.Length < 4)
            return new(rowNo, cols.ElementAtOrDefault(0), cols.ElementAtOrDefault(1), cols.ElementAtOrDefault(2), null, null, "Insufficient columns.");

        var rawDate = cols[0];
        var fromCode = cols[1].ToUpperInvariant();
        var toCode = cols[2].ToUpperInvariant();

        if (!DateOnly.TryParse(rawDate, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) &&
            !DateOnly.TryParse(rawDate, out date))
            return new(rowNo, rawDate, fromCode, toCode, null, null, $"Invalid date '{rawDate}'. Expected YYYY-MM-DD.");

        decimal rate;
        if (isBi)
        {
            var rawMid = cols.ElementAtOrDefault(5);
            if (!string.IsNullOrWhiteSpace(rawMid) && TryParseDecimal(rawMid, out var mid) && mid > 0)
            {
                rate = mid;
            }
            else if (TryParseDecimal(cols[3], out var buy) && TryParseDecimal(cols.ElementAtOrDefault(4) ?? "", out var sell) && buy > 0 && sell > 0)
            {
                rate = Math.Round((buy + sell) / 2m, 6, MidpointRounding.AwayFromZero);
            }
            else
            {
                return new(rowNo, rawDate, fromCode, toCode, null, null, "Provide valid BuyRate & SellRate or MiddleRate.");
            }
        }
        else
        {
            if (!TryParseDecimal(cols[3], out rate) || rate <= 0)
                return new(rowNo, rawDate, fromCode, toCode, null, null, $"Invalid rate '{cols[3]}'. Must be > 0.");
        }

        return new(rowNo, rawDate, fromCode, toCode, date, rate, null);
    }

    private static bool TryParseDecimal(string raw, out decimal val) =>
        decimal.TryParse(raw.Replace(",", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out val);

    private sealed record ParsedImportRow(
        int RowNumber, string? RawDate, string? FromCode, string? ToCode,
        DateOnly? RateDate, decimal? Rate, string? ParseError);

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT r.DocumentNumber, r.RateDate, r.Rate, r.RateSource, fc.Code AS FromCode, tc.Code AS ToCode
            FROM dbo.MI_CurrencyRates r
            INNER JOIN dbo.MI_Currencies fc ON fc.Id = r.FromCurrencyId
            INNER JOIN dbo.MI_Currencies tc ON tc.Id = r.ToCurrencyId
            WHERE r.Id = @Id AND r.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly RateDate, decimal Rate, string RateSource, string FromCode, string ToCode)>(
            new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Currency Rate not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber,
            $"{row.RateDate:yyyy-MM-dd} {row.FromCode}/{row.ToCode} = {row.Rate:N4}",
            $"Source: {row.RateSource}");
    }

    private static async Task EnsureNoDuplicateAsync(IDbConnection conn, IDbTransaction tx, DateOnly rateDate, Guid fromId, Guid toId, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1)
            FROM dbo.MI_CurrencyRates
            WHERE IsDeleted = 0
              AND ApprovalStatus IN (0, 1, 2)
              AND RateDate = @RateDate
              AND FromCurrencyId = @FromCurrencyId
              AND ToCurrencyId = @ToCurrencyId
              AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """,
            new { RateDate = rateDate, FromCurrencyId = fromId, ToCurrencyId = toId, ExcludeId = excludeId },
            tx, cancellationToken: ct));

        if (dup > 0)
            throw new ConflictException($"An active Currency Rate for {rateDate:yyyy-MM-dd} with this currency pair already exists.");
    }

    private static void ValidateRequest(UpsertMiCurrencyRateRequest req)
    {
        if (req.FromCurrencyId == Guid.Empty || req.ToCurrencyId == Guid.Empty)
            throw new ValidationException("From Currency and To Currency are required.");
        if (req.FromCurrencyId == req.ToCurrencyId)
            throw new ValidationException("From Currency and To Currency must be different.");
        if (req.Rate <= 0)
            throw new ValidationException("Rate must be greater than 0.");
    }

    private static string NormalizeSource(string? source)
    {
        if (string.IsNullOrWhiteSpace(source)) return "Manual";
        var s = source.Trim();
        return s is "Manual" or "BIMiddleRate" or "Import" ? s : "Manual";
    }

    private async Task<MiCurrencyRateDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, Services.ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT r.*, fc.Code AS FromCurrencyCode, fc.Name AS FromCurrencyName, tc.Code AS ToCurrencyCode, tc.Name AS ToCurrencyName
            FROM dbo.MI_CurrencyRates r
            INNER JOIN dbo.MI_Currencies fc ON fc.Id = r.FromCurrencyId
            INNER JOIN dbo.MI_Currencies tc ON tc.Id = r.ToCurrencyId
            WHERE r.Id = @Id AND r.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<CurrencyRateRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Currency Rate not found.");
        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiCurrencyRateDto MapRow(CurrencyRateRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.RateDate, r.FromCurrencyId, r.FromCurrencyCode, r.FromCurrencyName,
        r.ToCurrencyId, r.ToCurrencyCode, r.ToCurrencyName, r.Rate, r.RateSource,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class CurrencyRateRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly RateDate { get; set; }
        public Guid FromCurrencyId { get; set; }
        public string FromCurrencyCode { get; set; } = string.Empty;
        public string FromCurrencyName { get; set; } = string.Empty;
        public Guid ToCurrencyId { get; set; }
        public string ToCurrencyCode { get; set; } = string.Empty;
        public string ToCurrencyName { get; set; } = string.Empty;
        public decimal Rate { get; set; }
        public string RateSource { get; set; } = "Manual";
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
