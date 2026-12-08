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
// 6. Market Repository (MI_Markets) — 100% Dapper
// =============================================================================
public sealed class MiMarketRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Markets";
    public const string MenuCode = "MI_MARKETS";

    public async Task<IReadOnlyList<MiLookupOptionDto>> GetApprovedLookupAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        const string sql = """
            SELECT Id, Code, Name, CountryCode AS Extra
            FROM dbo.MI_Markets
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;
            """;
        return (await conn.QueryAsync<MiLookupOptionDto>(new CommandDefinition(sql, cancellationToken: ct))).ToList();
    }

    public async Task<MiListResultDto<MiMarketDto>> GetListAsync(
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
            where += " AND (Code LIKE @Search OR Name LIKE @Search OR CountryCode LIKE @Search OR DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Markets WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT * FROM dbo.MI_Markets
            WHERE {where}
            ORDER BY Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<MarketRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiMarketDto>(
            new PagedResponse<MiMarketDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiMarketDto> CreateAsync(UpsertMiMarketRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Market Code and Name are required.");

        var code = req.Code.Trim().ToUpperInvariant();
        var country = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_Markets WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code;",
            new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Market Code '{code}' already exists.");

        var docNo = await sequenceService.NextAsync("MI_MARKET", "MKT", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Markets
                (Id, DocumentNumber, Code, Name, CountryCode, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @CountryCode, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """,
            new { Id = id, DocumentNumber = docNo, Code = code, Name = req.Name.Trim(), CountryCode = country, User = user },
            scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
        {
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction,
                new MiApprovalTarget(TableName, MenuCode, id, docNo, $"{code} — {req.Name.Trim()}", $"Country: {country}"),
                null, ct);
        }

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMarketDto> UpdateAsync(Guid id, UpsertMiMarketRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Market Code and Name are required.");

        var code = req.Code.Trim().ToUpperInvariant();
        var country = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Markets WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Market not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' markets can be edited. Current status: {(ApprovalStatus)status}.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_Markets WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND Id <> @Id;",
            new { Code = code, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Market Code '{code}' already exists.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Markets
            SET Code = @Code, Name = @Name, CountryCode = @CountryCode, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """,
            new { Id = id, Code = code, Name = req.Name.Trim(), CountryCode = country, User = currentUser.Username ?? "system" },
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
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Markets WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Market not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' markets can be deleted.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Markets SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiMarketDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMarketDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMarketDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMarketDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, string CountryCode)>(
            new CommandDefinition("SELECT DocumentNumber, Code, Name, CountryCode FROM dbo.MI_Markets WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Market not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", $"Country: {row.CountryCode}");
    }

    private async Task<MiMarketDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, Services.ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<MarketRow>(
            new CommandDefinition("SELECT * FROM dbo.MI_Markets WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Market not found.");
        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiMarketDto MapRow(MarketRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.CountryCode,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class MarketRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CountryCode { get; set; } = "ID";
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
// 7. Market Holiday & Working Day Generator (MI_MarketHolidays + MI_WorkingDayCalendars)
// =============================================================================
public sealed class MiMarketHolidayRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_MarketHolidays";
    public const string MenuCode = "MI_MARKET_HOLIDAYS";

    public async Task<MiListResultDto<MiMarketHolidayDto>> GetListAsync(
        ApprovalStatus? status,
        Guid? marketId,
        DateOnly? fromDate,
        DateOnly? toDate,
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
        if (marketId.HasValue)
        {
            where += " AND h.MarketId = @MarketId";
            param.Add("MarketId", marketId.Value);
        }
        if (fromDate.HasValue)
        {
            where += " AND h.HolidayDate >= @FromDate";
            param.Add("FromDate", fromDate.Value);
        }
        if (toDate.HasValue)
        {
            where += " AND h.HolidayDate <= @ToDate";
            param.Add("ToDate", toDate.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (h.Description LIKE @Search OR h.DocumentNumber LIKE @Search OR m.Code LIKE @Search OR m.Name LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var totalSql = $"""
            SELECT COUNT(1)
            FROM dbo.MI_MarketHolidays h
            INNER JOIN dbo.MI_Markets m ON m.Id = h.MarketId
            WHERE {where};
            """;
        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition(totalSql, param, cancellationToken: ct));

        var sql = $"""
            SELECT h.*, m.Code AS MarketCode, m.Name AS MarketName
            FROM dbo.MI_MarketHolidays h
            INNER JOIN dbo.MI_Markets m ON m.Id = h.MarketId
            WHERE {where}
            ORDER BY h.HolidayDate DESC, m.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<MarketHolidayRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiMarketHolidayDto>(
            new PagedResponse<MiMarketHolidayDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiMarketHolidayDto> CreateAsync(UpsertMiMarketHolidayRequest req, CancellationToken ct = default)
    {
        if (req.MarketId == Guid.Empty || string.IsNullOrWhiteSpace(req.Description))
            throw new ValidationException("Market and Holiday Description are required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_MarketHolidays WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND HolidayDate = @Date AND MarketId = @MarketId;",
            new { Date = req.HolidayDate, req.MarketId }, scope.Transaction, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"A holiday already exists for {req.HolidayDate:yyyy-MM-dd} in the selected Market.");

        var docNo = await sequenceService.NextAsync("MI_MKTHOL", "MHL", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_MarketHolidays
                (Id, DocumentNumber, HolidayDate, MarketId, Description, IsTradingHoliday, IsSettlementHoliday,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @HolidayDate, @MarketId, @Description, @IsTradingHoliday, @IsSettlementHoliday,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """,
            new
            {
                Id = id,
                DocumentNumber = docNo,
                req.HolidayDate,
                req.MarketId,
                Description = req.Description.Trim(),
                req.IsTradingHoliday,
                req.IsSettlementHoliday,
                User = currentUser.Username ?? "system"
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

    public async Task<MiMarketHolidayDto> UpdateAsync(Guid id, UpsertMiMarketHolidayRequest req, CancellationToken ct = default)
    {
        if (req.MarketId == Guid.Empty || string.IsNullOrWhiteSpace(req.Description))
            throw new ValidationException("Market and Holiday Description are required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_MarketHolidays WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Market Holiday not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' holidays can be edited. Current status: {(ApprovalStatus)status}.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM dbo.MI_MarketHolidays WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND HolidayDate = @Date AND MarketId = @MarketId AND Id <> @Id;",
            new { Date = req.HolidayDate, req.MarketId, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"A holiday already exists for {req.HolidayDate:yyyy-MM-dd} in the selected Market.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_MarketHolidays
            SET HolidayDate = @HolidayDate, MarketId = @MarketId, Description = @Description,
                IsTradingHoliday = @IsTradingHoliday, IsSettlementHoliday = @IsSettlementHoliday,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """,
            new
            {
                Id = id,
                req.HolidayDate,
                req.MarketId,
                Description = req.Description.Trim(),
                req.IsTradingHoliday,
                req.IsSettlementHoliday,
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
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_MarketHolidays WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Market Holiday not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' holidays can be deleted.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_MarketHolidays SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    /// <summary>
    /// Modernized Generate Working Days (replaces legacy ZDT_WorkingDays generator).
    /// Computes IsHoliday, IsWeekend, DT1..DT3 (T+1..T+3), and DTM1..DTM3 (T-1..T-3) for every calendar date in range.
    /// </summary>
    public async Task<GenerateWorkingDaysResultDto> GenerateWorkingDaysAsync(GenerateWorkingDaysRequest req, CancellationToken ct = default)
    {
        if (req.MarketId == Guid.Empty)
            throw new ValidationException("Market is required.");
        if (req.ToDate < req.FromDate)
            throw new ValidationException("To Date must be greater than or equal to From Date.");
        if (req.ToDate.DayNumber - req.FromDate.DayNumber > 1830)
            throw new ValidationException("Date range cannot exceed 5 years per generation batch.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);

        var marketCode = await scope.Connection.ExecuteScalarAsync<string?>(
            new CommandDefinition("SELECT Code FROM dbo.MI_Markets WHERE Id = @Id AND IsDeleted = 0;", new { Id = req.MarketId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Selected Market not found.");

        // Buffer +/- 30 days so T+3 and T-3 near boundaries accurately skip holidays
        var bufferFrom = req.FromDate.AddDays(-30);
        var bufferTo = req.ToDate.AddDays(30);

        var holidaySet = (await scope.Connection.QueryAsync<DateOnly>(new CommandDefinition("""
            SELECT HolidayDate
            FROM dbo.MI_MarketHolidays
            WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND MarketId = @MarketId
              AND HolidayDate BETWEEN @BufferFrom AND @BufferTo;
            """,
            new { req.MarketId, BufferFrom = bufferFrom, BufferTo = bufferTo },
            scope.Transaction, cancellationToken: ct))).ToHashSet();

        bool IsNonWorking(DateOnly d) =>
            d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || holidaySet.Contains(d);

        DateOnly ShiftBusinessDay(DateOnly start, int offset)
        {
            var step = offset >= 0 ? 1 : -1;
            var remaining = Math.Abs(offset);
            var cursor = start;
            while (remaining > 0)
            {
                cursor = cursor.AddDays(step);
                if (!IsNonWorking(cursor)) remaining--;
            }
            return cursor;
        }

        // Delete existing generated rows in the target range for idempotency
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            DELETE FROM dbo.MI_WorkingDayCalendars
            WHERE MarketId = @MarketId AND CalendarDate BETWEEN @FromDate AND @ToDate;
            """,
            new { req.MarketId, req.FromDate, req.ToDate },
            scope.Transaction, cancellationToken: ct));

        var user = currentUser.Username ?? "system";
        var batch = new List<object>();
        int holidayCount = 0;
        int weekendCount = 0;

        for (var d = req.FromDate; d <= req.ToDate; d = d.AddDays(1))
        {
            var isWeekend = d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            var isHoliday = holidaySet.Contains(d);
            if (isWeekend) weekendCount++;
            if (isHoliday) holidayCount++;

            batch.Add(new
            {
                CalendarDate = d,
                req.MarketId,
                IsHoliday = isHoliday,
                IsWeekend = isWeekend,
                DT1 = ShiftBusinessDay(d, 1),
                DT2 = ShiftBusinessDay(d, 2),
                DT3 = ShiftBusinessDay(d, 3),
                DTM1 = ShiftBusinessDay(d, -1),
                DTM2 = ShiftBusinessDay(d, -2),
                DTM3 = ShiftBusinessDay(d, -3),
                GeneratedBy = user
            });
        }

        const string insertSql = """
            INSERT INTO dbo.MI_WorkingDayCalendars
                (CalendarDate, MarketId, IsHoliday, IsWeekend, DT1, DT2, DT3, DTM1, DTM2, DTM3, GeneratedAt, GeneratedBy)
            VALUES
                (@CalendarDate, @MarketId, @IsHoliday, @IsWeekend, @DT1, @DT2, @DT3, @DTM1, @DTM2, @DTM3, SYSUTCDATETIME(), @GeneratedBy);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(insertSql, batch, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);

        return new GenerateWorkingDaysResultDto(req.MarketId, marketCode, req.FromDate, req.ToDate, batch.Count, holidayCount, weekendCount);
    }

    public async Task<IReadOnlyList<WorkingDayCalendarDto>> GetWorkingDaysAsync(
        Guid marketId,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        const string sql = """
            SELECT w.CalendarDate, w.MarketId, m.Code AS MarketCode, w.IsHoliday, w.IsWeekend,
                   w.DT1, w.DT2, w.DT3, w.DTM1, w.DTM2, w.DTM3
            FROM dbo.MI_WorkingDayCalendars w
            INNER JOIN dbo.MI_Markets m ON m.Id = w.MarketId
            WHERE w.MarketId = @MarketId AND w.CalendarDate BETWEEN @FromDate AND @ToDate
            ORDER BY w.CalendarDate ASC;
            """;

        return (await conn.QueryAsync<WorkingDayCalendarDto>(
            new CommandDefinition(sql, new { MarketId = marketId, FromDate = fromDate, ToDate = toDate }, cancellationToken: ct))).ToList();
    }

    /// <summary>
    /// Dynamic T+N / T-N business day calculator usable by future Trading, Settlement, and NAV modules.
    /// </summary>
    public async Task<AddBusinessDaysResultDto> AddBusinessDaysAsync(DateOnly startDate, int offsetDays, Guid? marketId, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var resolvedMarketId = marketId ?? await conn.ExecuteScalarAsync<Guid?>(
            new CommandDefinition("SELECT TOP 1 Id FROM dbo.MI_Markets WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND Code = 'IDX';", cancellationToken: ct));

        var span = Math.Abs(offsetDays) * 3 + 30;
        var minDate = startDate.AddDays(-span);
        var maxDate = startDate.AddDays(span);

        var holidaySet = resolvedMarketId.HasValue
            ? (await conn.QueryAsync<DateOnly>(new CommandDefinition("""
                SELECT HolidayDate FROM dbo.MI_MarketHolidays
                WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND MarketId = @MarketId
                  AND HolidayDate BETWEEN @MinDate AND @MaxDate;
                """, new { MarketId = resolvedMarketId.Value, MinDate = minDate, MaxDate = maxDate }, cancellationToken: ct))).ToHashSet()
            : new HashSet<DateOnly>();

        var cursor = startDate;
        if (offsetDays != 0)
        {
            var step = offsetDays > 0 ? 1 : -1;
            var remaining = Math.Abs(offsetDays);
            while (remaining > 0)
            {
                cursor = cursor.AddDays(step);
                if (cursor.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidaySet.Contains(cursor))
                    remaining--;
            }
        }

        return new AddBusinessDaysResultDto(startDate, offsetDays, resolvedMarketId, cursor);
    }

    public async Task<MiMarketHolidayDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMarketHolidayDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMarketHolidayDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiMarketHolidayDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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
        const string sql = """
            SELECT h.DocumentNumber, h.HolidayDate, h.Description, m.Code AS MarketCode
            FROM dbo.MI_MarketHolidays h
            INNER JOIN dbo.MI_Markets m ON m.Id = h.MarketId
            WHERE h.Id = @Id AND h.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly HolidayDate, string Description, string MarketCode)>(
            new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Market Holiday not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.HolidayDate:yyyy-MM-dd} ({row.MarketCode})", row.Description);
    }

    private async Task<MiMarketHolidayDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, Services.ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT h.*, m.Code AS MarketCode, m.Name AS MarketName
            FROM dbo.MI_MarketHolidays h
            INNER JOIN dbo.MI_Markets m ON m.Id = h.MarketId
            WHERE h.Id = @Id AND h.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<MarketHolidayRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Market Holiday not found.");
        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiMarketHolidayDto MapRow(MarketHolidayRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.HolidayDate, r.MarketId, r.MarketCode, r.MarketName, r.Description,
        r.IsTradingHoliday, r.IsSettlementHoliday,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class MarketHolidayRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly HolidayDate { get; set; }
        public Guid MarketId { get; set; }
        public string MarketCode { get; set; } = string.Empty;
        public string MarketName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsTradingHoliday { get; set; }
        public bool IsSettlementHoliday { get; set; }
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
// 8. S-INVEST & OJK Fee Setup Repository (MI_SinvestFeeSetups) — 100% Dapper
// =============================================================================
public sealed class MiSinvestSetupRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_SinvestFeeSetups";
    public const string MenuCode = "MI_SINVEST_SETUPS";

    public async Task<MiListResultDto<MiSinvestSetupDto>> GetListAsync(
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
            where += " AND (DocumentNumber LIKE @Search OR FundLabel LIKE @Search OR StatusRemarks LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_SinvestFeeSetups WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT * FROM dbo.MI_SinvestFeeSetups
            WHERE {where}
            ORDER BY EffectiveFrom DESC, FundId ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<SinvestRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiSinvestSetupDto>(
            new PagedResponse<MiSinvestSetupDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiSinvestSetupDto> CreateAsync(UpsertMiSinvestSetupRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureNoDuplicateAsync(scope.Connection, scope.Transaction, req.EffectiveFrom, req.FundId, null, ct);

        var docNo = await sequenceService.NextAsync("MI_SINVEST", "SIN", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var fundLabel = req.FundId.HasValue
            ? (string.IsNullOrWhiteSpace(req.FundLabel) ? $"Fund Override ({req.FundId.Value:N})" : req.FundLabel.Trim())
            : (string.IsNullOrWhiteSpace(req.FundLabel) ? "Global Default (All Funds)" : req.FundLabel.Trim());

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_SinvestFeeSetups
                (Id, DocumentNumber, EffectiveFrom, FundId, FundLabel,
                 SinvestMoneyMarketFeePercent, SinvestBondFeePercent, SinvestEquityFeePercent, SInvestFeeDays, OJKFeePercent,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @EffectiveFrom, @FundId, @FundLabel,
                 @SinvestMoneyMarketFeePercent, @SinvestBondFeePercent, @SinvestEquityFeePercent, @SInvestFeeDays, @OJKFeePercent,
                 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """,
            new
            {
                Id = id,
                DocumentNumber = docNo,
                req.EffectiveFrom,
                req.FundId,
                FundLabel = fundLabel,
                req.SinvestMoneyMarketFeePercent,
                req.SinvestBondFeePercent,
                req.SinvestEquityFeePercent,
                req.SInvestFeeDays,
                req.OJKFeePercent,
                User = currentUser.Username ?? "system"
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

    public async Task<MiSinvestSetupDto> UpdateAsync(Guid id, UpsertMiSinvestSetupRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_SinvestFeeSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("S-INVEST Fee Setup not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' setups can be edited. Current status: {(ApprovalStatus)status}.");

        await EnsureNoDuplicateAsync(scope.Connection, scope.Transaction, req.EffectiveFrom, req.FundId, id, ct);
        var fundLabel = req.FundId.HasValue
            ? (string.IsNullOrWhiteSpace(req.FundLabel) ? $"Fund Override ({req.FundId.Value:N})" : req.FundLabel.Trim())
            : (string.IsNullOrWhiteSpace(req.FundLabel) ? "Global Default (All Funds)" : req.FundLabel.Trim());

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_SinvestFeeSetups
            SET EffectiveFrom = @EffectiveFrom, FundId = @FundId, FundLabel = @FundLabel,
                SinvestMoneyMarketFeePercent = @SinvestMoneyMarketFeePercent,
                SinvestBondFeePercent = @SinvestBondFeePercent,
                SinvestEquityFeePercent = @SinvestEquityFeePercent,
                SInvestFeeDays = @SInvestFeeDays,
                OJKFeePercent = @OJKFeePercent,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """,
            new
            {
                Id = id,
                req.EffectiveFrom,
                req.FundId,
                FundLabel = fundLabel,
                req.SinvestMoneyMarketFeePercent,
                req.SinvestBondFeePercent,
                req.SinvestEquityFeePercent,
                req.SInvestFeeDays,
                req.OJKFeePercent,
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
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_SinvestFeeSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("S-INVEST Fee Setup not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' setups can be deleted.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_SinvestFeeSetups SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiSinvestSetupDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiSinvestSetupDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiSinvestSetupDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiSinvestSetupDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly EffectiveFrom, string? FundLabel, decimal OJKFeePercent)>(
            new CommandDefinition("SELECT DocumentNumber, EffectiveFrom, FundLabel, OJKFeePercent FROM dbo.MI_SinvestFeeSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("S-INVEST Fee Setup not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber,
            $"Effective {row.EffectiveFrom:yyyy-MM-dd} — {row.FundLabel ?? "Global Default"}",
            $"OJK Levy: {row.OJKFeePercent:0.0000}%");
    }

    private static async Task EnsureNoDuplicateAsync(IDbConnection conn, IDbTransaction tx, DateOnly effectiveFrom, Guid? fundId, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.MI_SinvestFeeSetups
            WHERE IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2)
              AND EffectiveFrom = @EffectiveFrom
              AND ((@FundId IS NULL AND FundId IS NULL) OR FundId = @FundId)
              AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """,
            new { EffectiveFrom = effectiveFrom, FundId = fundId, ExcludeId = excludeId },
            tx, cancellationToken: ct));

        if (dup > 0)
            throw new ConflictException($"An active S-INVEST Fee Setup for Effective Date {effectiveFrom:yyyy-MM-dd} and scope already exists.");
    }

    private static void ValidateRequest(UpsertMiSinvestSetupRequest req)
    {
        if (req.SInvestFeeDays < 1)
            throw new ValidationException("S-INVEST Fee Days must be at least 1 (typically 365 or 366).");
        if (req.SinvestMoneyMarketFeePercent < 0 || req.SinvestBondFeePercent < 0 || req.SinvestEquityFeePercent < 0 || req.OJKFeePercent < 0)
            throw new ValidationException("Fee percentages cannot be negative.");
        if (req.SinvestMoneyMarketFeePercent > 100 || req.SinvestBondFeePercent > 100 || req.SinvestEquityFeePercent > 100 || req.OJKFeePercent > 100)
            throw new ValidationException("Fee percentages cannot exceed 100%.");
    }

    private async Task<MiSinvestSetupDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, Services.ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<SinvestRow>(
            new CommandDefinition("SELECT * FROM dbo.MI_SinvestFeeSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("S-INVEST Fee Setup not found.");
        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiSinvestSetupDto MapRow(SinvestRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.EffectiveFrom, r.FundId, r.FundLabel,
        r.SinvestMoneyMarketFeePercent, r.SinvestBondFeePercent, r.SinvestEquityFeePercent,
        r.SInvestFeeDays, r.OJKFeePercent,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class SinvestRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly EffectiveFrom { get; set; }
        public Guid? FundId { get; set; }
        public string? FundLabel { get; set; }
        public decimal SinvestMoneyMarketFeePercent { get; set; }
        public decimal SinvestBondFeePercent { get; set; }
        public decimal SinvestEquityFeePercent { get; set; }
        public int SInvestFeeDays { get; set; }
        public decimal OJKFeePercent { get; set; }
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
