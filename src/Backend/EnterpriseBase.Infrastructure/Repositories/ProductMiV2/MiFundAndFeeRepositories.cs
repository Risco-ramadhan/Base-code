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
// 0. Unified Lookups Repository for Sub 4 (Fund & Selling Agent)
// =============================================================================
public sealed class MiFundAgentLookupRepository(ISqlConnectionFactory connectionFactory)
{
    public async Task<IReadOnlyList<MiLookupOptionDto>> GetApprovedFundsAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var rows = await conn.QueryAsync<MiLookupOptionDto>(new CommandDefinition("""
            SELECT Id, Code, Name, FundCategoryCode AS Extra
            FROM dbo.MI_Funds
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;
            """, cancellationToken: ct));
        return rows.ToList();
    }

    public async Task<MiFundAgentLookupsDto> GetLookupsAsync(CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);

        const string sql = """
            SELECT Id, Code, Name, Symbol AS Extra
            FROM dbo.MI_Currencies
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY IsBaseCurrency DESC, Code ASC;

            SELECT bb.Id, bb.Code, bb.Name, b.Code AS Extra
            FROM dbo.MI_BankBranches bb
            INNER JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE bb.IsDeleted = 0 AND bb.ApprovalStatus = 2 AND bb.IsEnabled = 1 AND bb.BranchType = N'Custodian'
            ORDER BY bb.Code ASC;

            SELECT bb.Id, bb.Code, bb.Name, b.Code + N' • ' + bb.BranchType AS Extra
            FROM dbo.MI_BankBranches bb
            INNER JOIN dbo.MI_Banks b ON b.Id = bb.BankId
            WHERE bb.IsDeleted = 0 AND bb.ApprovalStatus = 2 AND bb.IsEnabled = 1
            ORDER BY b.Code ASC, bb.Code ASC;

            SELECT Id, Code, Name, CounterpartType AS Extra
            FROM dbo.MI_Counterparts
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT Id, Code, Name, CAST(NULL AS NVARCHAR(200)) AS Extra
            FROM dbo.MI_Departments
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT Id, Code, Name, Provider AS Extra
            FROM dbo.MI_Indices
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT Id, Code, Name, FundCategoryCode AS Extra
            FROM dbo.MI_Funds
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Code ASC;

            SELECT Id, Code, Name, TypeCode + N' • L' + CAST(HierarchyLevel AS NVARCHAR(10)) AS Extra
            FROM dbo.MI_Agents
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
            ORDER BY Depth ASC, Code ASC;

            SELECT Id, Code, Name, TypeCode AS Extra
            FROM dbo.MI_Agents
            WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND IsGroup = 1
            ORDER BY Depth ASC, Code ASC;

            SELECT CategoryCode, Code, DescOne AS Label, SubType
            FROM dbo.MI_MasterValues
            WHERE IsDeleted = 0 AND ApprovalStatus = 2
              AND CategoryCode IN (
                  N'FundCategory', N'FundType', N'FundTypeInternal', N'MFeeMethod',
                  N'SharingFeeCalculation', N'ClosePriceMethodIBPA', N'UnitRegistryAccountType',
                  N'AgentFeeTrxType', N'AgentFeeType', N'BusinessTypeAgent', N'SDIClientType',
                  N'CustodiFeeSetupType', N'AccruedInterestCalculation', N'RoundingMode', N'FundFeeType'
              )
            ORDER BY CategoryCode ASC, Priority ASC, Code ASC;
            """;

        await using var multi = await conn.QueryMultipleAsync(new CommandDefinition(sql, cancellationToken: ct));

        var currencies = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var custodianBranches = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var bankBranches = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var counterparts = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var departments = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var indices = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var funds = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var agents = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var groupAgents = (await multi.ReadAsync<MiLookupOptionDto>()).ToList();
        var mvRows = (await multi.ReadAsync<(string CategoryCode, string Code, string Label, string? SubType)>()).ToList();

        var mvDict = mvRows
            .GroupBy(x => x.CategoryCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<MiMasterValueOptionDto>)g.Select(x => new MiMasterValueOptionDto(x.Code, x.Label, x.SubType)).ToList(),
                StringComparer.OrdinalIgnoreCase);

        return new MiFundAgentLookupsDto(
            currencies, custodianBranches, bankBranches, counterparts, departments,
            indices, funds, agents, groupAgents, mvDict);
    }
}

