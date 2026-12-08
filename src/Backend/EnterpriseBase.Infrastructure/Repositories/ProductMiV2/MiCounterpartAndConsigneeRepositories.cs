using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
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
// 6. Counterpart Repository (MI_Counterparts + MI_CounterpartFeeSetups)
// =============================================================================
public sealed partial class MiCounterpartRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Counterparts";
    public const string MenuCode = "MI_COUNTERPARTS";

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();

    public async Task<MiListResultDto<MiCounterpartDto>> GetListAsync(
        ApprovalStatus? status,
        string? counterpartType,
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
        if (!string.IsNullOrWhiteSpace(counterpartType))
        {
            where += " AND c.CounterpartType = @CounterpartType";
            param.Add("CounterpartType", counterpartType.Trim());
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (c.Code LIKE @Search OR c.Name LIKE @Search OR c.DocumentNumber LIKE @Search OR c.BloombergCode LIKE @Search OR c.SinvestCode LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Counterparts c WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT
                c.*,
                m.Code AS MarketCode,
                cur.Code AS CurrencyCode
            FROM dbo.MI_Counterparts c
            LEFT JOIN dbo.MI_Markets m ON m.Id = c.MarketId
            LEFT JOIN dbo.MI_Currencies cur ON cur.Id = c.CurrencyId
            WHERE {where}
            ORDER BY c.Code ASC, c.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<CounterpartRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var ids = rows.Select(r => r.Id).ToArray();
        var feesByCounterpart = new Dictionary<Guid, List<MiCounterpartFeeSetupDto>>();

        if (ids.Length > 0)
        {
            var feeRows = await conn.QueryAsync<FeeRow>(new CommandDefinition("""
                SELECT Id, CounterpartId, EffectiveDate, FeeType, RangeFrom, RangeTo,
                       PortionPercent, PortionAmount, Remarks, CreatedAt, CreatedBy, UpdatedAt, UpdatedBy
                FROM dbo.MI_CounterpartFeeSetups
                WHERE CounterpartId IN @Ids AND IsDeleted = 0
                ORDER BY EffectiveDate DESC, RangeFrom ASC;
                """, new { Ids = ids }, cancellationToken: ct));

            foreach (var f in feeRows)
            {
                if (!feesByCounterpart.TryGetValue(f.CounterpartId, out var list))
                {
                    list = [];
                    feesByCounterpart[f.CounterpartId] = list;
                }
                list.Add(MapFee(f));
            }
        }

        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r =>
        {
            var fees = feesByCounterpart.GetValueOrDefault(r.Id) ?? [];
            return MapRow(r, fees, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value));
        }).ToList();

        return new MiListResultDto<MiCounterpartDto>(
            new PagedResponse<MiCounterpartDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiCounterpartDto> CreateAsync(UpsertMiCounterpartRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var feeStampDuty = ResolveStampDuty(req.LimitTrxForStampDuty, req.FeeStampDuty);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_COUNTERPART", "CTP", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_Counterparts
                (Id, DocumentNumber, Code, Name, BloombergCode, SinvestCode, CounterpartType,
                 MarketId, CountryCode, CurrencyId, SafekeepingAccountNo, PlaceOfSettlement,
                 AlternateCode, AlternateName, IsBank, LimitTrxForStampDuty, FeeStampDuty,
                 RoundingMode, DecimalPlaces, ContactPerson, Email, Phone, Fax, Address, Description,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @BloombergCode, @SinvestCode, @CounterpartType,
                 @MarketId, @CountryCode, @CurrencyId, @SafekeepingAccountNo, @PlaceOfSettlement,
                 @AlternateCode, @AlternateName, @IsBank, @LimitTrxForStampDuty, @FeeStampDuty,
                 @RoundingMode, @DecimalPlaces, @ContactPerson, @Email, @Phone, @Fax, @Address, @Description,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            Code = code,
            Name = req.Name.Trim(),
            BloombergCode = TrimOrNull(req.BloombergCode),
            SinvestCode = TrimOrNull(req.SinvestCode),
            CounterpartType = string.IsNullOrWhiteSpace(req.CounterpartType) ? "Broker" : req.CounterpartType.Trim(),
            req.MarketId,
            CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant(),
            req.CurrencyId,
            SafekeepingAccountNo = TrimOrNull(req.SafekeepingAccountNo),
            PlaceOfSettlement = TrimOrNull(req.PlaceOfSettlement),
            AlternateCode = TrimOrNull(req.AlternateCode),
            AlternateName = TrimOrNull(req.AlternateName),
            req.IsBank,
            req.LimitTrxForStampDuty,
            FeeStampDuty = feeStampDuty,
            RoundingMode = string.IsNullOrWhiteSpace(req.RoundingMode) ? "Normal" : req.RoundingMode.Trim(),
            req.DecimalPlaces,
            ContactPerson = TrimOrNull(req.ContactPerson),
            Email = TrimOrNull(req.Email),
            Phone = TrimOrNull(req.Phone),
            Fax = TrimOrNull(req.Fax),
            Address = TrimOrNull(req.Address),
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

    public async Task<MiCounterpartDto> UpdateAsync(Guid id, UpsertMiCounterpartRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var feeStampDuty = ResolveStampDuty(req.LimitTrxForStampDuty, req.FeeStampDuty);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<(int ApprovalStatus, string DocumentNumber)>(
            new CommandDefinition("SELECT ApprovalStatus, DocumentNumber FROM dbo.MI_Counterparts WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (string.IsNullOrEmpty(existing.DocumentNumber))
            throw new NotFoundException("Counterpart record not found.");
        if (existing.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)existing.ApprovalStatus}.");

        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        const string sql = """
            UPDATE dbo.MI_Counterparts
            SET Code = @Code, Name = @Name, BloombergCode = @BloombergCode, SinvestCode = @SinvestCode,
                CounterpartType = @CounterpartType, MarketId = @MarketId, CountryCode = @CountryCode,
                CurrencyId = @CurrencyId, SafekeepingAccountNo = @SafekeepingAccountNo,
                PlaceOfSettlement = @PlaceOfSettlement, AlternateCode = @AlternateCode, AlternateName = @AlternateName,
                IsBank = @IsBank, LimitTrxForStampDuty = @LimitTrxForStampDuty, FeeStampDuty = @FeeStampDuty,
                RoundingMode = @RoundingMode, DecimalPlaces = @DecimalPlaces, ContactPerson = @ContactPerson,
                Email = @Email, Phone = @Phone, Fax = @Fax, Address = @Address, Description = @Description,
                UpdatedAt = @Now, UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            Code = code,
            Name = req.Name.Trim(),
            BloombergCode = TrimOrNull(req.BloombergCode),
            SinvestCode = TrimOrNull(req.SinvestCode),
            CounterpartType = string.IsNullOrWhiteSpace(req.CounterpartType) ? "Broker" : req.CounterpartType.Trim(),
            req.MarketId,
            CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant(),
            req.CurrencyId,
            SafekeepingAccountNo = TrimOrNull(req.SafekeepingAccountNo),
            PlaceOfSettlement = TrimOrNull(req.PlaceOfSettlement),
            AlternateCode = TrimOrNull(req.AlternateCode),
            AlternateName = TrimOrNull(req.AlternateName),
            req.IsBank,
            req.LimitTrxForStampDuty,
            FeeStampDuty = feeStampDuty,
            RoundingMode = string.IsNullOrWhiteSpace(req.RoundingMode) ? "Normal" : req.RoundingMode.Trim(),
            req.DecimalPlaces,
            ContactPerson = TrimOrNull(req.ContactPerson),
            Email = TrimOrNull(req.Email),
            Phone = TrimOrNull(req.Phone),
            Fax = TrimOrNull(req.Fax),
            Address = TrimOrNull(req.Address),
            Description = TrimOrNull(req.Description),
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
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Counterparts WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Counterpart record not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' records can be deleted. Use Void for Approved records.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Counterparts SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    // --- Child Counterpart Fee Setups CRUD ---
    public async Task<IReadOnlyList<MiCounterpartFeeSetupDto>> GetFeesAsync(Guid counterpartId, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<FeeRow>(new CommandDefinition("""
            SELECT Id, CounterpartId, EffectiveDate, FeeType, RangeFrom, RangeTo,
                   PortionPercent, PortionAmount, Remarks, CreatedAt, CreatedBy, UpdatedAt, UpdatedBy
            FROM dbo.MI_CounterpartFeeSetups
            WHERE CounterpartId = @CounterpartId AND IsDeleted = 0
            ORDER BY EffectiveDate DESC, RangeFrom ASC;
            """, new { CounterpartId = counterpartId }, cancellationToken: ct));
        return rows.Select(MapFee).ToList();
    }

    public async Task<MiCounterpartFeeSetupDto> CreateFeeAsync(Guid counterpartId, UpsertMiCounterpartFeeSetupRequest req, CancellationToken ct = default)
    {
        ValidateFeeRequest(req);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var exists = await scope.Connection.ExecuteScalarAsync<int>(
            new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Counterparts WHERE Id = @Id AND IsDeleted = 0;", new { Id = counterpartId }, scope.Transaction, cancellationToken: ct));
        if (exists == 0)
            throw new NotFoundException("Counterpart record not found.");

        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";
        var isTiering = req.FeeType.Equals("Tiering", StringComparison.OrdinalIgnoreCase);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_CounterpartFeeSetups
                (Id, CounterpartId, EffectiveDate, FeeType, RangeFrom, RangeTo, PortionPercent, PortionAmount, Remarks, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @CounterpartId, @EffectiveDate, @FeeType, @RangeFrom, @RangeTo, @PortionPercent, @PortionAmount, @Remarks, @Now, @User, 0);
            """,
            new
            {
                Id = id,
                CounterpartId = counterpartId,
                req.EffectiveDate,
                FeeType = isTiering ? "Tiering" : (req.FeeType.Equals("APERD", StringComparison.OrdinalIgnoreCase) ? "APERD" : "Flat"),
                RangeFrom = isTiering ? req.RangeFrom : 0m,
                RangeTo = isTiering ? req.RangeTo : null,
                req.PortionPercent,
                req.PortionAmount,
                Remarks = TrimOrNull(req.Remarks),
                Now = now,
                User = user
            }, scope.Transaction, cancellationToken: ct));

        var row = await scope.Connection.QueryFirstAsync<FeeRow>(
            new CommandDefinition("SELECT * FROM dbo.MI_CounterpartFeeSetups WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return MapFee(row);
    }

    public async Task<bool> DeleteFeeAsync(Guid counterpartId, Guid feeId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var affected = await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_CounterpartFeeSetups
            SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User
            WHERE Id = @FeeId AND CounterpartId = @CounterpartId AND IsDeleted = 0;
            """, new { FeeId = feeId, CounterpartId = counterpartId, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (affected == 0)
            throw new NotFoundException("Counterpart Fee Setup row not found.");
        await scope.CommitAsync(ct);
        return true;
    }

    // --- Workflow Actions ---
    public async Task<MiCounterpartDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCounterpartDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCounterpartDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCounterpartDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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

    public static decimal ResolveStampDuty(decimal limitTrxForStampDuty, decimal feeStampDuty)
        => limitTrxForStampDuty >= 10_000_000m && feeStampDuty == 0m ? 10_000m : feeStampDuty;

    private static void ValidateRequest(UpsertMiCounterpartRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || req.Code.Trim().Length > 50)
            throw new ValidationException("Counterpart Code is required (max 50 characters).");
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Trim().Length > 200)
            throw new ValidationException("Counterpart Name is required (max 200 characters).");
        if (req.LimitTrxForStampDuty < 0 || req.FeeStampDuty < 0)
            throw new ValidationException("Stamp Duty limit and fee cannot be negative.");
        if (!string.IsNullOrWhiteSpace(req.Email) && !EmailRegex().IsMatch(req.Email.Trim()))
            throw new ValidationException("Invalid Counterpart email format.");
    }

    private static void ValidateFeeRequest(UpsertMiCounterpartFeeSetupRequest req)
    {
        if (req.RangeFrom < 0)
            throw new ValidationException("Range From cannot be negative.");
        if (req.RangeTo.HasValue && req.RangeTo.Value <= req.RangeFrom)
            throw new ValidationException("Range To must be greater than Range From.");
        if (req.PortionPercent < 0 || req.PortionPercent > 100)
            throw new ValidationException("Portion Percent must be between 0 and 100.");
        if (req.PortionAmount < 0)
            throw new ValidationException("Portion Amount cannot be negative.");
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.MI_Counterparts
            WHERE Code = @Code AND IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2)
              AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """, new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Counterpart Code '{code}' already exists in Draft, Pending, or Approved records.");
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, string CounterpartType, string? BloombergCode)>(
            new CommandDefinition("SELECT DocumentNumber, Code, Name, CounterpartType, BloombergCode FROM dbo.MI_Counterparts WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Counterpart record not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", $"{row.CounterpartType} • BBG: {row.BloombergCode ?? "-"}");
    }

    private async Task<MiCounterpartDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT c.*, m.Code AS MarketCode, cur.Code AS CurrencyCode
            FROM dbo.MI_Counterparts c
            LEFT JOIN dbo.MI_Markets m ON m.Id = c.MarketId
            LEFT JOIN dbo.MI_Currencies cur ON cur.Id = c.CurrencyId
            WHERE c.Id = @Id AND c.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<CounterpartRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Counterpart record not found.");

        var fees = (await conn.QueryAsync<FeeRow>(new CommandDefinition("""
            SELECT * FROM dbo.MI_CounterpartFeeSetups
            WHERE CounterpartId = @Id AND IsDeleted = 0
            ORDER BY EffectiveDate DESC, RangeFrom ASC;
            """, new { Id = id }, tx, cancellationToken: ct))).Select(MapFee).ToList();

        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, fees, canApprove);
    }

    private static MiCounterpartFeeSetupDto MapFee(FeeRow f) => new(
        f.Id, f.CounterpartId, f.EffectiveDate, f.FeeType, f.RangeFrom, f.RangeTo,
        f.PortionPercent, f.PortionAmount, f.Remarks, f.CreatedAt, f.CreatedBy, f.UpdatedAt, f.UpdatedBy);

    private static MiCounterpartDto MapRow(CounterpartRow r, List<MiCounterpartFeeSetupDto> fees, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.BloombergCode, r.SinvestCode, r.CounterpartType,
        r.MarketId, r.MarketCode, r.CountryCode, r.CurrencyId, r.CurrencyCode,
        r.SafekeepingAccountNo, r.PlaceOfSettlement, r.AlternateCode, r.AlternateName, r.IsBank,
        r.LimitTrxForStampDuty, r.FeeStampDuty, r.RoundingMode, r.DecimalPlaces,
        r.ContactPerson, r.Email, r.Phone, r.Fax, r.Address, r.Description,
        fees.Count, fees,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static string? TrimOrNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private sealed class CounterpartRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? BloombergCode { get; set; }
        public string? SinvestCode { get; set; }
        public string CounterpartType { get; set; } = "Broker";
        public Guid? MarketId { get; set; }
        public string? MarketCode { get; set; }
        public string CountryCode { get; set; } = "ID";
        public Guid? CurrencyId { get; set; }
        public string? CurrencyCode { get; set; }
        public string? SafekeepingAccountNo { get; set; }
        public string? PlaceOfSettlement { get; set; }
        public string? AlternateCode { get; set; }
        public string? AlternateName { get; set; }
        public bool IsBank { get; set; }
        public decimal LimitTrxForStampDuty { get; set; }
        public decimal FeeStampDuty { get; set; }
        public string RoundingMode { get; set; } = "Normal";
        public byte DecimalPlaces { get; set; }
        public string? ContactPerson { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Fax { get; set; }
        public string? Address { get; set; }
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

    private sealed class FeeRow
    {
        public Guid Id { get; set; }
        public Guid CounterpartId { get; set; }
        public DateOnly EffectiveDate { get; set; }
        public string FeeType { get; set; } = "Flat";
        public decimal RangeFrom { get; set; }
        public decimal? RangeTo { get; set; }
        public decimal PortionPercent { get; set; }
        public decimal PortionAmount { get; set; }
        public string? Remarks { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public string? UpdatedBy { get; set; }
    }
}

// =============================================================================
// 7. Counterpart Commission Repository (MI_CounterpartCommissions)
// =============================================================================
public sealed class MiCounterpartCommissionRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_CounterpartCommissions";
    public const string MenuCode = "MI_COUNTERPART_COMMISSIONS";

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// Reverse Broker Fee breakdown matching ProductMI CounterpartCommissionReps.GetCommissionCalculationAsync:
    /// - IDR: Levy = 0.043%, Commission = (BrokerFee - Levy) / (1 + VATRate/100), VAT = Commission * VATRate/100, WHT = Commission * 0.02
    /// - Non-IDR: Commission = BrokerFee, Levy = KPEI = VAT = WHT = 0
    /// </summary>
    public static CalculateCommissionBreakdownResultDto CalculateBreakdown(CalculateCommissionBreakdownRequest req)
    {
        if (req.BrokerFeePercent < 0)
            throw new ValidationException("Broker Fee Percent cannot be negative.");
        if (req.VatRatePercent < 0 || req.LevyPercent < 0 || req.WhtRateOnCommissionPercent < 0)
            throw new ValidationException("VAT, Levy, and WHT rates cannot be negative.");

        var currency = string.IsNullOrWhiteSpace(req.CurrencyCode) ? "IDR" : req.CurrencyCode.Trim().ToUpperInvariant();
        if (currency.Equals("IDR", StringComparison.OrdinalIgnoreCase))
        {
            var levy = Math.Round(req.LevyPercent, 12);
            var netBeforeVat = Math.Max(0m, req.BrokerFeePercent - levy);
            var vatFactor = req.VatRatePercent / 100m;
            var commission = Math.Round(netBeforeVat / (1m + vatFactor), 12);
            var vat = Math.Round(commission * vatFactor, 12);
            var wht = Math.Round(commission * (req.WhtRateOnCommissionPercent / 100m), 12);
            return new CalculateCommissionBreakdownResultDto(
                Math.Round(req.BrokerFeePercent, 12),
                commission,
                levy,
                0m,
                vat,
                wht,
                currency,
                $"IDR Reverse Breakdown: Levy={levy:F6}%, VAT={req.VatRatePercent:G}%, WHT={req.WhtRateOnCommissionPercent:G}% of Commission");
        }
        else
        {
            var commission = Math.Round(req.BrokerFeePercent, 12);
            return new CalculateCommissionBreakdownResultDto(
                commission,
                commission,
                0m,
                0m,
                0m,
                0m,
                currency,
                $"Foreign Currency ({currency}): Full Broker Fee allocated to Commission (Levy/VAT/WHT = 0).");
        }
    }

    public async Task<MiListResultDto<MiCounterpartCommissionDto>> GetListAsync(
        ApprovalStatus? status,
        Guid? counterpartId,
        string? boardType,
        string? search,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApproval, stepCount) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "cm.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue)
        {
            where += " AND cm.ApprovalStatus = @Status";
            param.Add("Status", (int)status.Value);
        }
        if (counterpartId.HasValue)
        {
            where += " AND cm.CounterpartId = @CounterpartId";
            param.Add("CounterpartId", counterpartId.Value);
        }
        if (!string.IsNullOrWhiteSpace(boardType))
        {
            where += " AND cm.BoardType = @BoardType";
            param.Add("BoardType", boardType.Trim());
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (cm.Code LIKE @Search OR cm.DocumentNumber LIKE @Search OR c.Code LIKE @Search OR c.Name LIKE @Search OR cur.Code LIKE @Search OR cm.FundLabel LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"""
            SELECT COUNT(1)
            FROM dbo.MI_CounterpartCommissions cm
            INNER JOIN dbo.MI_Counterparts c ON c.Id = cm.CounterpartId
            INNER JOIN dbo.MI_Currencies cur ON cur.Id = cm.CurrencyId
            WHERE {where};
            """, param, cancellationToken: ct));

        var sql = $"""
            SELECT
                cm.*,
                c.Code AS CounterpartCode,
                c.Name AS CounterpartName,
                cur.Code AS CurrencyCode
            FROM dbo.MI_CounterpartCommissions cm
            INNER JOIN dbo.MI_Counterparts c ON c.Id = cm.CounterpartId
            INNER JOIN dbo.MI_Currencies cur ON cur.Id = cm.CurrencyId
            WHERE {where}
            ORDER BY cm.EffectiveDate DESC, c.Code ASC, cm.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<CommissionRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiCounterpartCommissionDto>(
            new PagedResponse<MiCounterpartCommissionDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiCounterpartCommissionDto> CreateAsync(UpsertMiCounterpartCommissionRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var isOtcAmount = req.OtcType.Equals("Amount", StringComparison.OrdinalIgnoreCase);
        var roundingJson = JsonSerializer.Serialize(req.RoundingMatrix ?? CommissionRoundingMatrixDto.Default, JsonOpts);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_CTP_COMM", "CCM", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_CounterpartCommissions
                (Id, DocumentNumber, EffectiveDate, Code, CounterpartId, FundId, FundLabel, CurrencyId,
                 BoardType, IncludeTax, BrokerFeePercent, CommissionPercent, LevyPercent, KPEIPercent,
                 VATPercent, WHTPercent, IncomeTaxSellPercent, OtcType, OTCPercent, OTCAmount,
                 ComponentRoundingJson, Remarks,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @EffectiveDate, @Code, @CounterpartId, @FundId, @FundLabel, @CurrencyId,
                 @BoardType, @IncludeTax, @BrokerFeePercent, @CommissionPercent, @LevyPercent, @KPEIPercent,
                 @VATPercent, @WHTPercent, @IncomeTaxSellPercent, @OtcType, @OTCPercent, @OTCAmount,
                 @ComponentRoundingJson, @Remarks,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            req.EffectiveDate,
            Code = code,
            req.CounterpartId,
            req.FundId,
            FundLabel = req.FundId is null ? (TrimOrNull(req.FundLabel) ?? "All Funds") : TrimOrNull(req.FundLabel),
            req.CurrencyId,
            BoardType = string.IsNullOrWhiteSpace(req.BoardType) ? "RG" : req.BoardType.Trim().ToUpperInvariant(),
            req.IncludeTax,
            req.BrokerFeePercent,
            req.CommissionPercent,
            req.LevyPercent,
            req.KPEIPercent,
            req.VATPercent,
            req.WHTPercent,
            req.IncomeTaxSellPercent,
            OtcType = isOtcAmount ? "Amount" : "Percent",
            OTCPercent = isOtcAmount ? 0m : req.OTCPercent,
            OTCAmount = isOtcAmount ? req.OTCAmount : 0m,
            ComponentRoundingJson = roundingJson,
            Remarks = TrimOrNull(req.Remarks),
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

    public async Task<MiCounterpartCommissionDto> UpdateAsync(Guid id, UpsertMiCounterpartCommissionRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();
        var isOtcAmount = req.OtcType.Equals("Amount", StringComparison.OrdinalIgnoreCase);
        var roundingJson = JsonSerializer.Serialize(req.RoundingMatrix ?? CommissionRoundingMatrixDto.Default, JsonOpts);

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<(int ApprovalStatus, string DocumentNumber)>(
            new CommandDefinition("SELECT ApprovalStatus, DocumentNumber FROM dbo.MI_CounterpartCommissions WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (string.IsNullOrEmpty(existing.DocumentNumber))
            throw new NotFoundException("Counterpart Commission record not found.");
        if (existing.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)existing.ApprovalStatus}.");

        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        const string sql = """
            UPDATE dbo.MI_CounterpartCommissions
            SET EffectiveDate = @EffectiveDate, Code = @Code, CounterpartId = @CounterpartId,
                FundId = @FundId, FundLabel = @FundLabel, CurrencyId = @CurrencyId,
                BoardType = @BoardType, IncludeTax = @IncludeTax, BrokerFeePercent = @BrokerFeePercent,
                CommissionPercent = @CommissionPercent, LevyPercent = @LevyPercent, KPEIPercent = @KPEIPercent,
                VATPercent = @VATPercent, WHTPercent = @WHTPercent, IncomeTaxSellPercent = @IncomeTaxSellPercent,
                OtcType = @OtcType, OTCPercent = @OTCPercent, OTCAmount = @OTCAmount,
                ComponentRoundingJson = @ComponentRoundingJson, Remarks = @Remarks,
                UpdatedAt = @Now, UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            req.EffectiveDate,
            Code = code,
            req.CounterpartId,
            req.FundId,
            FundLabel = req.FundId is null ? (TrimOrNull(req.FundLabel) ?? "All Funds") : TrimOrNull(req.FundLabel),
            req.CurrencyId,
            BoardType = string.IsNullOrWhiteSpace(req.BoardType) ? "RG" : req.BoardType.Trim().ToUpperInvariant(),
            req.IncludeTax,
            req.BrokerFeePercent,
            req.CommissionPercent,
            req.LevyPercent,
            req.KPEIPercent,
            req.VATPercent,
            req.WHTPercent,
            req.IncomeTaxSellPercent,
            OtcType = isOtcAmount ? "Amount" : "Percent",
            OTCPercent = isOtcAmount ? 0m : req.OTCPercent,
            OTCAmount = isOtcAmount ? req.OTCAmount : 0m,
            ComponentRoundingJson = roundingJson,
            Remarks = TrimOrNull(req.Remarks),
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
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_CounterpartCommissions WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Counterpart Commission record not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' records can be deleted. Use Void for Approved records.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_CounterpartCommissions SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiCounterpartCommissionDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCounterpartCommissionDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCounterpartCommissionDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiCounterpartCommissionDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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

    private static void ValidateRequest(UpsertMiCounterpartCommissionRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || req.Code.Trim().Length > 60)
            throw new ValidationException("Commission Code is required (max 60 characters).");
        if (req.CounterpartId == Guid.Empty)
            throw new ValidationException("Counterpart is required.");
        if (req.CurrencyId == Guid.Empty)
            throw new ValidationException("Currency is required.");
        if (req.BrokerFeePercent < 0 || req.CommissionPercent < 0 || req.LevyPercent < 0 ||
            req.KPEIPercent < 0 || req.VATPercent < 0 || req.WHTPercent < 0 ||
            req.IncomeTaxSellPercent < 0 || req.OTCPercent < 0 || req.OTCAmount < 0)
            throw new ValidationException("Commission and tax rates cannot be negative.");
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.MI_CounterpartCommissions
            WHERE Code = @Code AND IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2)
              AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """, new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Commission Code '{code}' already exists in Draft, Pending, or Approved records.");
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string CounterpartCode, string CurrencyCode, string BoardType, decimal BrokerFeePercent)>(
            new CommandDefinition("""
                SELECT cm.DocumentNumber, cm.Code, c.Code AS CounterpartCode, cur.Code AS CurrencyCode, cm.BoardType, cm.BrokerFeePercent
                FROM dbo.MI_CounterpartCommissions cm
                INNER JOIN dbo.MI_Counterparts c ON c.Id = cm.CounterpartId
                INNER JOIN dbo.MI_Currencies cur ON cur.Id = cm.CurrencyId
                WHERE cm.Id = @Id AND cm.IsDeleted = 0;
                """, new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Counterpart Commission record not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} ({row.CounterpartCode})", $"{row.BoardType} • {row.CurrencyCode} • Broker Fee {row.BrokerFeePercent:F4}%");
    }

    private async Task<MiCounterpartCommissionDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT cm.*, c.Code AS CounterpartCode, c.Name AS CounterpartName, cur.Code AS CurrencyCode
            FROM dbo.MI_CounterpartCommissions cm
            INNER JOIN dbo.MI_Counterparts c ON c.Id = cm.CounterpartId
            INNER JOIN dbo.MI_Currencies cur ON cur.Id = cm.CurrencyId
            WHERE cm.Id = @Id AND cm.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<CommissionRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Counterpart Commission record not found.");

        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiCounterpartCommissionDto MapRow(CommissionRow r, bool canApprove)
    {
        CommissionRoundingMatrixDto matrix;
        try
        {
            matrix = string.IsNullOrWhiteSpace(r.ComponentRoundingJson)
                ? CommissionRoundingMatrixDto.Default
                : (JsonSerializer.Deserialize<CommissionRoundingMatrixDto>(r.ComponentRoundingJson, JsonOpts) ?? CommissionRoundingMatrixDto.Default);
        }
        catch
        {
            matrix = CommissionRoundingMatrixDto.Default;
        }

        return new MiCounterpartCommissionDto(
            r.Id, r.DocumentNumber, r.EffectiveDate, r.Code, r.CounterpartId, r.CounterpartCode, r.CounterpartName,
            r.FundId, r.FundLabel, r.CurrencyId, r.CurrencyCode, r.BoardType, r.IncludeTax,
            r.BrokerFeePercent, r.CommissionPercent, r.LevyPercent, r.KPEIPercent, r.VATPercent, r.WHTPercent,
            r.IncomeTaxSellPercent, r.OtcType, r.OTCPercent, r.OTCAmount, matrix, r.Remarks,
            (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
            r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
            r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);
    }

    private static string? TrimOrNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private sealed class CommissionRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly EffectiveDate { get; set; }
        public string Code { get; set; } = string.Empty;
        public Guid CounterpartId { get; set; }
        public string CounterpartCode { get; set; } = string.Empty;
        public string CounterpartName { get; set; } = string.Empty;
        public Guid? FundId { get; set; }
        public string? FundLabel { get; set; }
        public Guid CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string BoardType { get; set; } = "RG";
        public bool IncludeTax { get; set; }
        public decimal BrokerFeePercent { get; set; }
        public decimal CommissionPercent { get; set; }
        public decimal LevyPercent { get; set; }
        public decimal KPEIPercent { get; set; }
        public decimal VATPercent { get; set; }
        public decimal WHTPercent { get; set; }
        public decimal IncomeTaxSellPercent { get; set; }
        public string OtcType { get; set; } = "Percent";
        public decimal OTCPercent { get; set; }
        public decimal OTCAmount { get; set; }
        public string? ComponentRoundingJson { get; set; }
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
// 8. Consignee Repository (MI_Consignees)
// =============================================================================
public sealed partial class MiConsigneeRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Consignees";
    public const string MenuCode = "MI_CONSIGNEES";

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();

    public async Task<MiListResultDto<MiConsigneeDto>> GetListAsync(
        ApprovalStatus? status,
        bool? isPpn,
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
        if (isPpn.HasValue)
        {
            where += " AND c.IsPPN = @IsPPN";
            param.Add("IsPPN", isPpn.Value);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (c.Code LIKE @Search OR c.Name LIKE @Search OR c.DocumentNumber LIKE @Search OR c.TaxId LIKE @Search OR c.AccountNo LIKE @Search OR c.BeneficiaryName LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Consignees c WHERE {where};", param, cancellationToken: ct));

        var sql = $"""
            SELECT c.*, cur.Code AS CurrencyCode
            FROM dbo.MI_Consignees c
            LEFT JOIN dbo.MI_Currencies cur ON cur.Id = c.CurrencyId
            WHERE {where}
            ORDER BY c.Code ASC, c.CreatedAt DESC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<ConsigneeRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var canApproveMap = await approvalEngine.ComputeCanApproveMapAsync(
            conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value),
            ct);

        var items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApproveMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
        return new MiListResultDto<MiConsigneeDto>(
            new PagedResponse<MiConsigneeDto> { Items = items, Page = p, PageSize = ps, TotalCount = total },
            counts, reqApproval, stepCount);
    }

    public async Task<MiConsigneeDto> CreateAsync(UpsertMiConsigneeRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_CONSIGNEE", "CSG", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;
        var user = currentUser.Username ?? "system";

        const string sql = """
            INSERT INTO dbo.MI_Consignees
                (Id, DocumentNumber, Code, Name, AccountNo, BankInformation, BeneficiaryName, TaxId,
                 CurrencyId, TaxTypeCode, IsPPN, TaxPercentage, IncomeType, PersonName, Position,
                 Phone, Fax, Email, Address, Description,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocumentNumber, @Code, @Name, @AccountNo, @BankInformation, @BeneficiaryName, @TaxId,
                 @CurrencyId, @TaxTypeCode, @IsPPN, @TaxPercentage, @IncomeType, @PersonName, @Position,
                 @Phone, @Fax, @Email, @Address, @Description,
                 0, 0, 0, @Now, @User, 0);
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            DocumentNumber = docNo,
            Code = code,
            Name = req.Name.Trim(),
            AccountNo = TrimOrNull(req.AccountNo),
            BankInformation = TrimOrNull(req.BankInformation),
            BeneficiaryName = TrimOrNull(req.BeneficiaryName),
            TaxId = TrimOrNull(req.TaxId),
            req.CurrencyId,
            TaxTypeCode = TrimOrNull(req.TaxTypeCode),
            req.IsPPN,
            req.TaxPercentage,
            IncomeType = TrimOrNull(req.IncomeType),
            PersonName = TrimOrNull(req.PersonName),
            Position = TrimOrNull(req.Position),
            Phone = TrimOrNull(req.Phone),
            Fax = TrimOrNull(req.Fax),
            Email = TrimOrNull(req.Email),
            Address = TrimOrNull(req.Address),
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

    public async Task<MiConsigneeDto> UpdateAsync(Guid id, UpsertMiConsigneeRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<(int ApprovalStatus, string DocumentNumber)>(
            new CommandDefinition("SELECT ApprovalStatus, DocumentNumber FROM dbo.MI_Consignees WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        if (string.IsNullOrEmpty(existing.DocumentNumber))
            throw new NotFoundException("Consignee record not found.");
        if (existing.ApprovalStatus != (int)ApprovalStatus.Draft)
            throw new ConflictException($"Only 'Draft' records can be edited. Current status: {(ApprovalStatus)existing.ApprovalStatus}.");

        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        const string sql = """
            UPDATE dbo.MI_Consignees
            SET Code = @Code, Name = @Name, AccountNo = @AccountNo, BankInformation = @BankInformation,
                BeneficiaryName = @BeneficiaryName, TaxId = @TaxId, CurrencyId = @CurrencyId,
                TaxTypeCode = @TaxTypeCode, IsPPN = @IsPPN, TaxPercentage = @TaxPercentage,
                IncomeType = @IncomeType, PersonName = @PersonName, Position = @Position,
                Phone = @Phone, Fax = @Fax, Email = @Email, Address = @Address, Description = @Description,
                UpdatedAt = @Now, UpdatedBy = @User
            WHERE Id = @Id;
            """;

        await scope.Connection.ExecuteAsync(new CommandDefinition(sql, new
        {
            Id = id,
            Code = code,
            Name = req.Name.Trim(),
            AccountNo = TrimOrNull(req.AccountNo),
            BankInformation = TrimOrNull(req.BankInformation),
            BeneficiaryName = TrimOrNull(req.BeneficiaryName),
            TaxId = TrimOrNull(req.TaxId),
            req.CurrencyId,
            TaxTypeCode = TrimOrNull(req.TaxTypeCode),
            req.IsPPN,
            req.TaxPercentage,
            IncomeType = TrimOrNull(req.IncomeType),
            PersonName = TrimOrNull(req.PersonName),
            Position = TrimOrNull(req.Position),
            Phone = TrimOrNull(req.Phone),
            Fax = TrimOrNull(req.Fax),
            Email = TrimOrNull(req.Email),
            Address = TrimOrNull(req.Address),
            Description = TrimOrNull(req.Description),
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
            new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Consignees WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Consignee record not found.");
        if (status != (int)ApprovalStatus.Draft)
            throw new ConflictException("Only 'Draft' records can be deleted. Use Void for Approved records.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE dbo.MI_Consignees SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;",
            new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiConsigneeDto> SubmitAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var target = await LoadSubmitTargetAsync(scope.Connection, scope.Transaction, id, ct);
        await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, target, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiConsigneeDto> ApproveAsync(Guid id, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.ApproveAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiConsigneeDto> RejectAsync(Guid id, string remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await approvalEngine.RejectAsync(scope.Connection, scope.Transaction, TableName, id, remarks, ct);
        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiConsigneeDto> VoidAsync(Guid id, string reason, CancellationToken ct = default)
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

    private static void ValidateRequest(UpsertMiConsigneeRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || req.Code.Trim().Length > 50)
            throw new ValidationException("Consignee Code is required (max 50 characters).");
        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Trim().Length > 200)
            throw new ValidationException("Consignee Name is required (max 200 characters).");
        if (req.TaxPercentage < 0 || req.TaxPercentage > 100)
            throw new ValidationException("Tax Percentage must be between 0 and 100.");
        if (!string.IsNullOrWhiteSpace(req.Email) && !EmailRegex().IsMatch(req.Email.Trim()))
            throw new ValidationException("Invalid Consignee email format.");
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var dup = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM dbo.MI_Consignees
            WHERE Code = @Code AND IsDeleted = 0 AND ApprovalStatus IN (0, 1, 2)
              AND (@ExcludeId IS NULL OR Id <> @ExcludeId);
            """, new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (dup > 0)
            throw new ConflictException($"Consignee Code '{code}' already exists in Draft, Pending, or Approved records.");
    }

    private static async Task<MiApprovalTarget> LoadSubmitTargetAsync(IDbConnection conn, IDbTransaction tx, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name, string? TaxId, bool IsPPN)>(
            new CommandDefinition("SELECT DocumentNumber, Code, Name, TaxId, IsPPN FROM dbo.MI_Consignees WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct));
        if (string.IsNullOrEmpty(row.DocumentNumber))
            throw new NotFoundException("Consignee record not found.");
        return new MiApprovalTarget(TableName, MenuCode, id, row.DocumentNumber, $"{row.Code} — {row.Name}", $"NPWP: {row.TaxId ?? "-"} • {(row.IsPPN ? "PKP/PPN" : "Non-PPN")}");
    }

    private async Task<MiConsigneeDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        const string sql = """
            SELECT c.*, cur.Code AS CurrencyCode
            FROM dbo.MI_Consignees c
            LEFT JOIN dbo.MI_Currencies cur ON cur.Id = c.CurrencyId
            WHERE c.Id = @Id AND c.IsDeleted = 0;
            """;
        var row = await conn.QueryFirstOrDefaultAsync<ConsigneeRow>(new CommandDefinition(sql, new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Consignee record not found.");

        var canApprove = false;
        if (row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue)
        {
            var map = await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct);
            canApprove = map.GetValueOrDefault(row.ApprovalInstanceId.Value);
        }
        return MapRow(row, canApprove);
    }

    private static MiConsigneeDto MapRow(ConsigneeRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.AccountNo, r.BankInformation, r.BeneficiaryName, r.TaxId,
        r.CurrencyId, r.CurrencyCode, r.TaxTypeCode, r.IsPPN, r.TaxPercentage, r.IncomeType,
        r.PersonName, r.Position, r.Phone, r.Fax, r.Email, r.Address, r.Description,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private static string? TrimOrNull(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private sealed class ConsigneeRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? AccountNo { get; set; }
        public string? BankInformation { get; set; }
        public string? BeneficiaryName { get; set; }
        public string? TaxId { get; set; }
        public Guid? CurrencyId { get; set; }
        public string? CurrencyCode { get; set; }
        public string? TaxTypeCode { get; set; }
        public bool IsPPN { get; set; }
        public decimal TaxPercentage { get; set; }
        public string? IncomeType { get; set; }
        public string? PersonName { get; set; }
        public string? Position { get; set; }
        public string? Phone { get; set; }
        public string? Fax { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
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
