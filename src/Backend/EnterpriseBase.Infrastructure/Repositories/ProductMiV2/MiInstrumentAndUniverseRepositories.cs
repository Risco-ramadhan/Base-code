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
// 3. Instrument Repository (MI_Instruments + MI_InstrumentFeeSetups + Coupon Scheduler)
// =============================================================================
public sealed class MiInstrumentRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Instruments";
    public const string MenuCode = "MI_INSTRUMENTS";

    // Pure domain validation matching Product MI ClientCode = "00" (JsInstrument.js)
    public static void ValidateByGroupType(UpsertMiInstrumentRequest req, int groupType, string? bondType, string currencyCode)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Instrument Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Instrument Name is required.");

        switch (groupType)
        {
            case 1: // Equity
                if (!string.Equals(currencyCode, "IDR", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(req.Sedol))
                    throw new ValidationException("SEDOL is required for offshore (non-IDR) Equity instruments.");
                break;

            case 2: // Bond
                if (!req.MaturityDate.HasValue)
                    throw new ValidationException("Maturity Date is required for Bond instruments.");
                if (req.IssueDate.HasValue && req.MaturityDate.Value <= req.IssueDate.Value)
                    throw new ValidationException("Maturity Date must be later than Issue Date.");
                var isZeroCoupon = string.Equals(bondType, "ZeroCoupon", StringComparison.OrdinalIgnoreCase);
                if (!isZeroCoupon && !req.FirstCouponDate.HasValue)
                    throw new ValidationException("First Coupon Date is required for coupon-bearing Bond instruments.");
                if (req.InterestPercent < 0)
                    throw new ValidationException("Interest / Coupon Percent cannot be negative.");
                break;

            case 3: // Time Deposit
                if (!req.BankId.HasValue)
                    throw new ValidationException("Bank is required for Time Deposit instruments.");
                if (!req.MaturityDate.HasValue)
                    throw new ValidationException("Maturity Date is required for Time Deposit instruments.");
                if (req.InterestPercent < 0)
                    throw new ValidationException("Interest Percent cannot be negative.");
                break;

            case 4: // Mutual Fund
                if (string.IsNullOrWhiteSpace(req.ReksadanaType))
                    throw new ValidationException("Reksadana Type is required for Mutual Fund instruments.");
                if (req.RegulatorHaircut < 0 || req.RegulatorHaircut > 100)
                    throw new ValidationException("Regulator Haircut must be between 0% and 100%.");
                break;
        }
    }

    // Pure Coupon Schedule Generator matching CouponSchedulerReps.cs (Monthly/Quarterly/SemiAnnual/Annual)
    public static IReadOnlyList<CouponScheduleRowDto> GenerateCouponSchedule(
        DateOnly issueDate,
        DateOnly maturityDate,
        DateOnly? firstCouponDate,
        string? interestPaymentType,
        decimal couponRatePercent,
        string? bondType = null)
    {
        if (string.Equals(bondType, "ZeroCoupon", StringComparison.OrdinalIgnoreCase) || maturityDate <= issueDate)
            return [];

        var monthsStep = (interestPaymentType ?? "SemiAnnual").Trim().ToUpperInvariant() switch
        {
            "MONTHLY" or "1M" => 1,
            "QUARTERLY" or "3M" => 3,
            "ANNUAL" or "12M" or "YEARLY" => 12,
            _ => 6 // SemiAnnual default
        };

        var rows = new List<CouponScheduleRowDto>();
        var currentStart = issueDate;
        var nextPay = firstCouponDate.HasValue && firstCouponDate.Value > issueDate && firstCouponDate.Value <= maturityDate
            ? firstCouponDate.Value
            : issueDate.AddMonths(monthsStep);

        var period = 1;
        while (currentStart < maturityDate && period <= 240)
        {
            var currentEnd = nextPay > maturityDate ? maturityDate : nextPay;
            var days = currentEnd.DayNumber - currentStart.DayNumber;
            var desc = currentEnd == maturityDate ? $"Coupon #{period} (Maturity)" : $"Coupon #{period}";
            rows.Add(new CouponScheduleRowDto(period, currentStart, currentEnd, days, couponRatePercent, desc));
            if (currentEnd >= maturityDate) break;
            currentStart = currentEnd;
            nextPay = currentStart.AddMonths(monthsStep);
            period++;
        }

        return rows;
    }

    public async Task<MiListResultDto<MiInstrumentDto>> GetListAsync(
        ApprovalStatus? status, int? groupType, Guid? instrumentTypeId, Guid? currencyId,
        string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "i.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND i.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (groupType.HasValue) { where += " AND it.GroupType = @GroupType"; param.Add("GroupType", groupType.Value); }
        if (instrumentTypeId.HasValue) { where += " AND i.InstrumentTypeId = @InstrumentTypeId"; param.Add("InstrumentTypeId", instrumentTypeId.Value); }
        if (currencyId.HasValue) { where += " AND i.CurrencyId = @CurrencyId"; param.Add("CurrencyId", currencyId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (i.Code LIKE @Search OR i.Name LIKE @Search OR i.ISIN LIKE @Search OR i.BloombergCode LIKE @Search OR i.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"""
            SELECT COUNT(1)
            FROM dbo.MI_Instruments i
            INNER JOIN dbo.MI_InstrumentTypes it ON it.Id = i.InstrumentTypeId
            WHERE {where};
            """, param, cancellationToken: ct));

        var sql = $"""
            SELECT i.*,
                   it.Code AS InstrumentTypeCode, it.Name AS InstrumentTypeName, it.GroupType, it.BondType,
                   m.Code AS MarketCode,
                   c.Code AS CurrencyCode,
                   iss.Code AS IssuerCode, iss.Name AS IssuerName,
                   h.Code AS HoldingCode,
                   ss.Code AS SubSectorCode, ss.Name AS SubSectorName, s.Code AS SectorCode,
                   b.Code AS BankCode, b.Name AS BankName,
                   bb.Code AS BankBranchCode,
                   cp.Code AS CounterpartCode,
                   (SELECT COUNT(1) FROM dbo.MI_InstrumentFeeSetups f WHERE f.InstrumentId = i.Id AND f.IsDeleted = 0) AS FeeSetupCount
            FROM dbo.MI_Instruments i
            INNER JOIN dbo.MI_InstrumentTypes it ON it.Id = i.InstrumentTypeId
            INNER JOIN dbo.MI_Currencies c ON c.Id = i.CurrencyId
            LEFT JOIN dbo.MI_Markets m ON m.Id = i.MarketId
            LEFT JOIN dbo.MI_Issuers iss ON iss.Id = i.IssuerId
            LEFT JOIN dbo.MI_Holdings h ON h.Id = i.HoldingId
            LEFT JOIN dbo.MI_SubSectors ss ON ss.Id = i.SubSectorId
            LEFT JOIN dbo.MI_Sectors s ON s.Id = ss.SectorId
            LEFT JOIN dbo.MI_Banks b ON b.Id = i.BankId
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = i.BankBranchId
            LEFT JOIN dbo.MI_Counterparts cp ON cp.Id = i.CounterpartId
            WHERE {where}
            ORDER BY i.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var rows = (await conn.QueryAsync<InstrumentRow>(new CommandDefinition(sql, param, cancellationToken: ct))).ToList();
        var ids = rows.Select(r => r.Id).ToList();
        var feeMap = await LoadFeeSetupsMapAsync(conn, null, ids, ct);
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiInstrumentDto>(
            new PagedResponse<MiInstrumentDto>
            {
                Items = rows.Select(r => MapRow(r, feeMap.GetValueOrDefault(r.Id) ?? [], r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
                Page = p, PageSize = ps, TotalCount = total
            },
            counts, reqApp, stepCnt);
    }

    public async Task<MiInstrumentDto> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        return await LoadDtoAsync(conn, null, actor, id, ct);
    }

    public async Task<IReadOnlyList<CouponScheduleRowDto>> GetCouponScheduleAsync(Guid id, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var row = await conn.QueryFirstOrDefaultAsync<(int GroupType, string? BondType, DateOnly? IssueDate, DateOnly? MaturityDate, DateOnly? FirstCouponDate, string? InterestPaymentType, decimal InterestPercent)>(
            new CommandDefinition("""
                SELECT it.GroupType, it.BondType, i.IssueDate, i.MaturityDate, i.FirstCouponDate, i.InterestPaymentType, i.InterestPercent
                FROM dbo.MI_Instruments i
                INNER JOIN dbo.MI_InstrumentTypes it ON it.Id = i.InstrumentTypeId
                WHERE i.Id = @Id AND i.IsDeleted = 0;
                """, new { Id = id }, cancellationToken: ct));

        if (row.GroupType == 0) throw new NotFoundException("Instrument not found.");
        if (row.GroupType != 2) throw new ValidationException("Coupon schedule is only available for Bond instruments.");
        if (!row.IssueDate.HasValue || !row.MaturityDate.HasValue)
            throw new ValidationException("Bond instrument must have both Issue Date and Maturity Date to generate a coupon schedule.");

        return GenerateCouponSchedule(row.IssueDate.Value, row.MaturityDate.Value, row.FirstCouponDate, row.InterestPaymentType, row.InterestPercent, row.BondType);
    }

    public async Task<MiInstrumentDto> CreateAsync(UpsertMiInstrumentRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var (groupType, bondType, currencyCode) = await ResolveTypeAndCurrencyAsync(scope.Connection, scope.Transaction, req.InstrumentTypeId, req.CurrencyId, ct);
        ValidateByGroupType(req, groupType, bondType, currencyCode);

        var code = req.Code.Trim().ToUpperInvariant();
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);

        var holdingId = req.HoldingId ?? await ResolveIssuerHoldingAsync(scope.Connection, scope.Transaction, req.IssuerId, ct);
        var lotInShare = groupType == 1 && req.LotInShare <= 0 ? 100m : req.LotInShare;

        var docNo = await sequenceService.NextAsync("MI_INST", "INS", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Instruments (
                Id, DocumentNumber, Code, Name, ShortName, InstrumentTypeId, ISIN, MarketId, CurrencyId,
                BloombergCode, BloombergISIN, BloombergSecId, BloombergUniqueId, IsAffiliated, CompanyTypeCode,
                IssuerId, HoldingId, SubSectorId, IssueDate, CountryCode, Sedol, LotInShare,
                MaturityDate, FirstCouponDate, InterestDaysType, InterestType, InterestPaymentType,
                InterestPercent, TaxExpensePercent, BondRating, SukukType, IsBondDefault,
                BankId, BankBranchId, DepositCategory, DepositoType,
                ReksadanaType, RegulatorHaircut, BankAccountNo, DefaultPaymentDate, CounterpartId, Remarks,
                ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted
            ) VALUES (
                @Id, @DocNo, @Code, @Name, @ShortName, @InstrumentTypeId, @ISIN, @MarketId, @CurrencyId,
                @BloombergCode, @BloombergISIN, @BloombergSecId, @BloombergUniqueId, @IsAffiliated, @CompanyTypeCode,
                @IssuerId, @HoldingId, @SubSectorId, @IssueDate, @CountryCode, @Sedol, @LotInShare,
                @MaturityDate, @FirstCouponDate, @InterestDaysType, @InterestType, @InterestPaymentType,
                @InterestPercent, @TaxExpensePercent, @BondRating, @SukukType, @IsBondDefault,
                @BankId, @BankBranchId, @DepositCategory, @DepositoType,
                @ReksadanaType, @RegulatorHaircut, @BankAccountNo, @DefaultPaymentDate, @CounterpartId, @Remarks,
                0, 0, 0, SYSUTCDATETIME(), @User, 0
            );
            """, BuildWriteParams(id, docNo, code, holdingId, lotInShare, req, user), scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Instrument {code} — {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiInstrumentDto> UpdateAsync(Guid id, UpsertMiInstrumentRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Instruments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Instrument not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' instruments can be edited.");

        var (groupType, bondType, currencyCode) = await ResolveTypeAndCurrencyAsync(scope.Connection, scope.Transaction, req.InstrumentTypeId, req.CurrencyId, ct);
        ValidateByGroupType(req, groupType, bondType, currencyCode);

        var code = req.Code.Trim().ToUpperInvariant();
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        var holdingId = req.HoldingId ?? await ResolveIssuerHoldingAsync(scope.Connection, scope.Transaction, req.IssuerId, ct);
        var lotInShare = groupType == 1 && req.LotInShare <= 0 ? 100m : req.LotInShare;

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Instruments SET
                Code = @Code, Name = @Name, ShortName = @ShortName, InstrumentTypeId = @InstrumentTypeId, ISIN = @ISIN,
                MarketId = @MarketId, CurrencyId = @CurrencyId, BloombergCode = @BloombergCode, BloombergISIN = @BloombergISIN,
                BloombergSecId = @BloombergSecId, BloombergUniqueId = @BloombergUniqueId, IsAffiliated = @IsAffiliated, CompanyTypeCode = @CompanyTypeCode,
                IssuerId = @IssuerId, HoldingId = @HoldingId, SubSectorId = @SubSectorId, IssueDate = @IssueDate, CountryCode = @CountryCode,
                Sedol = @Sedol, LotInShare = @LotInShare, MaturityDate = @MaturityDate, FirstCouponDate = @FirstCouponDate,
                InterestDaysType = @InterestDaysType, InterestType = @InterestType, InterestPaymentType = @InterestPaymentType,
                InterestPercent = @InterestPercent, TaxExpensePercent = @TaxExpensePercent, BondRating = @BondRating, SukukType = @SukukType, IsBondDefault = @IsBondDefault,
                BankId = @BankId, BankBranchId = @BankBranchId, DepositCategory = @DepositCategory, DepositoType = @DepositoType,
                ReksadanaType = @ReksadanaType, RegulatorHaircut = @RegulatorHaircut, BankAccountNo = @BankAccountNo,
                DefaultPaymentDate = @DefaultPaymentDate, CounterpartId = @CounterpartId, Remarks = @Remarks,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, BuildWriteParams(id, string.Empty, code, holdingId, lotInShare, req, currentUser.Username ?? "system"), scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiInstrumentDto> CopyAsync(Guid sourceId, CopyMiInstrumentRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.NewCode)) throw new ValidationException("New Instrument Code is required.");
        if (string.IsNullOrWhiteSpace(req.NewName)) throw new ValidationException("New Instrument Name is required.");
        var newCode = req.NewCode.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var srcExists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Instruments WHERE Id = @Id AND IsDeleted = 0;", new { Id = sourceId }, scope.Transaction, cancellationToken: ct));
        if (srcExists == 0) throw new NotFoundException("Source Instrument not found.");

        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, newCode, null, ct);
        var docNo = await sequenceService.NextAsync("MI_INST", "INS", scope.Connection, scope.Transaction, ct);
        var newId = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Instruments (
                Id, DocumentNumber, Code, Name, ShortName, InstrumentTypeId, ISIN, MarketId, CurrencyId,
                BloombergCode, BloombergISIN, BloombergSecId, BloombergUniqueId, IsAffiliated, CompanyTypeCode,
                IssuerId, HoldingId, SubSectorId, IssueDate, CountryCode, Sedol, LotInShare,
                MaturityDate, FirstCouponDate, InterestDaysType, InterestType, InterestPaymentType,
                InterestPercent, TaxExpensePercent, BondRating, SukukType, IsBondDefault,
                BankId, BankBranchId, DepositCategory, DepositoType,
                ReksadanaType, RegulatorHaircut, BankAccountNo, DefaultPaymentDate, CounterpartId, Remarks,
                ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted
            )
            SELECT
                @NewId, @DocNo, @NewCode, @NewName, COALESCE(@NewShortName, ShortName), InstrumentTypeId, NULL, MarketId, CurrencyId,
                NULL, NULL, NULL, NULL, IsAffiliated, CompanyTypeCode,
                IssuerId, HoldingId, SubSectorId, IssueDate, CountryCode, Sedol, LotInShare,
                MaturityDate, FirstCouponDate, InterestDaysType, InterestType, InterestPaymentType,
                InterestPercent, TaxExpensePercent, BondRating, SukukType, IsBondDefault,
                BankId, BankBranchId, DepositCategory, DepositoType,
                ReksadanaType, RegulatorHaircut, BankAccountNo, DefaultPaymentDate, CounterpartId, Remarks,
                0, 0, 0, SYSUTCDATETIME(), @User, 0
            FROM dbo.MI_Instruments
            WHERE Id = @SourceId AND IsDeleted = 0;

            INSERT INTO dbo.MI_InstrumentFeeSetups (Id, InstrumentId, EffectiveDate, FundId, FundLabel, FeeType, FeePercent, Remarks, CreatedAt, CreatedBy, IsDeleted)
            SELECT NEWID(), @NewId, EffectiveDate, FundId, FundLabel, FeeType, FeePercent, Remarks, SYSUTCDATETIME(), @User, 0
            FROM dbo.MI_InstrumentFeeSetups
            WHERE InstrumentId = @SourceId AND IsDeleted = 0;
            """, new { NewId = newId, DocNo = docNo, NewCode = newCode, NewName = req.NewName.Trim(), NewShortName = req.NewShortName?.Trim(), SourceId = sourceId, User = user }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, newId, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiInstrumentFeeSetupDto> AddFeeSetupAsync(Guid instrumentId, UpsertMiInstrumentFeeSetupRequest req, CancellationToken ct = default)
    {
        if (req.FeePercent < 0) throw new ValidationException("Fee Percent cannot be negative.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var exists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Instruments WHERE Id = @Id AND IsDeleted = 0;", new { Id = instrumentId }, scope.Transaction, cancellationToken: ct));
        if (exists == 0) throw new NotFoundException("Instrument not found.");

        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";
        var label = string.IsNullOrWhiteSpace(req.FundLabel) ? "All Funds" : req.FundLabel.Trim();
        var feeType = string.IsNullOrWhiteSpace(req.FeeType) ? "ManagementFee" : req.FeeType.Trim();

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_InstrumentFeeSetups (Id, InstrumentId, EffectiveDate, FundId, FundLabel, FeeType, FeePercent, Remarks, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @InstrumentId, @EffectiveDate, @FundId, @FundLabel, @FeeType, @FeePercent, @Remarks, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, InstrumentId = instrumentId, req.EffectiveDate, req.FundId, FundLabel = label, FeeType = feeType, req.FeePercent, Remarks = req.Remarks?.Trim(), User = user }, scope.Transaction, cancellationToken: ct));

        var dto = await scope.Connection.QueryFirstAsync<MiInstrumentFeeSetupDto>(new CommandDefinition("SELECT Id, InstrumentId, EffectiveDate, FundId, FundLabel, FeeType, FeePercent, Remarks, CreatedAt, CreatedBy FROM dbo.MI_InstrumentFeeSetups WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteFeeSetupAsync(Guid instrumentId, Guid feeId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var affected = await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_InstrumentFeeSetups SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User
            WHERE Id = @FeeId AND InstrumentId = @InstrumentId AND IsDeleted = 0;
            """, new { FeeId = feeId, InstrumentId = instrumentId, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (affected == 0) throw new NotFoundException("Instrument Fee Setup not found.");
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Instruments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Instrument not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' instruments can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_Instruments SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiInstrumentDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Instruments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Instrument not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Instrument {m.Code} — {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Instruments WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Instrument not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Instrument {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static object BuildWriteParams(Guid id, string docNo, string code, Guid? holdingId, decimal lotInShare, UpsertMiInstrumentRequest req, string user) => new
    {
        Id = id, DocNo = docNo, Code = code, Name = req.Name.Trim(), ShortName = req.ShortName?.Trim(),
        req.InstrumentTypeId, ISIN = req.ISIN?.Trim().ToUpperInvariant(), req.MarketId, req.CurrencyId,
        BloombergCode = req.BloombergCode?.Trim(), BloombergISIN = req.BloombergISIN?.Trim(),
        BloombergSecId = req.BloombergSecId?.Trim(), BloombergUniqueId = req.BloombergUniqueId?.Trim(),
        req.IsAffiliated, CompanyTypeCode = req.CompanyTypeCode?.Trim(),
        req.IssuerId, HoldingId = holdingId, req.SubSectorId, req.IssueDate,
        CountryCode = req.CountryCode?.Trim().ToUpperInvariant(), Sedol = req.Sedol?.Trim().ToUpperInvariant(), LotInShare = lotInShare,
        req.MaturityDate, req.FirstCouponDate,
        InterestDaysType = req.InterestDaysType?.Trim(), InterestType = req.InterestType?.Trim(), InterestPaymentType = req.InterestPaymentType?.Trim(),
        req.InterestPercent, req.TaxExpensePercent, BondRating = req.BondRating?.Trim(), SukukType = req.SukukType?.Trim(), req.IsBondDefault,
        req.BankId, req.BankBranchId, DepositCategory = req.DepositCategory?.Trim(), DepositoType = req.DepositoType?.Trim(),
        ReksadanaType = req.ReksadanaType?.Trim(), req.RegulatorHaircut, BankAccountNo = req.BankAccountNo?.Trim(),
        req.DefaultPaymentDate, req.CounterpartId, Remarks = req.Remarks?.Trim(), User = user
    };

    private static async Task<(int GroupType, string? BondType, string CurrencyCode)> ResolveTypeAndCurrencyAsync(IDbConnection conn, IDbTransaction tx, Guid typeId, Guid currencyId, CancellationToken ct)
    {
        var t = await conn.QueryFirstOrDefaultAsync<(int GroupType, string? BondType)?>(new CommandDefinition("SELECT GroupType, BondType FROM dbo.MI_InstrumentTypes WHERE Id = @Id AND IsDeleted = 0;", new { Id = typeId }, tx, cancellationToken: ct))
            ?? throw new ValidationException("Selected Instrument Type does not exist.");
        var cur = await conn.QueryFirstOrDefaultAsync<string?>(new CommandDefinition("SELECT Code FROM dbo.MI_Currencies WHERE Id = @Id AND IsDeleted = 0;", new { Id = currencyId }, tx, cancellationToken: ct))
            ?? throw new ValidationException("Selected Currency does not exist.");
        return (t.GroupType, t.BondType, cur);
    }

    private static async Task<Guid?> ResolveIssuerHoldingAsync(IDbConnection conn, IDbTransaction tx, Guid? issuerId, CancellationToken ct)
    {
        if (!issuerId.HasValue) return null;
        return await conn.QueryFirstOrDefaultAsync<Guid?>(new CommandDefinition("SELECT HoldingId FROM dbo.MI_Issuers WHERE Id = @Id AND IsDeleted = 0;", new { Id = issuerId.Value }, tx, cancellationToken: ct));
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var cnt = await conn.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Instruments WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND (@ExcludeId IS NULL OR Id <> @ExcludeId);", new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (cnt > 0) throw new ConflictException($"Instrument code '{code}' already exists in an active record.");
    }

    private static async Task<Dictionary<Guid, IReadOnlyList<MiInstrumentFeeSetupDto>>> LoadFeeSetupsMapAsync(IDbConnection conn, IDbTransaction? tx, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var rows = (await conn.QueryAsync<MiInstrumentFeeSetupDto>(new CommandDefinition("""
            SELECT Id, InstrumentId, EffectiveDate, FundId, FundLabel, FeeType, FeePercent, Remarks, CreatedAt, CreatedBy
            FROM dbo.MI_InstrumentFeeSetups
            WHERE IsDeleted = 0 AND InstrumentId IN @Ids
            ORDER BY EffectiveDate DESC, CreatedAt DESC;
            """, new { Ids = ids }, tx, cancellationToken: ct))).ToList();
        return rows.GroupBy(x => x.InstrumentId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiInstrumentFeeSetupDto>)g.ToList());
    }

    private async Task<MiInstrumentDto> LoadDtoAsync(IDbConnection conn, IDbTransaction? tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<InstrumentRow>(new CommandDefinition("""
            SELECT i.*,
                   it.Code AS InstrumentTypeCode, it.Name AS InstrumentTypeName, it.GroupType, it.BondType,
                   m.Code AS MarketCode, c.Code AS CurrencyCode,
                   iss.Code AS IssuerCode, iss.Name AS IssuerName, h.Code AS HoldingCode,
                   ss.Code AS SubSectorCode, ss.Name AS SubSectorName, s.Code AS SectorCode,
                   b.Code AS BankCode, b.Name AS BankName, bb.Code AS BankBranchCode, cp.Code AS CounterpartCode,
                   (SELECT COUNT(1) FROM dbo.MI_InstrumentFeeSetups f WHERE f.InstrumentId = i.Id AND f.IsDeleted = 0) AS FeeSetupCount
            FROM dbo.MI_Instruments i
            INNER JOIN dbo.MI_InstrumentTypes it ON it.Id = i.InstrumentTypeId
            INNER JOIN dbo.MI_Currencies c ON c.Id = i.CurrencyId
            LEFT JOIN dbo.MI_Markets m ON m.Id = i.MarketId
            LEFT JOIN dbo.MI_Issuers iss ON iss.Id = i.IssuerId
            LEFT JOIN dbo.MI_Holdings h ON h.Id = i.HoldingId
            LEFT JOIN dbo.MI_SubSectors ss ON ss.Id = i.SubSectorId
            LEFT JOIN dbo.MI_Sectors s ON s.Id = ss.SectorId
            LEFT JOIN dbo.MI_Banks b ON b.Id = i.BankId
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = i.BankBranchId
            LEFT JOIN dbo.MI_Counterparts cp ON cp.Id = i.CounterpartId
            WHERE i.Id = @Id AND i.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Instrument not found.");

        var fees = (await LoadFeeSetupsMapAsync(conn, tx, [id], ct)).GetValueOrDefault(id) ?? [];
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, fees, canApp);
    }

    private static MiInstrumentDto MapRow(InstrumentRow r, IReadOnlyList<MiInstrumentFeeSetupDto> fees, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.ShortName,
        r.InstrumentTypeId, r.InstrumentTypeCode, r.InstrumentTypeName, r.GroupType, r.BondType,
        r.ISIN, r.MarketId, r.MarketCode, r.CurrencyId, r.CurrencyCode,
        r.BloombergCode, r.BloombergISIN, r.BloombergSecId, r.BloombergUniqueId, r.IsAffiliated, r.CompanyTypeCode,
        r.IssuerId, r.IssuerCode, r.IssuerName, r.HoldingId, r.HoldingCode,
        r.SubSectorId, r.SubSectorCode, r.SubSectorName, r.SectorCode,
        r.IssueDate, r.CountryCode, r.Sedol, r.LotInShare,
        r.MaturityDate, r.FirstCouponDate, r.InterestDaysType, r.InterestType, r.InterestPaymentType,
        r.InterestPercent, r.TaxExpensePercent, r.BondRating, r.SukukType, r.IsBondDefault,
        r.BankId, r.BankCode, r.BankName, r.BankBranchId, r.BankBranchCode, r.DepositCategory, r.DepositoType,
        r.ReksadanaType, r.RegulatorHaircut, r.BankAccountNo, r.DefaultPaymentDate, r.CounterpartId, r.CounterpartCode,
        r.Remarks, r.FeeSetupCount, fees,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class InstrumentRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? ShortName { get; set; }
        public Guid InstrumentTypeId { get; set; }
        public string InstrumentTypeCode { get; set; } = string.Empty;
        public string InstrumentTypeName { get; set; } = string.Empty;
        public int GroupType { get; set; }
        public string? BondType { get; set; }
        public string? ISIN { get; set; }
        public Guid? MarketId { get; set; }
        public string? MarketCode { get; set; }
        public Guid CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string? BloombergCode { get; set; }
        public string? BloombergISIN { get; set; }
        public string? BloombergSecId { get; set; }
        public string? BloombergUniqueId { get; set; }
        public bool IsAffiliated { get; set; }
        public string? CompanyTypeCode { get; set; }
        public Guid? IssuerId { get; set; }
        public string? IssuerCode { get; set; }
        public string? IssuerName { get; set; }
        public Guid? HoldingId { get; set; }
        public string? HoldingCode { get; set; }
        public Guid? SubSectorId { get; set; }
        public string? SubSectorCode { get; set; }
        public string? SubSectorName { get; set; }
        public string? SectorCode { get; set; }
        public DateOnly? IssueDate { get; set; }
        public string? CountryCode { get; set; }
        public string? Sedol { get; set; }
        public decimal LotInShare { get; set; }
        public DateOnly? MaturityDate { get; set; }
        public DateOnly? FirstCouponDate { get; set; }
        public string? InterestDaysType { get; set; }
        public string? InterestType { get; set; }
        public string? InterestPaymentType { get; set; }
        public decimal InterestPercent { get; set; }
        public decimal TaxExpensePercent { get; set; }
        public string? BondRating { get; set; }
        public string? SukukType { get; set; }
        public bool IsBondDefault { get; set; }
        public Guid? BankId { get; set; }
        public string? BankCode { get; set; }
        public string? BankName { get; set; }
        public Guid? BankBranchId { get; set; }
        public string? BankBranchCode { get; set; }
        public string? DepositCategory { get; set; }
        public string? DepositoType { get; set; }
        public string? ReksadanaType { get; set; }
        public decimal RegulatorHaircut { get; set; }
        public string? BankAccountNo { get; set; }
        public byte? DefaultPaymentDate { get; set; }
        public Guid? CounterpartId { get; set; }
        public string? CounterpartCode { get; set; }
        public string? Remarks { get; set; }
        public int FeeSetupCount { get; set; }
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
// 4. Instrument Universe Repository (MI_Universes + MI_UniverseItems)
// =============================================================================
public sealed class MiUniverseRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Universes";
    public const string MenuCode = "MI_INSTRUMENT_UNIVERSES";

    public async Task<MiListResultDto<MiUniverseDto>> GetListAsync(
        ApprovalStatus? status, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "u.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND u.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (u.Code LIKE @Search OR u.Name LIKE @Search OR u.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Universes u WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<UniverseRow>(new CommandDefinition($"""
            SELECT u.*, (SELECT COUNT(1) FROM dbo.MI_UniverseItems ui WHERE ui.UniverseId = u.Id AND ui.IsDeleted = 0) AS ItemCount
            FROM dbo.MI_Universes u WHERE {where}
            ORDER BY u.Code ASC OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var itemMap = await LoadItemsMapAsync(conn, null, rows.Select(r => r.Id).ToList(), ct);
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiUniverseDto>(
            new PagedResponse<MiUniverseDto>
            {
                Items = rows.Select(r => MapRow(r, itemMap.GetValueOrDefault(r.Id) ?? [], r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
                Page = p, PageSize = ps, TotalCount = total
            },
            counts, reqApp, stepCnt);
    }

    public async Task<MiUniverseDto> CreateAsync(UpsertMiUniverseRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Universe Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Universe Name is required.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Universes WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code;", new { Code = code }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Universe code '{code}' already exists.");

        var docNo = await sequenceService.NextAsync("MI_UNIV", "UNV", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Universes (Id, DocumentNumber, Code, Name, Description, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @Code, @Name, @Description, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, Code = code, Name = req.Name.Trim(), Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Universe {code} — {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiUniverseDto> UpdateAsync(Guid id, UpsertMiUniverseRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Universe Code is required.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Universe Name is required.");
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Universes WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Universe not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' universes can be edited.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Universes WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND Id <> @Id;", new { Code = code, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException($"Universe code '{code}' already exists.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Universes SET Code = @Code, Name = @Name, Description = @Description, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, Code = code, Name = req.Name.Trim(), Description = req.Description?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiUniverseItemDto> AddItemAsync(Guid universeId, UpsertMiUniverseItemRequest req, CancellationToken ct = default)
    {
        if (!req.InstrumentId.HasValue && !req.BankId.HasValue)
            throw new ValidationException("Either Instrument or Bank must be selected for a Universe item.");
        if (req.BankLimit < 0) throw new ValidationException("Bank Limit cannot be negative.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var exists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Universes WHERE Id = @Id AND IsDeleted = 0;", new { Id = universeId }, scope.Transaction, cancellationToken: ct));
        if (exists == 0) throw new NotFoundException("Universe not found.");

        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_UniverseItems (Id, UniverseId, InstrumentTypeId, InstrumentId, BankId, IssuerId, ValueDate, BankLimit, Remarks, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @UniverseId, @InstrumentTypeId, @InstrumentId, @BankId, @IssuerId, @ValueDate, @BankLimit, @Remarks, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, UniverseId = universeId, req.InstrumentTypeId, req.InstrumentId, req.BankId, req.IssuerId, req.ValueDate, req.BankLimit, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var item = await scope.Connection.QueryFirstAsync<MiUniverseItemDto>(new CommandDefinition("""
            SELECT ui.Id, ui.UniverseId, ui.InstrumentTypeId, it.Code AS InstrumentTypeCode,
                   ui.InstrumentId, i.Code AS InstrumentCode, i.Name AS InstrumentName,
                   ui.BankId, b.Code AS BankCode, b.Name AS BankName,
                   ui.IssuerId, iss.Code AS IssuerCode,
                   ui.ValueDate, ui.BankLimit, ui.Remarks, ui.CreatedAt, ui.CreatedBy
            FROM dbo.MI_UniverseItems ui
            LEFT JOIN dbo.MI_InstrumentTypes it ON it.Id = ui.InstrumentTypeId
            LEFT JOIN dbo.MI_Instruments i ON i.Id = ui.InstrumentId
            LEFT JOIN dbo.MI_Banks b ON b.Id = ui.BankId
            LEFT JOIN dbo.MI_Issuers iss ON iss.Id = ui.IssuerId
            WHERE ui.Id = @Id;
            """, new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return item;
    }

    public async Task<bool> DeleteItemAsync(Guid universeId, Guid itemId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var affected = await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_UniverseItems SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User
            WHERE Id = @ItemId AND UniverseId = @UniverseId AND IsDeleted = 0;
            """, new { ItemId = itemId, UniverseId = universeId, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (affected == 0) throw new NotFoundException("Universe item not found.");
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Universes WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Universe not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' universes can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_Universes SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiUniverseDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Universes WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Universe not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Universe {m.Code} — {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Universes WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Universe not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Universe {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static async Task<Dictionary<Guid, IReadOnlyList<MiUniverseItemDto>>> LoadItemsMapAsync(IDbConnection conn, IDbTransaction? tx, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var rows = (await conn.QueryAsync<MiUniverseItemDto>(new CommandDefinition("""
            SELECT ui.Id, ui.UniverseId, ui.InstrumentTypeId, it.Code AS InstrumentTypeCode,
                   ui.InstrumentId, i.Code AS InstrumentCode, i.Name AS InstrumentName,
                   ui.BankId, b.Code AS BankCode, b.Name AS BankName,
                   ui.IssuerId, iss.Code AS IssuerCode,
                   ui.ValueDate, ui.BankLimit, ui.Remarks, ui.CreatedAt, ui.CreatedBy
            FROM dbo.MI_UniverseItems ui
            LEFT JOIN dbo.MI_InstrumentTypes it ON it.Id = ui.InstrumentTypeId
            LEFT JOIN dbo.MI_Instruments i ON i.Id = ui.InstrumentId
            LEFT JOIN dbo.MI_Banks b ON b.Id = ui.BankId
            LEFT JOIN dbo.MI_Issuers iss ON iss.Id = ui.IssuerId
            WHERE ui.IsDeleted = 0 AND ui.UniverseId IN @Ids
            ORDER BY ui.ValueDate DESC, ui.CreatedAt DESC;
            """, new { Ids = ids }, tx, cancellationToken: ct))).ToList();
        return rows.GroupBy(x => x.UniverseId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiUniverseItemDto>)g.ToList());
    }

    private async Task<MiUniverseDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<UniverseRow>(new CommandDefinition("""
            SELECT u.*, (SELECT COUNT(1) FROM dbo.MI_UniverseItems ui WHERE ui.UniverseId = u.Id AND ui.IsDeleted = 0) AS ItemCount
            FROM dbo.MI_Universes u WHERE u.Id = @Id AND u.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Universe not found.");
        var items = (await LoadItemsMapAsync(conn, tx, [id], ct)).GetValueOrDefault(id) ?? [];
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, items, canApp);
    }

    private static MiUniverseDto MapRow(UniverseRow r, IReadOnlyList<MiUniverseItemDto> items, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.Description, r.ItemCount, items,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class UniverseRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int ItemCount { get; set; }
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
// 5. Instrument Syariah / DES Repository (MI_InstrumentSyariahs + Excel Import)
// =============================================================================
public sealed class MiInstrumentSyariahRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_InstrumentSyariahs";
    public const string MenuCode = "MI_INSTRUMENT_SYARIAH";

    public async Task<MiListResultDto<MiInstrumentSyariahDto>> GetListAsync(
        ApprovalStatus? status, DateOnly? effectiveDate, Guid? instrumentId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "s.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND s.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (effectiveDate.HasValue) { where += " AND s.EffectiveDate = @EffectiveDate"; param.Add("EffectiveDate", effectiveDate.Value); }
        if (instrumentId.HasValue) { where += " AND s.InstrumentId = @InstrumentId"; param.Add("InstrumentId", instrumentId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (i.Code LIKE @Search OR i.Name LIKE @Search OR s.SourceReference LIKE @Search OR s.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_InstrumentSyariahs s INNER JOIN dbo.MI_Instruments i ON i.Id = s.InstrumentId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<SyariahRow>(new CommandDefinition($"""
            SELECT s.*, i.Code AS InstrumentCode, i.Name AS InstrumentName, it.Code AS InstrumentTypeCode
            FROM dbo.MI_InstrumentSyariahs s
            INNER JOIN dbo.MI_Instruments i ON i.Id = s.InstrumentId
            INNER JOIN dbo.MI_InstrumentTypes it ON it.Id = i.InstrumentTypeId
            WHERE {where}
            ORDER BY s.EffectiveDate DESC, i.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiInstrumentSyariahDto>(
            new PagedResponse<MiInstrumentSyariahDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiInstrumentSyariahDto> CreateAsync(UpsertMiInstrumentSyariahRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_InstrumentSyariahs WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND EffectiveDate = @Date AND InstrumentId = @InstId;", new { Date = req.EffectiveDate, InstId = req.InstrumentId }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("An active DES Syariah entry already exists for this instrument and effective date.");

        var docNo = await sequenceService.NextAsync("MI_SYR", "SYR", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_InstrumentSyariahs (Id, DocumentNumber, EffectiveDate, InstrumentId, SourceReference, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @EffectiveDate, @InstrumentId, @SourceReference, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.EffectiveDate, req.InstrumentId, SourceReference = req.SourceReference?.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"DES Syariah {req.EffectiveDate:yyyy-MM-dd}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiInstrumentSyariahDto> UpdateAsync(Guid id, UpsertMiInstrumentSyariahRequest req, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_InstrumentSyariahs WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Instrument Syariah record not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' DES Syariah records can be edited.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_InstrumentSyariahs WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND EffectiveDate = @Date AND InstrumentId = @InstId AND Id <> @Id;", new { Date = req.EffectiveDate, InstId = req.InstrumentId, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("Duplicate active DES Syariah entry for this date and instrument.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_InstrumentSyariahs SET EffectiveDate = @EffectiveDate, InstrumentId = @InstrumentId, SourceReference = @SourceReference, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.EffectiveDate, req.InstrumentId, SourceReference = req.SourceReference?.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_InstrumentSyariahs WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Instrument Syariah record not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' records can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_InstrumentSyariahs SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiInstrumentSyariahDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly EffectiveDate, string Code)>(new CommandDefinition("SELECT s.DocumentNumber, s.EffectiveDate, i.Code FROM dbo.MI_InstrumentSyariahs s INNER JOIN dbo.MI_Instruments i ON i.Id = s.InstrumentId WHERE s.Id = @Id AND s.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Instrument Syariah record not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"DES {m.Code} ({m.EffectiveDate:yyyy-MM-dd})", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, DateOnly EffectiveDate, string Code)>(new CommandDefinition("SELECT s.DocumentNumber, s.EffectiveDate, i.Code FROM dbo.MI_InstrumentSyariahs s INNER JOIN dbo.MI_Instruments i ON i.Id = s.InstrumentId WHERE s.Id = @Id AND s.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Record not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"DES {m.Code} ({m.EffectiveDate:yyyy-MM-dd})", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    public byte[] BuildImportTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("DES_Syariah");
        ws.Cell(1, 1).Value = "EffectiveDate";
        ws.Cell(1, 2).Value = "InstrumentCode";
        ws.Cell(1, 3).Value = "SourceReference";
        ws.Cell(1, 4).Value = "Remarks";
        ws.Row(1).Style.Font.Bold = true;
        ws.Cell(2, 1).Value = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ws.Cell(2, 2).Value = "BBCA";
        ws.Cell(2, 3).Value = "OJK DES Periode I";
        ws.Cell(2, 4).Value = "Sample row";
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
            var sourceRef = row.Cell(3).GetString().Trim();
            var remarks = row.Cell(4).GetString().Trim();
            if (string.IsNullOrWhiteSpace(dateStr) && string.IsNullOrWhiteSpace(code)) continue;

            if (!DateOnly.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var effDate))
            {
                errors.Add($"Row {rNum}: Invalid EffectiveDate '{dateStr}'.");
                continue;
            }
            if (!instMap.TryGetValue(code, out var instId))
            {
                errors.Add($"Row {rNum}: Instrument '{code}' not found.");
                continue;
            }
            try
            {
                await CreateAsync(new UpsertMiInstrumentSyariahRequest(effDate, instId, sourceRef, remarks, submitImmediately), ct);
                imported++;
            }
            catch (Exception ex) { errors.Add($"Row {rNum}: {ex.Message}"); }
        }
        return new MiSimpleImportResultDto(rows.Count, imported, errors.Count, errors);
    }

    private async Task<MiInstrumentSyariahDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<SyariahRow>(new CommandDefinition("""
            SELECT s.*, i.Code AS InstrumentCode, i.Name AS InstrumentName, it.Code AS InstrumentTypeCode
            FROM dbo.MI_InstrumentSyariahs s
            INNER JOIN dbo.MI_Instruments i ON i.Id = s.InstrumentId
            INNER JOIN dbo.MI_InstrumentTypes it ON it.Id = i.InstrumentTypeId
            WHERE s.Id = @Id AND s.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Instrument Syariah record not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiInstrumentSyariahDto MapRow(SyariahRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.EffectiveDate, r.InstrumentId, r.InstrumentCode, r.InstrumentName, r.InstrumentTypeCode,
        r.SourceReference, r.Remarks, (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class SyariahRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly EffectiveDate { get; set; }
        public Guid InstrumentId { get; set; }
        public string InstrumentCode { get; set; } = string.Empty;
        public string InstrumentName { get; set; } = string.Empty;
        public string InstrumentTypeCode { get; set; } = string.Empty;
        public string? SourceReference { get; set; }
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
// 6. Bond Rating Repository (MI_BondRatings + Excel Import)
// =============================================================================
public sealed class MiBondRatingRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_BondRatings";
    public const string MenuCode = "MI_BOND_RATINGS";

    public async Task<MiListResultDto<MiBondRatingDto>> GetListAsync(
        ApprovalStatus? status, Guid? instrumentId, string? sourceFrom, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "r.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND r.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (instrumentId.HasValue) { where += " AND r.InstrumentId = @InstrumentId"; param.Add("InstrumentId", instrumentId.Value); }
        if (!string.IsNullOrWhiteSpace(sourceFrom)) { where += " AND r.SourceFrom = @SourceFrom"; param.Add("SourceFrom", sourceFrom.Trim()); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (i.Code LIKE @Search OR i.Name LIKE @Search OR r.Rating LIKE @Search OR r.SourceFrom LIKE @Search OR r.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_BondRatings r INNER JOIN dbo.MI_Instruments i ON i.Id = r.InstrumentId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<BondRatingRow>(new CommandDefinition($"""
            SELECT r.*, i.Code AS InstrumentCode, i.Name AS InstrumentName
            FROM dbo.MI_BondRatings r
            INNER JOIN dbo.MI_Instruments i ON i.Id = r.InstrumentId
            WHERE {where}
            ORDER BY r.EffectiveDate DESC, i.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiBondRatingDto>(
            new PagedResponse<MiBondRatingDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiBondRatingDto> CreateAsync(UpsertMiBondRatingRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.SourceFrom)) throw new ValidationException("Rating Agency (SourceFrom) is required.");
        if (string.IsNullOrWhiteSpace(req.Rating)) throw new ValidationException("Rating is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_BRT", "BRT", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_BondRatings (Id, DocumentNumber, EffectiveDate, InstrumentId, SourceFrom, Rating, Outlook, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @EffectiveDate, @InstrumentId, @SourceFrom, @Rating, @Outlook, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.EffectiveDate, req.InstrumentId, SourceFrom = req.SourceFrom.Trim().ToUpperInvariant(), Rating = req.Rating.Trim(), Outlook = req.Outlook?.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Bond Rating {req.Rating.Trim()} ({req.SourceFrom.Trim()})", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBondRatingDto> UpdateAsync(Guid id, UpsertMiBondRatingRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.SourceFrom)) throw new ValidationException("Rating Agency (SourceFrom) is required.");
        if (string.IsNullOrWhiteSpace(req.Rating)) throw new ValidationException("Rating is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BondRatings WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Bond Rating record not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' bond ratings can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_BondRatings SET EffectiveDate = @EffectiveDate, InstrumentId = @InstrumentId, SourceFrom = @SourceFrom, Rating = @Rating, Outlook = @Outlook, Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User WHERE Id = @Id;
            """, new { Id = id, req.EffectiveDate, req.InstrumentId, SourceFrom = req.SourceFrom.Trim().ToUpperInvariant(), Rating = req.Rating.Trim(), Outlook = req.Outlook?.Trim(), Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BondRatings WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Bond Rating record not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' bond ratings can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_BondRatings SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiBondRatingDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Rating)>(new CommandDefinition("SELECT r.DocumentNumber, i.Code, r.Rating FROM dbo.MI_BondRatings r INNER JOIN dbo.MI_Instruments i ON i.Id = r.InstrumentId WHERE r.Id = @Id AND r.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Bond Rating not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Bond Rating {m.Code} -> {m.Rating}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Rating)>(new CommandDefinition("SELECT r.DocumentNumber, i.Code, r.Rating FROM dbo.MI_BondRatings r INNER JOIN dbo.MI_Instruments i ON i.Id = r.InstrumentId WHERE r.Id = @Id AND r.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Bond Rating not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Bond Rating {m.Code} -> {m.Rating}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    public byte[] BuildImportTemplate()
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("BondRatings");
        ws.Cell(1, 1).Value = "EffectiveDate";
        ws.Cell(1, 2).Value = "InstrumentCode";
        ws.Cell(1, 3).Value = "SourceFrom";
        ws.Cell(1, 4).Value = "Rating";
        ws.Cell(1, 5).Value = "Outlook";
        ws.Cell(1, 6).Value = "Remarks";
        ws.Row(1).Style.Font.Bold = true;
        ws.Cell(2, 1).Value = DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        ws.Cell(2, 2).Value = "FR0100";
        ws.Cell(2, 3).Value = "PEFINDO";
        ws.Cell(2, 4).Value = "idAAA";
        ws.Cell(2, 5).Value = "Stable";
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
            var source = row.Cell(3).GetString().Trim();
            var rating = row.Cell(4).GetString().Trim();
            var outlook = row.Cell(5).GetString().Trim();
            var remarks = row.Cell(6).GetString().Trim();
            if (string.IsNullOrWhiteSpace(dateStr) && string.IsNullOrWhiteSpace(code)) continue;

            if (!DateOnly.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.None, out var effDate))
            { errors.Add($"Row {rNum}: Invalid EffectiveDate '{dateStr}'."); continue; }
            if (!instMap.TryGetValue(code, out var instId))
            { errors.Add($"Row {rNum}: Instrument '{code}' not found."); continue; }
            try
            {
                await CreateAsync(new UpsertMiBondRatingRequest(effDate, instId, source, rating, outlook, remarks, submitImmediately), ct);
                imported++;
            }
            catch (Exception ex) { errors.Add($"Row {rNum}: {ex.Message}"); }
        }
        return new MiSimpleImportResultDto(rows.Count, imported, errors.Count, errors);
    }

    private async Task<MiBondRatingDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<BondRatingRow>(new CommandDefinition("""
            SELECT r.*, i.Code AS InstrumentCode, i.Name AS InstrumentName
            FROM dbo.MI_BondRatings r INNER JOIN dbo.MI_Instruments i ON i.Id = r.InstrumentId
            WHERE r.Id = @Id AND r.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Bond Rating not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiBondRatingDto MapRow(BondRatingRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.EffectiveDate, r.InstrumentId, r.InstrumentCode, r.InstrumentName, r.SourceFrom, r.Rating, r.Outlook, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class BondRatingRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly EffectiveDate { get; set; }
        public Guid InstrumentId { get; set; }
        public string InstrumentCode { get; set; } = string.Empty;
        public string InstrumentName { get; set; } = string.Empty;
        public string SourceFrom { get; set; } = string.Empty;
        public string Rating { get; set; } = string.Empty;
        public string? Outlook { get; set; }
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