// =============================================================================
// 1. Fund Repository (MI_Funds + Copy Fund + Mature Fund Check)
// =============================================================================
public sealed class MiFundRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_Funds";
    public const string MenuCode = "MI_FUNDS";

    public static void ValidateRequest(UpsertMiFundRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Fund Code is required.");
        if (req.Code.Trim().Length > 80) throw new ValidationException("Fund Code cannot exceed 80 characters.");
        if (string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Fund Name is required.");
        if (string.IsNullOrWhiteSpace(req.FundTypeCode)) throw new ValidationException("Fund Type is required.");
        if (string.IsNullOrWhiteSpace(req.FundCategoryCode)) throw new ValidationException("Fund Category is required.");
        if (req.MaturityDate.HasValue && req.MaturityDate.Value < req.EffectiveDate)
            throw new ValidationException("Maturity Date cannot be earlier than Effective Date.");
        if (req.SubscriptionFeePercent is < 0 or > 100 || req.RedemptionFeePercent is < 0 or > 100 || req.SwitchingFeePercent is < 0 or > 100)
            throw new ValidationException("Fee percentages must be between 0% and 100%.");
        if (req.MaxRedemptPerDay is < 0 or > 100 || req.MaxSwitchingPerDay is < 0 or > 100)
            throw new ValidationException("Max Redemption / Switching Per Day (%) must be between 0% and 100%.");
        if (req.MinSubs < 0 || req.SubsequentAmount < 0 || req.MinBalRedsAmt < 0 || req.MinBalSwitchAmt < 0 || req.MinBalSwitchToAmt < 0)
            throw new ValidationException("Minimum transaction amounts cannot be negative.");
        if (string.Equals(req.FundTypeInternalCode, "KPD", StringComparison.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(req.KpdNoContract))
                throw new ValidationException("KPD Contract Number is required when Internal Fund Type is KPD.");
            if (req.KpdDateFromContract.HasValue && req.KpdDateToContract.HasValue && req.KpdDateToContract.Value < req.KpdDateFromContract.Value)
                throw new ValidationException("KPD Contract Date To cannot be earlier than Date From.");
        }
    }

    public async Task<MiListResultDto<MiFundDto>> GetListAsync(
        ApprovalStatus? status, string? categoryCode, string? internalTypeCode, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "f.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND f.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (!string.IsNullOrWhiteSpace(categoryCode)) { where += " AND f.FundCategoryCode = @CategoryCode"; param.Add("CategoryCode", categoryCode.Trim()); }
        if (!string.IsNullOrWhiteSpace(internalTypeCode)) { where += " AND f.FundTypeInternalCode = @InternalTypeCode"; param.Add("InternalTypeCode", internalTypeCode.Trim()); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (f.Code LIKE @Search OR f.Name LIKE @Search OR f.SinvestCode LIKE @Search OR f.Isin LIKE @Search OR f.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_Funds f WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<FundRow>(new CommandDefinition($"""
            SELECT f.*,
                   c.Code AS CurrencyCode,
                   bb.Code AS BankBranchCode, bb.Name AS BankBranchName,
                   cp.Code AS CounterpartCode,
                   (SELECT COUNT(1) FROM dbo.MI_FundCashRefs fcr WHERE fcr.FundId = f.Id AND fcr.IsDeleted = 0) AS CashRefCount
            FROM dbo.MI_Funds f
            INNER JOIN dbo.MI_Currencies c ON c.Id = f.CurrencyId
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = f.BankBranchId
            LEFT JOIN dbo.MI_Counterparts cp ON cp.Id = f.CounterpartId
            WHERE {where}
            ORDER BY f.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiFundDto>(
            new PagedResponse<MiFundDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<IReadOnlyList<MatureFundItemDto>> GetMatureFundsAsync(DateOnly asOfDate, CancellationToken ct = default)
    {
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync<(Guid Id, string Code, string Name, string FundCategoryCode, DateOnly MaturityDate)>(new CommandDefinition("""
            SELECT Id, Code, Name, FundCategoryCode, MaturityDate
            FROM dbo.MI_Funds
            WHERE IsDeleted = 0 AND ApprovalStatus = 2 AND MaturityDate IS NOT NULL AND MaturityDate <= @AsOfDate
            ORDER BY MaturityDate ASC, Code ASC;
            """, new { AsOfDate = asOfDate }, cancellationToken: ct))).ToList();

        return rows.Select(r => new MatureFundItemDto(
            r.Id, r.Code, r.Name, r.FundCategoryCode, r.MaturityDate, r.MaturityDate.DayNumber - asOfDate.DayNumber)).ToList();
    }

    public async Task<MiFundDto> CreateAsync(UpsertMiFundRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, null, ct);

        var docNo = await sequenceService.NextAsync("MI_FUND", "FND", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Funds (
                Id, DocumentNumber, Code, Name, CurrencyId, FundTypeCode, FundCategoryCode, FundTypeInternalCode,
                BankBranchId, CounterpartId, EffectiveDate, IssueDate, MaturityDate, ClosingDate, OjkEffectiveLetterDate,
                Npwp, OjkLetter, MaxUnits, InitialNav, InternalCode, AccountingCode, BloombergCode, Isin, FundSid,
                SafekeepingAccountNo, NkpdName, SinvestCode, MFeeMethod, SharingFeeCalculation, DefaultPaymentDate,
                WhtDueDate, ClosePriceMethodIbpa, EntryApproveTimeCutoff,
                KpdNoContract, KpdDateFromContract, KpdDateToContract, KpdNoAdendum, KpdDateAdendum,
                NavRoundingMode, NavDecimalPlaces, UnitRoundingMode, UnitDecimalPlaces,
                SubscriptionFeePercent, RedemptionFeePercent, SwitchingFeePercent, RemainingBalanceUnit,
                MaxRedemptPerDay, MaxSwitchingPerDay, MinSubs, SubsequentAmount, MinBalRedsAmt, MinBalSwitchAmt, MinBalSwitchToAmt,
                BitNeedRecon, BitSinvestFee, BitInternalClosePrice, BitInvestmentHighRisk, BitNonWht, BitSyariahFund,
                BitDormantFund, BitAllowSwitching, BitExposureSwitchOut, BitPartialRedemption, Remarks,
                ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted
            ) VALUES (
                @Id, @DocNo, @Code, @Name, @CurrencyId, @FundTypeCode, @FundCategoryCode, @FundTypeInternalCode,
                @BankBranchId, @CounterpartId, @EffectiveDate, @IssueDate, @MaturityDate, @ClosingDate, @OjkEffectiveLetterDate,
                @Npwp, @OjkLetter, @MaxUnits, @InitialNav, @InternalCode, @AccountingCode, @BloombergCode, @Isin, @FundSid,
                @SafekeepingAccountNo, @NkpdName, @SinvestCode, @MFeeMethod, @SharingFeeCalculation, @DefaultPaymentDate,
                @WhtDueDate, @ClosePriceMethodIbpa, @EntryApproveTimeCutoff,
                @KpdNoContract, @KpdDateFromContract, @KpdDateToContract, @KpdNoAdendum, @KpdDateAdendum,
                @NavRoundingMode, @NavDecimalPlaces, @UnitRoundingMode, @UnitDecimalPlaces,
                @SubscriptionFeePercent, @RedemptionFeePercent, @SwitchingFeePercent, @RemainingBalanceUnit,
                @MaxRedemptPerDay, @MaxSwitchingPerDay, @MinSubs, @SubsequentAmount, @MinBalRedsAmt, @MinBalSwitchAmt, @MinBalSwitchToAmt,
                @BitNeedRecon, @BitSinvestFee, @BitInternalClosePrice, @BitInvestmentHighRisk, @BitNonWht, @BitSyariahFund,
                @BitDormantFund, @BitAllowSwitching, @BitExposureSwitchOut, @BitPartialRedemption, @Remarks,
                0, 0, 0, SYSUTCDATETIME(), @User, 0
            );
            """, BuildWriteParams(id, docNo, code, req, user), scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Fund {code} — {req.Name.Trim()}", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundDto> UpdateAsync(Guid id, UpsertMiFundRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        var code = req.Code.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Funds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Fund not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' funds can be edited.");
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, code, id, ct);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_Funds SET
                Code = @Code, Name = @Name, CurrencyId = @CurrencyId, FundTypeCode = @FundTypeCode,
                FundCategoryCode = @FundCategoryCode, FundTypeInternalCode = @FundTypeInternalCode,
                BankBranchId = @BankBranchId, CounterpartId = @CounterpartId, EffectiveDate = @EffectiveDate,
                IssueDate = @IssueDate, MaturityDate = @MaturityDate, ClosingDate = @ClosingDate,
                OjkEffectiveLetterDate = @OjkEffectiveLetterDate, Npwp = @Npwp, OjkLetter = @OjkLetter,
                MaxUnits = @MaxUnits, InitialNav = @InitialNav, InternalCode = @InternalCode, AccountingCode = @AccountingCode,
                BloombergCode = @BloombergCode, Isin = @Isin, FundSid = @FundSid, SafekeepingAccountNo = @SafekeepingAccountNo,
                NkpdName = @NkpdName, SinvestCode = @SinvestCode, MFeeMethod = @MFeeMethod, SharingFeeCalculation = @SharingFeeCalculation,
                DefaultPaymentDate = @DefaultPaymentDate, WhtDueDate = @WhtDueDate, ClosePriceMethodIbpa = @ClosePriceMethodIbpa,
                EntryApproveTimeCutoff = @EntryApproveTimeCutoff,
                KpdNoContract = @KpdNoContract, KpdDateFromContract = @KpdDateFromContract, KpdDateToContract = @KpdDateToContract,
                KpdNoAdendum = @KpdNoAdendum, KpdDateAdendum = @KpdDateAdendum,
                NavRoundingMode = @NavRoundingMode, NavDecimalPlaces = @NavDecimalPlaces,
                UnitRoundingMode = @UnitRoundingMode, UnitDecimalPlaces = @UnitDecimalPlaces,
                SubscriptionFeePercent = @SubscriptionFeePercent, RedemptionFeePercent = @RedemptionFeePercent,
                SwitchingFeePercent = @SwitchingFeePercent, RemainingBalanceUnit = @RemainingBalanceUnit,
                MaxRedemptPerDay = @MaxRedemptPerDay, MaxSwitchingPerDay = @MaxSwitchingPerDay,
                MinSubs = @MinSubs, SubsequentAmount = @SubsequentAmount, MinBalRedsAmt = @MinBalRedsAmt,
                MinBalSwitchAmt = @MinBalSwitchAmt, MinBalSwitchToAmt = @MinBalSwitchToAmt,
                BitNeedRecon = @BitNeedRecon, BitSinvestFee = @BitSinvestFee, BitInternalClosePrice = @BitInternalClosePrice,
                BitInvestmentHighRisk = @BitInvestmentHighRisk, BitNonWht = @BitNonWht, BitSyariahFund = @BitSyariahFund,
                BitDormantFund = @BitDormantFund, BitAllowSwitching = @BitAllowSwitching,
                BitExposureSwitchOut = @BitExposureSwitchOut, BitPartialRedemption = @BitPartialRedemption,
                Remarks = @Remarks, UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, BuildWriteParams(id, string.Empty, code, req, currentUser.Username ?? "system"), scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundDto> CopyAsync(Guid sourceId, CopyMiFundRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.NewCode)) throw new ValidationException("New Fund Code is required.");
        if (string.IsNullOrWhiteSpace(req.NewName)) throw new ValidationException("New Fund Name is required.");
        var newCode = req.NewCode.Trim().ToUpperInvariant();

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var exists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Funds WHERE Id = @Id AND IsDeleted = 0;", new { Id = sourceId }, scope.Transaction, cancellationToken: ct));
        if (exists == 0) throw new NotFoundException("Source Fund not found.");
        await EnsureUniqueCodeAsync(scope.Connection, scope.Transaction, newCode, null, ct);

        var docNo = await sequenceService.NextAsync("MI_FUND", "FND", scope.Connection, scope.Transaction, ct);
        var newId = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_Funds (
                Id, DocumentNumber, Code, Name, CurrencyId, FundTypeCode, FundCategoryCode, FundTypeInternalCode,
                BankBranchId, CounterpartId, EffectiveDate, IssueDate, MaturityDate, ClosingDate, OjkEffectiveLetterDate,
                Npwp, OjkLetter, MaxUnits, InitialNav, InternalCode, AccountingCode, BloombergCode, Isin, FundSid,
                SafekeepingAccountNo, NkpdName, SinvestCode, MFeeMethod, SharingFeeCalculation, DefaultPaymentDate,
                WhtDueDate, ClosePriceMethodIbpa, EntryApproveTimeCutoff,
                KpdNoContract, KpdDateFromContract, KpdDateToContract, KpdNoAdendum, KpdDateAdendum,
                NavRoundingMode, NavDecimalPlaces, UnitRoundingMode, UnitDecimalPlaces,
                SubscriptionFeePercent, RedemptionFeePercent, SwitchingFeePercent, RemainingBalanceUnit,
                MaxRedemptPerDay, MaxSwitchingPerDay, MinSubs, SubsequentAmount, MinBalRedsAmt, MinBalSwitchAmt, MinBalSwitchToAmt,
                BitNeedRecon, BitSinvestFee, BitInternalClosePrice, BitInvestmentHighRisk, BitNonWht, BitSyariahFund,
                BitDormantFund, BitAllowSwitching, BitExposureSwitchOut, BitPartialRedemption, Remarks,
                ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted
            )
            SELECT
                @NewId, @DocNo, @NewCode, @NewName, CurrencyId, COALESCE(@NewFundTypeCode, FundTypeCode), FundCategoryCode, FundTypeInternalCode,
                BankBranchId, CounterpartId, EffectiveDate, IssueDate, MaturityDate, ClosingDate, OjkEffectiveLetterDate,
                Npwp, OjkLetter, MaxUnits, InitialNav, NULL, NULL, NULL, NULL, NULL,
                SafekeepingAccountNo, NkpdName, COALESCE(@NewSinvestCode, NULL), MFeeMethod, SharingFeeCalculation, DefaultPaymentDate,
                WhtDueDate, ClosePriceMethodIbpa, EntryApproveTimeCutoff,
                KpdNoContract, KpdDateFromContract, KpdDateToContract, KpdNoAdendum, KpdDateAdendum,
                NavRoundingMode, NavDecimalPlaces, UnitRoundingMode, UnitDecimalPlaces,
                SubscriptionFeePercent, RedemptionFeePercent, SwitchingFeePercent, RemainingBalanceUnit,
                MaxRedemptPerDay, MaxSwitchingPerDay, MinSubs, SubsequentAmount, MinBalRedsAmt, MinBalSwitchAmt, MinBalSwitchToAmt,
                BitNeedRecon, BitSinvestFee, BitInternalClosePrice, BitInvestmentHighRisk, BitNonWht, BitSyariahFund,
                BitDormantFund, BitAllowSwitching, BitExposureSwitchOut, BitPartialRedemption, Remarks,
                0, 0, 0, SYSUTCDATETIME(), @User, 0
            FROM dbo.MI_Funds WHERE Id = @SourceId AND IsDeleted = 0;
            """, new
        {
            NewId = newId, DocNo = docNo, NewCode = newCode, NewName = req.NewName.Trim(),
            NewSinvestCode = string.IsNullOrWhiteSpace(req.NewSinvestCode) ? null : req.NewSinvestCode.Trim(),
            NewFundTypeCode = string.IsNullOrWhiteSpace(req.NewFundTypeCode) ? null : req.NewFundTypeCode.Trim(),
            SourceId = sourceId, User = user
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, newId, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_Funds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Fund not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' funds can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_Funds SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Funds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Fund not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Fund {m.Code} — {m.Name}", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, string Name)>(new CommandDefinition("SELECT DocumentNumber, Code, Name FROM dbo.MI_Funds WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Fund not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Fund {m.Code} — {m.Name}", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static object BuildWriteParams(Guid id, string docNo, string code, UpsertMiFundRequest req, string user)
    {
        var isKpd = string.Equals(req.FundTypeInternalCode, "KPD", StringComparison.OrdinalIgnoreCase);
        return new
        {
            Id = id, DocNo = docNo, Code = code, Name = req.Name.Trim(), req.CurrencyId,
            FundTypeCode = req.FundTypeCode.Trim(), FundCategoryCode = req.FundCategoryCode.Trim(),
            FundTypeInternalCode = string.IsNullOrWhiteSpace(req.FundTypeInternalCode) ? "MutualFund" : req.FundTypeInternalCode.Trim(),
            req.BankBranchId, req.CounterpartId, req.EffectiveDate, req.IssueDate, req.MaturityDate, req.ClosingDate, req.OjkEffectiveLetterDate,
            Npwp = req.Npwp?.Trim(), OjkLetter = req.OjkLetter?.Trim(), req.MaxUnits,
            InitialNav = req.InitialNav <= 0 ? 1000m : req.InitialNav,
            InternalCode = req.InternalCode?.Trim(), AccountingCode = req.AccountingCode?.Trim(),
            BloombergCode = req.BloombergCode?.Trim(), Isin = req.Isin?.Trim().ToUpperInvariant(),
            FundSid = req.FundSid?.Trim(), SafekeepingAccountNo = req.SafekeepingAccountNo?.Trim(),
            NkpdName = req.NkpdName?.Trim(), SinvestCode = req.SinvestCode?.Trim(),
            MFeeMethod = string.IsNullOrWhiteSpace(req.MFeeMethod) ? "MarkToMarket" : req.MFeeMethod.Trim(),
            SharingFeeCalculation = string.IsNullOrWhiteSpace(req.SharingFeeCalculation) ? "ManagementFee" : req.SharingFeeCalculation.Trim(),
            req.DefaultPaymentDate, WhtDueDate = req.WhtDueDate?.Trim(),
            ClosePriceMethodIbpa = req.ClosePriceMethodIbpa?.Trim(), EntryApproveTimeCutoff = req.EntryApproveTimeCutoff?.Trim(),
            KpdNoContract = isKpd ? req.KpdNoContract?.Trim() : null,
            KpdDateFromContract = isKpd ? req.KpdDateFromContract : null,
            KpdDateToContract = isKpd ? req.KpdDateToContract : null,
            KpdNoAdendum = isKpd ? req.KpdNoAdendum?.Trim() : null,
            KpdDateAdendum = isKpd ? req.KpdDateAdendum : null,
            NavRoundingMode = string.IsNullOrWhiteSpace(req.NavRoundingMode) ? "Normal" : req.NavRoundingMode.Trim(),
            req.NavDecimalPlaces,
            UnitRoundingMode = string.IsNullOrWhiteSpace(req.UnitRoundingMode) ? "Normal" : req.UnitRoundingMode.Trim(),
            req.UnitDecimalPlaces,
            req.SubscriptionFeePercent, req.RedemptionFeePercent, req.SwitchingFeePercent, req.RemainingBalanceUnit,
            req.MaxRedemptPerDay, req.MaxSwitchingPerDay, req.MinSubs, req.SubsequentAmount, req.MinBalRedsAmt,
            req.MinBalSwitchAmt, req.MinBalSwitchToAmt,
            req.BitNeedRecon, req.BitSinvestFee, req.BitInternalClosePrice, req.BitInvestmentHighRisk,
            req.BitNonWht, req.BitSyariahFund, req.BitDormantFund, req.BitAllowSwitching,
            req.BitExposureSwitchOut, req.BitPartialRedemption, Remarks = req.Remarks?.Trim(), User = user
        };
    }

    private static async Task EnsureUniqueCodeAsync(IDbConnection conn, IDbTransaction tx, string code, Guid? excludeId, CancellationToken ct)
    {
        var cnt = await conn.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_Funds WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND Code = @Code AND (@ExcludeId IS NULL OR Id <> @ExcludeId);", new { Code = code, ExcludeId = excludeId }, tx, cancellationToken: ct));
        if (cnt > 0) throw new ConflictException($"Fund code '{code}' already exists in an active record.");
    }

    private async Task<MiFundDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<FundRow>(new CommandDefinition("""
            SELECT f.*, c.Code AS CurrencyCode, bb.Code AS BankBranchCode, bb.Name AS BankBranchName, cp.Code AS CounterpartCode,
                   (SELECT COUNT(1) FROM dbo.MI_FundCashRefs fcr WHERE fcr.FundId = f.Id AND fcr.IsDeleted = 0) AS CashRefCount
            FROM dbo.MI_Funds f
            INNER JOIN dbo.MI_Currencies c ON c.Id = f.CurrencyId
            LEFT JOIN dbo.MI_BankBranches bb ON bb.Id = f.BankBranchId
            LEFT JOIN dbo.MI_Counterparts cp ON cp.Id = f.CounterpartId
            WHERE f.Id = @Id AND f.IsDeleted = 0;
            """, new { Id = id }, tx, cancellationToken: ct)) ?? throw new NotFoundException("Fund not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiFundDto MapRow(FundRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.Code, r.Name, r.CurrencyId, r.CurrencyCode, r.FundTypeCode, r.FundCategoryCode, r.FundTypeInternalCode,
        r.BankBranchId, r.BankBranchCode, r.BankBranchName, r.CounterpartId, r.CounterpartCode,
        r.EffectiveDate, r.IssueDate, r.MaturityDate, r.ClosingDate, r.OjkEffectiveLetterDate,
        r.Npwp, r.OjkLetter, r.MaxUnits, r.InitialNav, r.InternalCode, r.AccountingCode, r.BloombergCode, r.Isin, r.FundSid,
        r.SafekeepingAccountNo, r.NkpdName, r.SinvestCode, r.MFeeMethod, r.SharingFeeCalculation, r.DefaultPaymentDate,
        r.WhtDueDate, r.ClosePriceMethodIbpa, r.EntryApproveTimeCutoff,
        r.KpdNoContract, r.KpdDateFromContract, r.KpdDateToContract, r.KpdNoAdendum, r.KpdDateAdendum,
        r.NavRoundingMode, r.NavDecimalPlaces, r.UnitRoundingMode, r.UnitDecimalPlaces,
        r.SubscriptionFeePercent, r.RedemptionFeePercent, r.SwitchingFeePercent, r.RemainingBalanceUnit,
        r.MaxRedemptPerDay, r.MaxSwitchingPerDay, r.MinSubs, r.SubsequentAmount, r.MinBalRedsAmt, r.MinBalSwitchAmt, r.MinBalSwitchToAmt,
        r.BitNeedRecon, r.BitSinvestFee, r.BitInternalClosePrice, r.BitInvestmentHighRisk, r.BitNonWht, r.BitSyariahFund,
        r.BitDormantFund, r.BitAllowSwitching, r.BitExposureSwitchOut, r.BitPartialRedemption, r.Remarks, r.CashRefCount,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks,
        r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class FundRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public Guid CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string FundTypeCode { get; set; } = string.Empty;
        public string FundCategoryCode { get; set; } = string.Empty;
        public string FundTypeInternalCode { get; set; } = string.Empty;
        public Guid? BankBranchId { get; set; }
        public string? BankBranchCode { get; set; }
        public string? BankBranchName { get; set; }
        public Guid? CounterpartId { get; set; }
        public string? CounterpartCode { get; set; }
        public DateOnly EffectiveDate { get; set; }
        public DateOnly IssueDate { get; set; }
        public DateOnly? MaturityDate { get; set; }
        public DateOnly? ClosingDate { get; set; }
        public DateOnly? OjkEffectiveLetterDate { get; set; }
        public string? Npwp { get; set; }
        public string? OjkLetter { get; set; }
        public decimal MaxUnits { get; set; }
        public decimal InitialNav { get; set; }
        public string? InternalCode { get; set; }
        public string? AccountingCode { get; set; }
        public string? BloombergCode { get; set; }
        public string? Isin { get; set; }
        public string? FundSid { get; set; }
        public string? SafekeepingAccountNo { get; set; }
        public string? NkpdName { get; set; }
        public string? SinvestCode { get; set; }
        public string MFeeMethod { get; set; } = string.Empty;
        public string SharingFeeCalculation { get; set; } = string.Empty;
        public int DefaultPaymentDate { get; set; }
        public string? WhtDueDate { get; set; }
        public string? ClosePriceMethodIbpa { get; set; }
        public string? EntryApproveTimeCutoff { get; set; }
        public string? KpdNoContract { get; set; }
        public DateOnly? KpdDateFromContract { get; set; }
        public DateOnly? KpdDateToContract { get; set; }
        public string? KpdNoAdendum { get; set; }
        public DateOnly? KpdDateAdendum { get; set; }
        public string NavRoundingMode { get; set; } = string.Empty;
        public byte NavDecimalPlaces { get; set; }
        public string UnitRoundingMode { get; set; } = string.Empty;
        public byte UnitDecimalPlaces { get; set; }
        public decimal SubscriptionFeePercent { get; set; }
        public decimal RedemptionFeePercent { get; set; }
        public decimal SwitchingFeePercent { get; set; }
        public decimal RemainingBalanceUnit { get; set; }
        public decimal MaxRedemptPerDay { get; set; }
        public decimal MaxSwitchingPerDay { get; set; }
        public decimal MinSubs { get; set; }
        public decimal SubsequentAmount { get; set; }
        public decimal MinBalRedsAmt { get; set; }
        public decimal MinBalSwitchAmt { get; set; }
        public decimal MinBalSwitchToAmt { get; set; }
        public bool BitNeedRecon { get; set; }
        public bool BitSinvestFee { get; set; }
        public bool BitInternalClosePrice { get; set; }
        public bool BitInvestmentHighRisk { get; set; }
        public bool BitNonWht { get; set; }
        public bool BitSyariahFund { get; set; }
        public bool BitDormantFund { get; set; }
        public bool BitAllowSwitching { get; set; }
        public bool BitExposureSwitchOut { get; set; }
        public bool BitPartialRedemption { get; set; }
        public string? Remarks { get; set; }
        public int CashRefCount { get; set; }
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
// 2a. Fund Fee Repository (MI_FundFees + MI_FundFeeTiers + MI_FundOtherFeeSetups)
// =============================================================================
public sealed class MiFundFeeRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_FundFees";
    public const string MenuCode = "MI_FUND_FEES";

    public static int ResolveDaysInYear(DateOnly effectiveDate)
        => DateTime.IsLeapYear(effectiveDate.Year) ? 366 : 365;

    public static void ValidateRequest(UpsertMiFundFeeRequest req)
    {
        if (req.DateOfPayment is < 1 or > 31) throw new ValidationException("Date of Payment must be between 1 and 31.");
        if (req.ManagementFeePercent is < 0 or > 100 || req.CustodiFeePercent is < 0 or > 100 || req.SwitchingFeePercent is < 0 or > 100)
            throw new ValidationException("Fee percentages must be between 0% and 100%.");
        if (!req.BitActDivDays && (req.ManagementFeeDays <= 0 || req.CustodiFeeDays <= 0))
            throw new ValidationException("Management Fee Days and Custody Fee Days must be greater than 0 when Actual Div Days is disabled.");
    }

    public async Task<MiListResultDto<MiFundFeeDto>> GetListAsync(
        ApprovalStatus? status, Guid? fundId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "ff.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND ff.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fundId.HasValue) { where += " AND ff.FundId = @FundId"; param.Add("FundId", fundId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (f.Code LIKE @Search OR f.Name LIKE @Search OR ff.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_FundFees ff INNER JOIN dbo.MI_Funds f ON f.Id = ff.FundId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<FundFeeRow>(new CommandDefinition($"""
            SELECT ff.*, f.Code AS FundCode, f.Name AS FundName
            FROM dbo.MI_FundFees ff INNER JOIN dbo.MI_Funds f ON f.Id = ff.FundId
            WHERE {where}
            ORDER BY ff.EffectiveDate DESC, f.Code ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var ids = rows.Select(r => r.Id).ToList();
        var tierMap = await LoadTiersMapAsync(conn, null, ids, ct);
        var otherMap = await LoadOtherFeesMapAsync(conn, null, ids, ct);
        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiFundFeeDto>(
            new PagedResponse<MiFundFeeDto>
            {
                Items = rows.Select(r => MapRow(r, tierMap.GetValueOrDefault(r.Id) ?? [], otherMap.GetValueOrDefault(r.Id) ?? [],
                    r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(),
                Page = p, PageSize = ps, TotalCount = total
            },
            counts, reqApp, stepCnt);
    }

    public async Task<MiFundFeeDto> CreateAsync(UpsertMiFundFeeRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_FundFees WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND FundId = @FundId AND EffectiveDate = @EffectiveDate;", new { req.FundId, req.EffectiveDate }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("An active Fund Fee schedule already exists for this Fund and Effective Date.");

        var daysInYear = ResolveDaysInYear(req.EffectiveDate);
        var mgtDays = req.BitActDivDays ? daysInYear : req.ManagementFeeDays;
        var custDays = req.BitActDivDays ? daysInYear : req.CustodiFeeDays;
        var sinvDays = req.BitActDivDays ? daysInYear : req.SinvestFeeDays;

        var docNo = await sequenceService.NextAsync("MI_FFE", "FFE", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        var user = currentUser.Username ?? "system";

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundFees (
                Id, DocumentNumber, FundId, EffectiveDate, DateOfPayment, ManagementFeePercent, CustodiFeePercent,
                AuditFeeAmount, SwitchingFeePercent, MovementFeeAmount, BitActDivDays, ManagementFeeDays, CustodiFeeDays, SinvestFeeDays,
                BitPendingSubscription, BitPendingRedemption, BitPendingSwitchIn, CbestEquityAmount, CbestCorpBondAmount, CbestGovBondAmount,
                AccruedInterestCalculation, TaxInterestDeposit, Memo,
                ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted
            ) VALUES (
                @Id, @DocNo, @FundId, @EffectiveDate, @DateOfPayment, @ManagementFeePercent, @CustodiFeePercent,
                @AuditFeeAmount, @SwitchingFeePercent, @MovementFeeAmount, @BitActDivDays, @MgtDays, @CustDays, @SinvDays,
                @BitPendingSubscription, @BitPendingRedemption, @BitPendingSwitchIn, @CbestEquityAmount, @CbestCorpBondAmount, @CbestGovBondAmount,
                @AccruedInterestCalculation, @TaxInterestDeposit, @Memo,
                0, 0, 0, SYSUTCDATETIME(), @User, 0
            );
            """, new
        {
            Id = id, DocNo = docNo, req.FundId, req.EffectiveDate, req.DateOfPayment, req.ManagementFeePercent, req.CustodiFeePercent,
            req.AuditFeeAmount, req.SwitchingFeePercent, req.MovementFeeAmount, req.BitActDivDays, MgtDays = mgtDays, CustDays = custDays, SinvDays = sinvDays,
            req.BitPendingSubscription, req.BitPendingRedemption, req.BitPendingSwitchIn, req.CbestEquityAmount, req.CbestCorpBondAmount, req.CbestGovBondAmount,
            AccruedInterestCalculation = req.AccruedInterestCalculation?.Trim(), req.TaxInterestDeposit, Memo = req.Memo?.Trim(), User = user
        }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"Fund Fee ({req.EffectiveDate:yyyy-MM-dd})", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundFeeDto> UpdateAsync(Guid id, UpsertMiFundFeeRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundFees WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Fund Fee schedule not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Fund Fee schedules can be edited.");

        var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_FundFees WHERE IsDeleted = 0 AND ApprovalStatus IN (0,1,2) AND FundId = @FundId AND EffectiveDate = @EffectiveDate AND Id <> @Id;", new { req.FundId, req.EffectiveDate, Id = id }, scope.Transaction, cancellationToken: ct));
        if (dup > 0) throw new ConflictException("Duplicate active Fund Fee schedule for this Fund and Effective Date.");

        var daysInYear = ResolveDaysInYear(req.EffectiveDate);
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_FundFees SET
                FundId = @FundId, EffectiveDate = @EffectiveDate, DateOfPayment = @DateOfPayment,
                ManagementFeePercent = @ManagementFeePercent, CustodiFeePercent = @CustodiFeePercent,
                AuditFeeAmount = @AuditFeeAmount, SwitchingFeePercent = @SwitchingFeePercent, MovementFeeAmount = @MovementFeeAmount,
                BitActDivDays = @BitActDivDays, ManagementFeeDays = @MgtDays, CustodiFeeDays = @CustDays, SinvestFeeDays = @SinvDays,
                BitPendingSubscription = @BitPendingSubscription, BitPendingRedemption = @BitPendingRedemption, BitPendingSwitchIn = @BitPendingSwitchIn,
                CbestEquityAmount = @CbestEquityAmount, CbestCorpBondAmount = @CbestCorpBondAmount, CbestGovBondAmount = @CbestGovBondAmount,
                AccruedInterestCalculation = @AccruedInterestCalculation, TaxInterestDeposit = @TaxInterestDeposit, Memo = @Memo,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new
        {
            Id = id, req.FundId, req.EffectiveDate, req.DateOfPayment, req.ManagementFeePercent, req.CustodiFeePercent,
            req.AuditFeeAmount, req.SwitchingFeePercent, req.MovementFeeAmount, req.BitActDivDays,
            MgtDays = req.BitActDivDays ? daysInYear : req.ManagementFeeDays,
            CustDays = req.BitActDivDays ? daysInYear : req.CustodiFeeDays,
            SinvDays = req.BitActDivDays ? daysInYear : req.SinvestFeeDays,
            req.BitPendingSubscription, req.BitPendingRedemption, req.BitPendingSwitchIn, req.CbestEquityAmount, req.CbestCorpBondAmount, req.CbestGovBondAmount,
            AccruedInterestCalculation = req.AccruedInterestCalculation?.Trim(), req.TaxInterestDeposit, Memo = req.Memo?.Trim(), User = currentUser.Username ?? "system"
        }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiFundFeeTierDto> AddTierAsync(Guid fundFeeId, UpsertMiFundFeeTierRequest req, CancellationToken ct = default)
    {
        if (req.RangeTo.HasValue && req.RangeTo.Value < req.RangeFrom) throw new ValidationException("Range To cannot be less than Range From.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var exists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_FundFees WHERE Id = @Id AND IsDeleted = 0;", new { Id = fundFeeId }, scope.Transaction, cancellationToken: ct));
        if (exists == 0) throw new NotFoundException("Fund Fee schedule not found.");

        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundFeeTiers (Id, FundFeeId, FeeType, EffectiveDate, DateAmortize, RangeFrom, RangeTo, MiFeePercent, MiFeeAmount, Remarks, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @FundFeeId, @FeeType, @EffectiveDate, @DateAmortize, @RangeFrom, @RangeTo, @MiFeePercent, @MiFeeAmount, @Remarks, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, FundFeeId = fundFeeId, FeeType = req.FeeType.Trim(), req.EffectiveDate, req.DateAmortize, req.RangeFrom, req.RangeTo, req.MiFeePercent, req.MiFeeAmount, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var dto = await scope.Connection.QueryFirstAsync<MiFundFeeTierDto>(new CommandDefinition("SELECT Id, FundFeeId, FeeType, EffectiveDate, DateAmortize, RangeFrom, RangeTo, MiFeePercent, MiFeeAmount, Remarks, CreatedAt, CreatedBy FROM dbo.MI_FundFeeTiers WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteTierAsync(Guid fundFeeId, Guid tierId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var affected = await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundFeeTiers SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @TierId AND FundFeeId = @FundFeeId AND IsDeleted = 0;", new { TierId = tierId, FundFeeId = fundFeeId, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (affected == 0) throw new NotFoundException("Fund Fee Tier not found.");
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundOtherFeeSetupDto> AddOtherFeeAsync(Guid fundFeeId, UpsertMiFundOtherFeeSetupRequest req, CancellationToken ct = default)
    {
        if (req.AumTo.HasValue && req.AumTo.Value < req.AumFrom) throw new ValidationException("AUM To cannot be less than AUM From.");
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var exists = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("SELECT COUNT(1) FROM dbo.MI_FundFees WHERE Id = @Id AND IsDeleted = 0;", new { Id = fundFeeId }, scope.Transaction, cancellationToken: ct));
        if (exists == 0) throw new NotFoundException("Fund Fee schedule not found.");

        var id = Guid.NewGuid();
        var feeDays = req.BitActDivDays ? ResolveDaysInYear(req.EffectiveDate) : req.FeeDays;
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_FundOtherFeeSetups (Id, FundFeeId, CustodiFeeType, ValueType, FeeType, EffectiveDate, AumFrom, AumTo, FeePercent, FeeAmount, FeeDays, BitActDivDays, Remarks, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @FundFeeId, @CustodiFeeType, @ValueType, @FeeType, @EffectiveDate, @AumFrom, @AumTo, @FeePercent, @FeeAmount, @FeeDays, @BitActDivDays, @Remarks, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, FundFeeId = fundFeeId, CustodiFeeType = req.CustodiFeeType.Trim(), ValueType = req.ValueType.Trim(), FeeType = req.FeeType.Trim(), req.EffectiveDate, req.AumFrom, req.AumTo, req.FeePercent, req.FeeAmount, FeeDays = feeDays, req.BitActDivDays, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var dto = await scope.Connection.QueryFirstAsync<MiFundOtherFeeSetupDto>(new CommandDefinition("SELECT Id, FundFeeId, CustodiFeeType, ValueType, FeeType, EffectiveDate, AumFrom, AumTo, FeePercent, FeeAmount, FeeDays, BitActDivDays, Remarks, CreatedAt, CreatedBy FROM dbo.MI_FundOtherFeeSetups WHERE Id = @Id;", new { Id = id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteOtherFeeAsync(Guid fundFeeId, Guid otherFeeId, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var affected = await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundOtherFeeSetups SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @OtherFeeId AND FundFeeId = @FundFeeId AND IsDeleted = 0;", new { OtherFeeId = otherFeeId, FundFeeId = fundFeeId, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        if (affected == 0) throw new NotFoundException("Other/Custody Fee setup not found.");
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_FundFees WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Fund Fee schedule not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' Fund Fee schedules can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_FundFees SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiFundFeeDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, DateOnly EffectiveDate)>(new CommandDefinition("SELECT ff.DocumentNumber, f.Code, ff.EffectiveDate FROM dbo.MI_FundFees ff INNER JOIN dbo.MI_Funds f ON f.Id = ff.FundId WHERE ff.Id = @Id AND ff.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Fund Fee not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Fund Fee {m.Code} ({m.EffectiveDate:yyyy-MM-dd})", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, DateOnly EffectiveDate)>(new CommandDefinition("SELECT ff.DocumentNumber, f.Code, ff.EffectiveDate FROM dbo.MI_FundFees ff INNER JOIN dbo.MI_Funds f ON f.Id = ff.FundId WHERE ff.Id = @Id AND ff.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("Fund Fee not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"Fund Fee {m.Code} ({m.EffectiveDate:yyyy-MM-dd})", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private static async Task<Dictionary<Guid, IReadOnlyList<MiFundFeeTierDto>>> LoadTiersMapAsync(IDbConnection conn, IDbTransaction? tx, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var rows = (await conn.QueryAsync<MiFundFeeTierDto>(new CommandDefinition("SELECT Id, FundFeeId, FeeType, EffectiveDate, DateAmortize, RangeFrom, RangeTo, MiFeePercent, MiFeeAmount, Remarks, CreatedAt, CreatedBy FROM dbo.MI_FundFeeTiers WHERE IsDeleted = 0 AND FundFeeId IN @Ids ORDER BY RangeFrom ASC;", new { Ids = ids }, tx, cancellationToken: ct))).ToList();
        return rows.GroupBy(x => x.FundFeeId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiFundFeeTierDto>)g.ToList());
    }

    private static async Task<Dictionary<Guid, IReadOnlyList<MiFundOtherFeeSetupDto>>> LoadOtherFeesMapAsync(IDbConnection conn, IDbTransaction? tx, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (ids.Count == 0) return [];
        var rows = (await conn.QueryAsync<MiFundOtherFeeSetupDto>(new CommandDefinition("SELECT Id, FundFeeId, CustodiFeeType, ValueType, FeeType, EffectiveDate, AumFrom, AumTo, FeePercent, FeeAmount, FeeDays, BitActDivDays, Remarks, CreatedAt, CreatedBy FROM dbo.MI_FundOtherFeeSetups WHERE IsDeleted = 0 AND FundFeeId IN @Ids ORDER BY AumFrom ASC;", new { Ids = ids }, tx, cancellationToken: ct))).ToList();
        return rows.GroupBy(x => x.FundFeeId).ToDictionary(g => g.Key, g => (IReadOnlyList<MiFundOtherFeeSetupDto>)g.ToList());
    }

    private async Task<MiFundFeeDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<FundFeeRow>(new CommandDefinition("SELECT ff.*, f.Code AS FundCode, f.Name AS FundName FROM dbo.MI_FundFees ff INNER JOIN dbo.MI_Funds f ON f.Id = ff.FundId WHERE ff.Id = @Id AND ff.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Fund Fee not found.");
        var tiers = (await LoadTiersMapAsync(conn, tx, [id], ct)).GetValueOrDefault(id) ?? [];
        var others = (await LoadOtherFeesMapAsync(conn, tx, [id], ct)).GetValueOrDefault(id) ?? [];
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, tiers, others, canApp);
    }

    private static MiFundFeeDto MapRow(FundFeeRow r, IReadOnlyList<MiFundFeeTierDto> tiers, IReadOnlyList<MiFundOtherFeeSetupDto> others, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.FundId, r.FundCode, r.FundName, r.EffectiveDate, r.DateOfPayment,
        r.ManagementFeePercent, r.CustodiFeePercent, r.AuditFeeAmount, r.SwitchingFeePercent, r.MovementFeeAmount,
        r.BitActDivDays, r.ManagementFeeDays, r.CustodiFeeDays, r.SinvestFeeDays,
        r.BitPendingSubscription, r.BitPendingRedemption, r.BitPendingSwitchIn,
        r.CbestEquityAmount, r.CbestCorpBondAmount, r.CbestGovBondAmount, r.AccruedInterestCalculation, r.TaxInterestDeposit, r.Memo,
        tiers, others, (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class FundFeeRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public Guid FundId { get; set; }
        public string FundCode { get; set; } = string.Empty;
        public string FundName { get; set; } = string.Empty;
        public DateOnly EffectiveDate { get; set; }
        public int DateOfPayment { get; set; }
        public decimal ManagementFeePercent { get; set; }
        public decimal CustodiFeePercent { get; set; }
        public decimal AuditFeeAmount { get; set; }
        public decimal SwitchingFeePercent { get; set; }
        public decimal MovementFeeAmount { get; set; }
        public bool BitActDivDays { get; set; }
        public int ManagementFeeDays { get; set; }
        public int CustodiFeeDays { get; set; }
        public int SinvestFeeDays { get; set; }
        public bool BitPendingSubscription { get; set; }
        public bool BitPendingRedemption { get; set; }
        public bool BitPendingSwitchIn { get; set; }
        public decimal CbestEquityAmount { get; set; }
        public decimal CbestCorpBondAmount { get; set; }
        public decimal CbestGovBondAmount { get; set; }
        public string? AccruedInterestCalculation { get; set; }
        public bool TaxInterestDeposit { get; set; }
        public string? Memo { get; set; }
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
// 2b. BackLoad Setup Repository (MI_BackLoadSetups)
// =============================================================================
public sealed class MiBackLoadSetupRepository(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperDocumentSequenceService sequenceService,
    DapperApprovalEngine approvalEngine,
    ICurrentUserService currentUser)
{
    public const string TableName = "MI_BackLoadSetups";
    public const string MenuCode = "MI_FUND_FEES";

    public static void ValidateRequest(UpsertMiBackLoadSetupRequest req)
    {
        if (req.HoldingPeriodDays < 1) throw new ValidationException("Holding Period (days) must be at least 1.");
        if (req.MinimumSubs < 0) throw new ValidationException("Minimum Subscription cannot be negative.");
        if (req.RedempFeePercent is < 0 or > 100) throw new ValidationException("Redemption Fee (%) must be between 0% and 100%.");
    }

    public async Task<MiListResultDto<MiBackLoadSetupDto>> GetListAsync(
        ApprovalStatus? status, Guid? fundId, string? search, int page, int pageSize, CancellationToken ct = default)
    {
        var (p, ps, offset) = MiRepositoryHelpers.NormalizePaging(page, pageSize);
        await using var conn = await connectionFactory.CreateOpenConnectionAsync(ct);
        var actor = await approvalEngine.GetCurrentActorAsync(conn, null, ct);
        var (counts, reqApp, stepCnt) = await MiRepositoryHelpers.GetStatusCountsAndMenuMetaAsync(conn, TableName, MenuCode, ct);

        var where = "b.IsDeleted = 0";
        var param = new DynamicParameters();
        if (status.HasValue) { where += " AND b.ApprovalStatus = @Status"; param.Add("Status", (int)status.Value); }
        if (fundId.HasValue) { where += " AND b.FundId = @FundId"; param.Add("FundId", fundId.Value); }
        if (!string.IsNullOrWhiteSpace(search))
        {
            where += " AND (f.Code LIKE @Search OR f.Name LIKE @Search OR a.Code LIKE @Search OR b.DocumentNumber LIKE @Search)";
            param.Add("Search", $"%{search.Trim()}%");
        }
        param.Add("Offset", offset);
        param.Add("PageSize", ps);

        var total = await conn.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(1) FROM dbo.MI_BackLoadSetups b INNER JOIN dbo.MI_Funds f ON f.Id = b.FundId LEFT JOIN dbo.MI_Agents a ON a.Id = b.AgentId WHERE {where};", param, cancellationToken: ct));
        var rows = (await conn.QueryAsync<BackLoadRow>(new CommandDefinition($"""
            SELECT b.*, f.Code AS FundCode, f.Name AS FundName, a.Code AS AgentCode, a.Name AS AgentName
            FROM dbo.MI_BackLoadSetups b
            INNER JOIN dbo.MI_Funds f ON f.Id = b.FundId
            LEFT JOIN dbo.MI_Agents a ON a.Id = b.AgentId
            WHERE {where}
            ORDER BY b.EffectiveDate DESC, f.Code ASC, b.HoldingPeriodDays ASC
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """, param, cancellationToken: ct))).ToList();

        var canApprove = await approvalEngine.ComputeCanApproveMapAsync(conn, null, actor,
            rows.Where(r => r.ApprovalStatus == (int)ApprovalStatus.Pending && r.ApprovalInstanceId.HasValue).Select(r => r.ApprovalInstanceId!.Value), ct);

        return new MiListResultDto<MiBackLoadSetupDto>(
            new PagedResponse<MiBackLoadSetupDto> { Items = rows.Select(r => MapRow(r, r.ApprovalInstanceId.HasValue && canApprove.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList(), Page = p, PageSize = ps, TotalCount = total },
            counts, reqApp, stepCnt);
    }

    public async Task<MiBackLoadSetupDto> CreateAsync(UpsertMiBackLoadSetupRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var docNo = await sequenceService.NextAsync("MI_BKL", "BKL", scope.Connection, scope.Transaction, ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO dbo.MI_BackLoadSetups (Id, DocumentNumber, EffectiveDate, FundId, AgentId, HoldingPeriodDays, MinimumSubs, RedempFeePercent, Remarks, ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @DocNo, @EffectiveDate, @FundId, @AgentId, @HoldingPeriodDays, @MinimumSubs, @RedempFeePercent, @Remarks, 0, 0, 0, SYSUTCDATETIME(), @User, 0);
            """, new { Id = id, DocNo = docNo, req.EffectiveDate, req.FundId, req.AgentId, req.HoldingPeriodDays, req.MinimumSubs, req.RedempFeePercent, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        if (req.SubmitImmediately)
            await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, docNo, $"BackLoad {req.HoldingPeriodDays}d ({req.RedempFeePercent}%)", null), null, ct);

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<MiBackLoadSetupDto> UpdateAsync(Guid id, UpsertMiBackLoadSetupRequest req, CancellationToken ct = default)
    {
        ValidateRequest(req);
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BackLoadSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("BackLoad setup not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' BackLoad setups can be edited.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE dbo.MI_BackLoadSetups
            SET EffectiveDate = @EffectiveDate, FundId = @FundId, AgentId = @AgentId, HoldingPeriodDays = @HoldingPeriodDays,
                MinimumSubs = @MinimumSubs, RedempFeePercent = @RedempFeePercent, Remarks = @Remarks,
                UpdatedAt = SYSUTCDATETIME(), UpdatedBy = @User
            WHERE Id = @Id;
            """, new { Id = id, req.EffectiveDate, req.FundId, req.AgentId, req.HoldingPeriodDays, req.MinimumSubs, req.RedempFeePercent, Remarks = req.Remarks?.Trim(), User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));

        var actor = await approvalEngine.GetCurrentActorAsync(scope.Connection, scope.Transaction, ct);
        var dto = await LoadDtoAsync(scope.Connection, scope.Transaction, actor, id, ct);
        await scope.CommitAsync(ct);
        return dto;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var status = await scope.Connection.QueryFirstOrDefaultAsync<int?>(new CommandDefinition("SELECT ApprovalStatus FROM dbo.MI_BackLoadSetups WHERE Id = @Id AND IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("BackLoad setup not found.");
        if (status != (int)ApprovalStatus.Draft) throw new ConflictException("Only 'Draft' BackLoad setups can be deleted.");
        await scope.Connection.ExecuteAsync(new CommandDefinition("UPDATE dbo.MI_BackLoadSetups SET IsDeleted = 1, DeletedAt = SYSUTCDATETIME(), DeletedBy = @User WHERE Id = @Id;", new { Id = id, User = currentUser.Username ?? "system" }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public async Task<MiBackLoadSetupDto> WorkflowAsync(Guid id, string action, string? remarks, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        switch (action.Trim().ToLowerInvariant())
        {
            case "submit":
                var m = await scope.Connection.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, int HoldingPeriodDays)>(new CommandDefinition("SELECT b.DocumentNumber, f.Code, b.HoldingPeriodDays FROM dbo.MI_BackLoadSetups b INNER JOIN dbo.MI_Funds f ON f.Id = b.FundId WHERE b.Id = @Id AND b.IsDeleted = 0;", new { Id = id }, scope.Transaction, cancellationToken: ct));
                if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("BackLoad setup not found.");
                await approvalEngine.SubmitAsync(scope.Connection, scope.Transaction, new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"BackLoad {m.Code} ({m.HoldingPeriodDays}d)", null), remarks, ct);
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
            var m = await conn.QueryFirstOrDefaultAsync<(string DocumentNumber, string Code, int HoldingPeriodDays)>(new CommandDefinition("SELECT b.DocumentNumber, f.Code, b.HoldingPeriodDays FROM dbo.MI_BackLoadSetups b INNER JOIN dbo.MI_Funds f ON f.Id = b.FundId WHERE b.Id = @Id AND b.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: token));
            if (string.IsNullOrEmpty(m.DocumentNumber)) throw new NotFoundException("BackLoad setup not found.");
            return new MiApprovalTarget(TableName, MenuCode, id, m.DocumentNumber, $"BackLoad {m.Code} ({m.HoldingPeriodDays}d)", null);
        }, null, ct);
        return MiRepositoryHelpers.MapBulkResult(r);
    }

    private async Task<MiBackLoadSetupDto> LoadDtoAsync(IDbConnection conn, IDbTransaction tx, ActorContext actor, Guid id, CancellationToken ct)
    {
        var row = await conn.QueryFirstOrDefaultAsync<BackLoadRow>(new CommandDefinition("SELECT b.*, f.Code AS FundCode, f.Name AS FundName, a.Code AS AgentCode, a.Name AS AgentName FROM dbo.MI_BackLoadSetups b INNER JOIN dbo.MI_Funds f ON f.Id = b.FundId LEFT JOIN dbo.MI_Agents a ON a.Id = b.AgentId WHERE b.Id = @Id AND b.IsDeleted = 0;", new { Id = id }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("BackLoad setup not found.");
        var canApp = row.ApprovalStatus == (int)ApprovalStatus.Pending && row.ApprovalInstanceId.HasValue
            && (await approvalEngine.ComputeCanApproveMapAsync(conn, tx, actor, [row.ApprovalInstanceId.Value], ct)).GetValueOrDefault(row.ApprovalInstanceId.Value);
        return MapRow(row, canApp);
    }

    private static MiBackLoadSetupDto MapRow(BackLoadRow r, bool canApprove) => new(
        r.Id, r.DocumentNumber, r.EffectiveDate, r.FundId, r.FundCode, r.FundName, r.AgentId, r.AgentCode, r.AgentName,
        r.HoldingPeriodDays, r.MinimumSubs, r.RedempFeePercent, r.Remarks,
        (ApprovalStatus)r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId,
        r.SubmittedAt, r.SubmittedBy, r.FinalizedAt, r.FinalizedBy, r.StatusRemarks, r.CreatedAt, r.CreatedBy, r.UpdatedAt, r.UpdatedBy, canApprove);

    private sealed class BackLoadRow
    {
        public Guid Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateOnly EffectiveDate { get; set; }
        public Guid FundId { get; set; }
        public string FundCode { get; set; } = string.Empty;
        public string FundName { get; set; } = string.Empty;
        public Guid? AgentId { get; set; }
        public string? AgentCode { get; set; }
        public string? AgentName { get; set; }
        public int HoldingPeriodDays { get; set; }
        public decimal MinimumSubs { get; set; }
        public decimal RedempFeePercent { get; set; }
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
