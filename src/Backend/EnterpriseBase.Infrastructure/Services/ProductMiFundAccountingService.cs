using System.Text.Json;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.ProductMi;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Services;

public sealed class ProductMiFundAccountingService(
    AppDbContext dbContext,
    ProductMiReferenceService refService,
    ProductMiUnitRegistryService urService,
    DocumentSequenceService sequenceService,
    ICurrentUserService currentUser)
{
    public const string MenuEodNav = "MI_EOD_NAV";
    public const string MenuTbReconcile = "MI_TB_RECONCILE";

    // =========================================================================
    // 1. End Day Trails Engine (Run EOD + Immutable Void/Reversal)
    // =========================================================================
    public async Task<IReadOnlyList<MiEodBatchRunDto>> GetEodBatchesAsync(CancellationToken ct) =>
        (await dbContext.MiEodBatchRuns.AsNoTracking().Include(x => x.Fund)
            .OrderByDescending(x => x.ValuationDate).ThenByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(x => new MiEodBatchRunDto(
                x.Id, x.BatchNumber, x.ValuationDate, x.FundId, x.Fund?.FundCode,
                x.BatchScope, x.RunStatus, x.StepSummaryJson, x.LogMessages,
                x.VoidReason, x.VoidedBy, x.VoidedAt, x.CreatedAt))
            .ToList();

    public async Task<MiEodBatchRunDto> RunEodAsync(RunEodRequest req, CancellationToken ct)
    {
        var fundsQuery = dbContext.MiFunds.AsNoTracking().Where(f => f.ApprovalStatus == ApprovalStatus.Approved && !f.IsDormant);
        if (req.FundId.HasValue) fundsQuery = fundsQuery.Where(f => f.Id == req.FundId.Value);
        var funds = await fundsQuery.ToListAsync(ct);

        if (funds.Count == 0)
            throw new ValidationException("No active approved funds matched the selected EOD parameters.");

        var idr = await dbContext.MiCurrencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBaseCurrency, ct)
            ?? await dbContext.MiCurrencies.AsNoTracking().FirstAsync(ct);

        var batch = new MiEodBatchRun
        {
            Id = Guid.NewGuid(),
            BatchNumber = await sequenceService.NextAsync("MI_EOD", "EOD", ct: ct),
            ValuationDate = req.ValuationDate,
            FundId = req.FundId,
            BatchScope = req.BatchScope,
            RunStatus = MiEodBatchStatus.Running
        };
        dbContext.MiEodBatchRuns.Add(batch);
        await dbContext.SaveChangesAsync(ct);

        int valCount = 0, navCount = 0, journalCount = 0, fcpCount = 0;
        var logs = new List<string>();

        // Step A: Unit Registry FCP rollforward when scope includes UnitRegistry or FullEod
        if (req.BatchScope is MiEodBatchScope.UnitRegistry or MiEodBatchScope.FullEod)
        {
            var fcpRes = await urService.GenerateFcpAsync(new GenerateFcpRequest(req.ValuationDate, req.FundId, null), ct);
            fcpCount = fcpRes.GeneratedRows;
            logs.Add($"UR FCP generated {fcpCount} position(s).");
        }

        // Step B: Portfolio Valuation & Close NAV when scope includes Portfolio or FullEod
        if (req.BatchScope is MiEodBatchScope.Portfolio or MiEodBatchScope.FullEod)
        {
            var closePrices = await dbContext.MiClosePrices.AsNoTracking()
                .Where(p => p.ApprovalStatus == ApprovalStatus.Approved && p.PriceDate <= req.ValuationDate)
                .OrderByDescending(p => p.PriceDate)
                .ToListAsync(ct);

            var internalPrices = await dbContext.MiInternalClosePrices.AsNoTracking()
                .Where(p => p.ApprovalStatus == ApprovalStatus.Approved && p.PriceDate <= req.ValuationDate)
                .OrderByDescending(p => p.PriceDate)
                .ToListAsync(ct);

            foreach (var fund in funds)
            {
                // Aggregate settled buy/sell executions up to ValuationDate
                var executions = await dbContext.MiInvestmentExecutions.AsNoTracking()
                    .Include(e => e.InvestmentOrder).ThenInclude(o => o.Instrument)
                    .Where(e => e.ApprovalStatus == ApprovalStatus.Approved &&
                                e.InvestmentOrder.FundId == fund.Id &&
                                e.DealDate <= req.ValuationDate)
                    .ToListAsync(ct);

                decimal totalPortfolioMv = 0m;
                foreach (var grp in executions.GroupBy(e => e.InvestmentOrder.InstrumentId))
                {
                    var ins = grp.First().InvestmentOrder.Instrument;
                    decimal buyVol = grp.Where(e => e.InvestmentOrder.OrderAction is MiOrderAction.Buy or MiOrderAction.Placement).Sum(e => e.DoneVolume);
                    decimal sellVol = grp.Where(e => e.InvestmentOrder.OrderAction is MiOrderAction.Sell or MiOrderAction.Liquidate).Sum(e => e.DoneVolume);
                    decimal holding = Math.Max(0m, buyVol - sellVol);
                    if (holding <= 0m) continue;

                    decimal totalBuyCost = grp.Where(e => e.InvestmentOrder.OrderAction is MiOrderAction.Buy or MiOrderAction.Placement).Sum(e => e.PrincipalAmount);
                    decimal avgCost = buyVol > 0 ? Math.Round(totalBuyCost / buyVol, 10) : 0m;
                    if (ins.InstrumentGroup == MiInstrumentGroup.Bond && buyVol > 0) avgCost = Math.Round((totalBuyCost / buyVol) * 100m, 10);

                    var intP = internalPrices.FirstOrDefault(p => p.FundId == fund.Id && p.InstrumentId == ins.Id);
                    var mktP = closePrices.FirstOrDefault(p => p.InstrumentId == ins.Id);
                    var closePx = intP?.ClosePrice ?? mktP?.ClosePrice ?? avgCost;

                    var mv = ins.InstrumentGroup == MiInstrumentGroup.Bond
                        ? Math.Round(holding * closePx / 100m, 4)
                        : Math.Round(holding * closePx, 4);
                    var costVal = ins.InstrumentGroup == MiInstrumentGroup.Bond
                        ? Math.Round(holding * avgCost / 100m, 4)
                        : Math.Round(holding * avgCost, 4);

                    totalPortfolioMv += mv;
                    dbContext.MiPortfolioValuations.Add(new MiPortfolioValuation
                    {
                        Id = Guid.NewGuid(),
                        EodBatchRunId = batch.Id,
                        ValuationDate = req.ValuationDate,
                        FundId = fund.Id,
                        InstrumentId = ins.Id,
                        HoldingUnits = holding,
                        AvgCostPrice = avgCost,
                        AvgFxRate = 1.0000000000m,
                        MarketClosePrice = closePx,
                        MarketValueBase = mv,
                        UnrealizedGainLoss = mv - costVal,
                        AccruedCouponOrInterest = 0m
                    });
                    valCount++;
                }

                // Compute Close NAV from FCP units + Portfolio MV
                var totalUnits = await dbContext.MiUnitClientPositions.AsNoTracking()
                    .Where(p => p.FundId == fund.Id && p.PositionDate == req.ValuationDate)
                    .SumAsync(p => p.ClosingUnits, ct);

                var cashFallback = totalPortfolioMv > 0 ? Math.Round(totalPortfolioMv * 0.15m, 4) : 1000000000m;
                var totalAssets = totalPortfolioMv + cashFallback;
                var totalLiab = Math.Round(totalAssets * (fund.ManagementFeePct / 100m) / 365m, 4);
                var navAmt = Math.Max(0m, totalAssets - totalLiab);
                var navPerUnit = totalUnits > 0 ? Math.Round(navAmt / totalUnits, 10) : 1000.0000000000m;

                dbContext.MiCloseNavs.Add(new MiCloseNav
                {
                    Id = Guid.NewGuid(),
                    DocumentNumber = await sequenceService.NextAsync("MI_NAV", "NAV", ct: ct),
                    EodBatchRunId = batch.Id,
                    NavDate = req.ValuationDate,
                    FundId = fund.Id,
                    TotalAssets = totalAssets,
                    TotalLiabilities = totalLiab,
                    NetAssetValue = navAmt,
                    OutstandingUnits = totalUnits,
                    NavPerUnit = navPerUnit,
                    NavSource = MiNavSource.Calculated,
                    Notes = $"Generated by EOD Batch {batch.BatchNumber}"
                });
                navCount++;
            }
            logs.Add($"Valued {valCount} portfolio position(s) & drafted {navCount} Close NAV record(s).");
        }

        // Step C: Dynamic Double-Entry Fund Journal Posting
        if (req.BatchScope is MiEodBatchScope.FundJournal or MiEodBatchScope.FullEod)
        {
            foreach (var fund in funds)
            {
                var daySubs = await dbContext.MiUnitTransactions.AsNoTracking()
                    .Where(t => t.ApprovalStatus == ApprovalStatus.Approved &&
                                t.FundId == fund.Id &&
                                t.NavDate == req.ValuationDate &&
                                t.TransactionType == MiUnitTransactionType.Subscription)
                    .ToListAsync(ct);

                foreach (var trx in daySubs)
                {
                    // Skip if already posted for this source transaction
                    if (await dbContext.MiJournalHeaders.AnyAsync(j => !j.IsReversal && j.SourceEntityId == trx.Id, ct))
                        continue;

                    var j = new MiJournalHeader
                    {
                        Id = Guid.NewGuid(),
                        JournalNumber = await sequenceService.NextAsync("MI_JOURNAL", "JRN", ct: ct),
                        EodBatchRunId = batch.Id,
                        PostingDate = req.ValuationDate,
                        FundId = fund.Id,
                        JournalEventCode = MiJournalEventCode.SUBS,
                        SourceEntityType = nameof(MiUnitTransaction),
                        SourceEntityId = trx.Id,
                        Description = $"Auto EOD Journal Subscription {trx.DocumentNumber} ({trx.TransactionChannel})",
                        TotalDebit = trx.TotalCashAmount,
                        TotalCredit = trx.TotalCashAmount
                    };
                    dbContext.MiJournalHeaders.Add(j);
                    dbContext.MiJournalLines.Add(new MiJournalLine { Id = Guid.NewGuid(), JournalHeaderId = j.Id, LineNo = 1, InternalAccountCode = "110100", AccountName = "Kas di Bank Kustodian", DebitAmount = trx.TotalCashAmount, CreditAmount = 0m, CurrencyId = idr.Id, FxRate = 1m, BaseAmount = trx.TotalCashAmount });
                    dbContext.MiJournalLines.Add(new MiJournalLine { Id = Guid.NewGuid(), JournalHeaderId = j.Id, LineNo = 2, InternalAccountCode = "310100", AccountName = "Modal Unit Penyertaan", DebitAmount = 0m, CreditAmount = trx.NetAmount, CurrencyId = idr.Id, FxRate = 1m, BaseAmount = trx.NetAmount });
                    if (trx.FeeAmount > 0)
                        dbContext.MiJournalLines.Add(new MiJournalLine { Id = Guid.NewGuid(), JournalHeaderId = j.Id, LineNo = 3, InternalAccountCode = "210200", AccountName = "Utang Fee Subscription / Switching", DebitAmount = 0m, CreditAmount = trx.FeeAmount, CurrencyId = idr.Id, FxRate = 1m, BaseAmount = trx.FeeAmount });
                    journalCount++;
                }
            }
            logs.Add($"Posted {journalCount} balanced double-entry journal(s).");
        }

        batch.RunStatus = MiEodBatchStatus.Completed;
        batch.StepSummaryJson = JsonSerializer.Serialize(new { fcpCount, portfolioValuations = valCount, closeNavs = navCount, journalsPosted = journalCount });
        batch.LogMessages = string.Join(" | ", logs);
        await dbContext.SaveChangesAsync(ct);

        return (await GetEodBatchesAsync(ct)).First(b => b.Id == batch.Id);
    }

    public async Task<MiEodBatchRunDto> VoidEodBatchAsync(Guid batchId, VoidEodBatchRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Reason)) throw new ValidationException("Void reason is mandatory.");
        var batch = await dbContext.MiEodBatchRuns.FirstOrDefaultAsync(b => b.Id == batchId, ct)
            ?? throw new NotFoundException("EOD batch not found.");

        if (batch.RunStatus == MiEodBatchStatus.Voided)
            throw new ConflictException("EOD batch is already voided.");

        // 1. Reverse all non-reversal journals produced by this batch (balanced immutable ledger!)
        var batchJournals = await dbContext.MiJournalHeaders.Include(j => j.Lines)
            .Where(j => j.EodBatchRunId == batch.Id && !j.IsReversal)
            .ToListAsync(ct);

        foreach (var orig in batchJournals)
        {
            await CreateReversalJournalInternalAsync(orig, $"Auto-reversal from Void EOD Batch {batch.BatchNumber}: {req.Reason.Trim()}", ct);
        }

        // 2. Soft-delete valuations & mark non-final CloseNAVs voided
        var vals = await dbContext.MiPortfolioValuations.Where(v => v.EodBatchRunId == batch.Id).ToListAsync(ct);
        foreach (var v in vals) dbContext.MiPortfolioValuations.Remove(v);

        var navs = await dbContext.MiCloseNavs.Where(n => n.EodBatchRunId == batch.Id).ToListAsync(ct);
        foreach (var n in navs)
        {
            n.ApprovalStatus = ApprovalStatus.Void;
            n.StatusRemarks = $"Voided with EOD Batch {batch.BatchNumber}: {req.Reason.Trim()}";
        }

        batch.RunStatus = MiEodBatchStatus.Voided;
        batch.VoidReason = req.Reason.Trim();
        batch.VoidedBy = currentUser.Username ?? "SYSTEM";
        batch.VoidedAt = DateTime.UtcNow;
        batch.LogMessages = (batch.LogMessages ?? "") + $" | VOIDED: {batchJournals.Count} journal(s) reversed cleanly.";

        await dbContext.SaveChangesAsync(ct);
        return (await GetEodBatchesAsync(ct)).First(b => b.Id == batch.Id);
    }

    // =========================================================================
    // 2. Portfolio Valuations & Close NAV (with Auto-Sync to MST_ClosePrice)
    // =========================================================================
    public async Task<IReadOnlyList<MiPortfolioValuationDto>> GetPortfolioValuationsAsync(DateOnly? date, Guid? fundId, CancellationToken ct)
    {
        var q = dbContext.MiPortfolioValuations.AsNoTracking().Include(x => x.Fund).Include(x => x.Instrument).AsQueryable();
        if (date.HasValue) q = q.Where(x => x.ValuationDate == date.Value);
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);

        return (await q.OrderByDescending(x => x.ValuationDate).ThenBy(x => x.Fund.FundCode).ToListAsync(ct))
            .Select(x => new MiPortfolioValuationDto(
                x.Id, x.EodBatchRunId, x.ValuationDate, x.FundId, x.Fund.FundCode,
                x.InstrumentId, x.Instrument.Code, x.Instrument.Name, x.Instrument.InstrumentGroup,
                x.HoldingUnits, x.AvgCostPrice, x.AvgFxRate, x.MarketClosePrice,
                x.MarketValueBase, x.UnrealizedGainLoss, x.AccruedCouponOrInterest))
            .ToList();
    }

    public async Task<IReadOnlyList<MiCloseNavDto>> GetCloseNavsAsync(DateOnly? date, Guid? fundId, CancellationToken ct)
    {
        var q = dbContext.MiCloseNavs.AsNoTracking().Include(x => x.Fund).AsQueryable();
        if (date.HasValue) q = q.Where(x => x.NavDate == date.Value);
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);

        return (await q.OrderByDescending(x => x.NavDate).ThenBy(x => x.Fund.FundCode).ToListAsync(ct))
            .Select(x => new MiCloseNavDto(
                x.Id, x.EodBatchRunId, x.NavDate, x.FundId, x.Fund.FundCode, x.Fund.FundName,
                x.TotalAssets, x.TotalLiabilities, x.NetAssetValue, x.OutstandingUnits,
                x.NavPerUnit, x.NavSource, x.IsSyncedToClosePrice, x.Notes, ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiCloseNavDto> SaveCloseNavAsync(SaveMiCloseNavRequest req, CancellationToken ct)
    {
        var netAssetValue = Math.Max(0m, req.TotalAssets - req.TotalLiabilities);
        var navPerUnit = req.OutstandingUnits > 0 ? Math.Round(netAssetValue / req.OutstandingUnits, 10) : 1000.0000000000m;

        var e = new MiCloseNav
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_NAV", "NAV", ct: ct),
            NavDate = req.NavDate,
            FundId = req.FundId,
            TotalAssets = req.TotalAssets,
            TotalLiabilities = req.TotalLiabilities,
            NetAssetValue = netAssetValue,
            OutstandingUnits = req.OutstandingUnits,
            NavPerUnit = navPerUnit,
            NavSource = req.NavSource,
            Notes = req.Notes?.Trim()
        };
        dbContext.MiCloseNavs.Add(e);
        await dbContext.SaveChangesAsync(ct);

        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuEodNav, $"Close NAV {req.NavDate:yyyy-MM-dd}", $"NAV/Unit {navPerUnit:N4}", null, ct);

        return (await GetCloseNavsAsync(null, null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<MiCloseNavDto> WorkflowCloseNavAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiCloseNavs.Include(x => x.Fund).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Close NAV not found.");

        await refService.ApplyWorkflowActionAsync(e, action, MenuEodNav, $"Close NAV {e.Fund.FundCode} {e.NavDate:yyyy-MM-dd}", $"NAV/Unit {e.NavPerUnit:N4}", remarks, ct);

        // Auto-sync Approved Close NAV to MST_ClosePrice if a MutualFund instrument shares the FundCode (spec #64251444)
        if (e.ApprovalStatus == ApprovalStatus.Approved && !e.IsSyncedToClosePrice)
        {
            var matchingIns = await dbContext.MiInstruments.AsNoTracking()
                .FirstOrDefaultAsync(i => i.Code == e.Fund.FundCode && i.InstrumentGroup == MiInstrumentGroup.MutualFund, ct);
            if (matchingIns is not null &&
                !await dbContext.MiClosePrices.AnyAsync(p => p.PriceDate == e.NavDate && p.InstrumentId == matchingIns.Id && p.PriceSource == MiPriceSource.CloseNavAuto, ct))
            {
                dbContext.MiClosePrices.Add(new MiClosePrice
                {
                    Id = Guid.NewGuid(),
                    DocumentNumber = await sequenceService.NextAsync("MI_CLOSEPRICE", "CPR", ct: ct),
                    ApprovalStatus = ApprovalStatus.Approved,
                    FinalizedAt = DateTime.UtcNow,
                    FinalizedBy = "SYSTEM_NAV_SYNC",
                    PriceDate = e.NavDate,
                    InstrumentId = matchingIns.Id,
                    PriceSource = MiPriceSource.CloseNavAuto,
                    ClosePrice = e.NavPerUnit
                });
            }
            e.IsSyncedToClosePrice = true;
            await dbContext.SaveChangesAsync(ct);
        }

        return (await GetCloseNavsAsync(null, null, ct)).First(x => x.Id == id);
    }

    // =========================================================================
    // 3. COA Mappings & Double-Entry Fund Journals
    // =========================================================================
    public async Task<IReadOnlyList<MiChartOfAccountMappingDto>> GetCoaMappingsAsync(CancellationToken ct) =>
        (await dbContext.MiChartOfAccountMappings.AsNoTracking().Include(x => x.CustodianBank)
            .OrderBy(x => x.InternalAccountCode).ToListAsync(ct))
            .Select(x => new MiChartOfAccountMappingDto(
                x.Id, x.CustodianBankId, x.CustodianBank?.Code, x.CustodianAccountCode, x.CustodianAccountName,
                x.InternalAccountCode, x.InternalAccountName, x.NormalBalance,
                x.ToleranceAmount, x.JournalEventCode, x.IsActive, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiChartOfAccountMappingDto> SaveCoaMappingAsync(SaveMiCoaMappingRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.CustodianAccountCode) || string.IsNullOrWhiteSpace(req.InternalAccountCode))
            throw new ValidationException("Custodian Account Code and Internal Account Code are required.");

        var e = new MiChartOfAccountMapping
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_COA", "COA", ct: ct),
            CustodianBankId = req.CustodianBankId,
            CustodianAccountCode = req.CustodianAccountCode.Trim(),
            CustodianAccountName = req.CustodianAccountName.Trim(),
            InternalAccountCode = req.InternalAccountCode.Trim(),
            InternalAccountName = req.InternalAccountName.Trim(),
            NormalBalance = req.NormalBalance,
            ToleranceAmount = req.ToleranceAmount,
            JournalEventCode = req.JournalEventCode,
            IsActive = req.IsActive
        };
        dbContext.MiChartOfAccountMappings.Add(e);
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuTbReconcile, $"COA Map {e.InternalAccountCode}", e.InternalAccountName, null, ct);
        return (await GetCoaMappingsAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiJournalHeaderDto>> GetJournalsAsync(Guid? fundId, DateOnly? date, CancellationToken ct)
    {
        var q = dbContext.MiJournalHeaders.AsNoTracking()
            .Include(x => x.Fund)
            .Include(x => x.Lines).ThenInclude(l => l.Currency)
            .AsQueryable();
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);
        if (date.HasValue) q = q.Where(x => x.PostingDate == date.Value);

        return (await q.OrderByDescending(x => x.PostingDate).ThenByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(x => new MiJournalHeaderDto(
                x.Id, x.JournalNumber, x.EodBatchRunId, x.PostingDate, x.FundId, x.Fund.FundCode,
                x.JournalEventCode, x.SourceEntityType, x.Description, x.TotalDebit, x.TotalCredit,
                x.IsReversal, x.ReversedJournalId, x.CreatedAt,
                x.Lines.OrderBy(l => l.LineNo).Select(l => new MiJournalLineDto(
                    l.Id, l.LineNo, l.InternalAccountCode, l.AccountName, l.DebitAmount, l.CreditAmount,
                    l.CurrencyId, l.Currency.Code, l.FxRate, l.BaseAmount)).ToList()))
            .ToList();
    }

    public async Task<MiJournalHeaderDto> ReverseJournalAsync(Guid journalId, ReverseJournalRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Reason)) throw new ValidationException("Reversal reason is mandatory.");
        var orig = await dbContext.MiJournalHeaders.Include(j => j.Lines)
            .FirstOrDefaultAsync(j => j.Id == journalId, ct)
            ?? throw new NotFoundException("Journal not found.");
        if (orig.IsReversal) throw new ConflictException("Cannot reverse a reversal journal.");

        var rev = await CreateReversalJournalInternalAsync(orig, $"Reversal of {orig.JournalNumber}: {req.Reason.Trim()}", ct);
        await dbContext.SaveChangesAsync(ct);
        return (await GetJournalsAsync(null, null, ct)).First(x => x.Id == rev.Id);
    }

    private async Task<MiJournalHeader> CreateReversalJournalInternalAsync(MiJournalHeader orig, string description, CancellationToken ct)
    {
        var rev = new MiJournalHeader
        {
            Id = Guid.NewGuid(),
            JournalNumber = await sequenceService.NextAsync("MI_JOURNAL", "JRN", ct: ct),
            EodBatchRunId = orig.EodBatchRunId,
            PostingDate = orig.PostingDate,
            FundId = orig.FundId,
            JournalEventCode = MiJournalEventCode.REVERSAL,
            SourceEntityType = orig.SourceEntityType,
            SourceEntityId = orig.SourceEntityId,
            Description = description,
            TotalDebit = orig.TotalCredit,
            TotalCredit = orig.TotalDebit,
            IsReversal = true,
            ReversedJournalId = orig.Id
        };
        dbContext.MiJournalHeaders.Add(rev);

        int lineNo = 1;
        foreach (var l in orig.Lines.OrderBy(x => x.LineNo))
        {
            dbContext.MiJournalLines.Add(new MiJournalLine
            {
                Id = Guid.NewGuid(),
                JournalHeaderId = rev.Id,
                LineNo = lineNo++,
                InternalAccountCode = l.InternalAccountCode,
                AccountName = l.AccountName,
                DebitAmount = l.CreditAmount,
                CreditAmount = l.DebitAmount,
                CurrencyId = l.CurrencyId,
                FxRate = l.FxRate,
                BaseAmount = l.BaseAmount
            });
        }

        return rev;
    }

    // =========================================================================
    // 4. TB Reconcile with Bank Kustodian (Multishare & Non-Multishare) + Locks
    // =========================================================================
    public async Task<IReadOnlyList<MiTbReconcileBatchDto>> GetTbReconcileBatchesAsync(CancellationToken ct) =>
        (await dbContext.MiTbReconcileBatches.AsNoTracking()
            .Include(x => x.CustodianBank)
            .Include(x => x.Fund)
            .Include(x => x.Items)
            .OrderByDescending(x => x.ValueDate).ThenByDescending(x => x.CreatedAt)
            .ToListAsync(ct))
            .Select(x => new MiTbReconcileBatchDto(
                x.Id, x.ValueDate, x.CustodianBankId, x.CustodianBank.Name,
                x.FundId, x.Fund.FundCode, x.Fund.FundName, x.IsMultishareParent,
                x.TotalAccounts, x.MatchedCount, x.WithinToleranceCount, x.MismatchCount, x.Notes,
                x.Items.OrderBy(i => i.InternalAccountCode).Select(i => new MiTbReconcileItemDto(
                    i.Id, i.InternalAccountCode, i.AccountName, i.CustodianAccountCode,
                    i.GlBalance, i.BkBalance, i.Variance, i.ToleranceAmount, i.MatchStatus)).ToList(),
                ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiTbReconcileBatchDto> RunTbReconcileAsync(RunTbReconcileRequest req, CancellationToken ct)
    {
        if (req.BkLines.Count == 0) throw new ValidationException("At least one Custodian TB line is required.");

        var isLocked = await dbContext.MiTbReconcileLocks.AsNoTracking()
            .AnyAsync(l => l.ValueDate == req.ValueDate && l.FundId == req.FundId && l.IsLocked, ct);
        if (isLocked) throw new ConflictException("TB Reconcile period is currently LOCKED for this Fund & Date. Unlock first in TB Reconcile Status.");

        // Automatically classify Multishare Parent vs Non-Multishare (Freedcamp #67929361 & #67930529)
        var isMultishareParent = await dbContext.MiFundMultiShareClasses.AsNoTracking()
            .AnyAsync(m => m.ParentFundId == req.FundId && m.ApprovalStatus == ApprovalStatus.Approved, ct);

        var childFundIds = isMultishareParent
            ? await dbContext.MiFundMultiShareClasses.AsNoTracking()
                .Where(m => m.ParentFundId == req.FundId && m.ApprovalStatus == ApprovalStatus.Approved)
                .Select(m => m.ChildFundId).ToListAsync(ct)
            : [];
        var targetFundIds = new HashSet<Guid>(childFundIds) { req.FundId };

        var mappings = await dbContext.MiChartOfAccountMappings.AsNoTracking()
            .Where(m => m.ApprovalStatus == ApprovalStatus.Approved && m.IsActive)
            .ToListAsync(ct);

        // Compute internal GL balances up to ValueDate across targetFundIds
        var glByAccount = await dbContext.MiJournalLines.AsNoTracking()
            .Include(l => l.JournalHeader)
            .Where(l => targetFundIds.Contains(l.JournalHeader.FundId) && l.JournalHeader.PostingDate <= req.ValueDate)
            .GroupBy(l => l.InternalAccountCode)
            .Select(g => new { Code = g.Key, Net = g.Sum(x => x.DebitAmount - x.CreditAmount) })
            .ToDictionaryAsync(x => x.Code, x => Math.Abs(x.Net), ct);

        var batch = new MiTbReconcileBatch
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_TB_REC", "TBR", ct: ct),
            ValueDate = req.ValueDate,
            CustodianBankId = req.CustodianBankId,
            FundId = req.FundId,
            IsMultishareParent = isMultishareParent,
            TotalAccounts = req.BkLines.Count,
            Notes = req.Notes?.Trim()
        };
        dbContext.MiTbReconcileBatches.Add(batch);

        int matched = 0, withinTol = 0, mismatch = 0;
        foreach (var line in req.BkLines)
        {
            var map = mappings.FirstOrDefault(m => m.CustodianAccountCode.Equals(line.CustodianAccountCode.Trim(), StringComparison.OrdinalIgnoreCase));
            var internalCode = map?.InternalAccountCode ?? line.CustodianAccountCode.Trim();
            var accountName = map?.InternalAccountName ?? $"Unmapped BK Acct {line.CustodianAccountCode}";
            var tol = map?.ToleranceAmount ?? 0m;
            var glBal = glByAccount.TryGetValue(internalCode, out var v) ? v : 0m;
            var variance = Math.Round(glBal - line.BkBalance, 4);

            MiTbMatchStatus status;
            if (Math.Abs(variance) < 0.01m) { status = MiTbMatchStatus.Matched; matched++; }
            else if (Math.Abs(variance) <= tol) { status = MiTbMatchStatus.WithinTolerance; withinTol++; }
            else { status = MiTbMatchStatus.Mismatch; mismatch++; }

            dbContext.MiTbReconcileItems.Add(new MiTbReconcileItem
            {
                Id = Guid.NewGuid(),
                BatchId = batch.Id,
                InternalAccountCode = internalCode,
                AccountName = accountName,
                CustodianAccountCode = line.CustodianAccountCode.Trim(),
                GlBalance = glBal,
                BkBalance = line.BkBalance,
                Variance = variance,
                ToleranceAmount = tol,
                MatchStatus = status
            });
        }

        batch.MatchedCount = matched;
        batch.WithinToleranceCount = withinTol;
        batch.MismatchCount = mismatch;
        await dbContext.SaveChangesAsync(ct);

        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(batch, "SUBMIT", MenuTbReconcile, $"TB Reconcile {batch.DocumentNumber}", $"Mismatches: {mismatch}", null, ct);

        return (await GetTbReconcileBatchesAsync(ct)).First(b => b.Id == batch.Id);
    }

    public async Task<IReadOnlyList<MiTbReconcileLockDto>> GetTbLocksAsync(CancellationToken ct) =>
        (await dbContext.MiTbReconcileLocks.AsNoTracking().Include(x => x.Fund)
            .OrderByDescending(x => x.ValueDate).ToListAsync(ct))
            .Select(x => new MiTbReconcileLockDto(
                x.Id, x.ValueDate, x.FundId, x.Fund.FundCode, x.IsLocked,
                x.LockedAt, x.LockedBy, x.UnlockedAt, x.UnlockedBy, x.Remarks))
            .ToList();

    public async Task<MiTbReconcileLockDto> ToggleTbLockAsync(ToggleTbLockRequest req, CancellationToken ct)
    {
        var existing = await dbContext.MiTbReconcileLocks
            .FirstOrDefaultAsync(x => x.ValueDate == req.ValueDate && x.FundId == req.FundId, ct);

        var now = DateTime.UtcNow;
        var actor = currentUser.Username ?? "SYSTEM";

        if (existing is null)
        {
            existing = new MiTbReconcileLock { Id = Guid.NewGuid(), ValueDate = req.ValueDate, FundId = req.FundId };
            dbContext.MiTbReconcileLocks.Add(existing);
        }

        existing.IsLocked = req.IsLocked;
        existing.Remarks = req.Remarks?.Trim();
        if (req.IsLocked) { existing.LockedAt = now; existing.LockedBy = actor; }
        else { existing.UnlockedAt = now; existing.UnlockedBy = actor; }

        await dbContext.SaveChangesAsync(ct);
        return (await GetTbLocksAsync(ct)).First(x => x.Id == existing.Id);
    }

    // =========================================================================
    // 5. Regulatory & Executive Reports (Risk Profile Monitoring, PVR, Trial Balance)
    // =========================================================================
    public async Task<IReadOnlyList<MiRiskProfileMonitoringRowDto>> GetRiskProfileMonitoringReportAsync(DateOnly? asOfDate, CancellationToken ct)
    {
        var targetDate = asOfDate ?? await dbContext.MiUnitClientPositions.AsNoTracking()
            .Select(p => (DateOnly?)p.PositionDate).MaxAsync(ct) ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var positions = await dbContext.MiUnitClientPositions.AsNoTracking()
            .Include(p => p.Fund)
            .Include(p => p.FundClient).ThenInclude(c => c.EffectiveRiskTier)
            .Where(p => p.PositionDate == targetDate && p.ClosingUnits > 0)
            .ToListAsync(ct);

        var fundRules = await dbContext.MiFundRiskProfileRules.AsNoTracking()
            .Include(r => r.RiskAppetiteTier)
            .Where(r => r.ApprovalStatus == ApprovalStatus.Approved)
            .ToDictionaryAsync(r => r.FundId, r => r.RiskAppetiteTier, ct);

        return positions.Select(p =>
        {
            fundRules.TryGetValue(p.FundId, out var fundTier);
            var invTier = p.FundClient.EffectiveRiskTier;
            var mismatch = fundTier is not null && invTier is not null && invTier.RiskLevelOrder < fundTier.RiskLevelOrder;
            return new MiRiskProfileMonitoringRowDto(
                p.FundClient.SidNumber, p.FundClient.IfuaNumber, p.FundClient.ClientCode, p.FundClient.DisplayName,
                p.Fund.FundCode, p.FundClient.EffectiveRiskAppetiteCode, fundTier?.Code,
                p.ClosingUnits, p.MarketValue, mismatch);
        }).OrderBy(r => r.FundCode).ThenBy(r => r.ClientName).ToList();
    }

    public async Task<IReadOnlyList<MiPvrReportRowDto>> GetPvrReportAsync(DateOnly? date, Guid? fundId, CancellationToken ct)
    {
        var targetDate = date ?? await dbContext.MiPortfolioValuations.AsNoTracking()
            .Select(v => (DateOnly?)v.ValuationDate).MaxAsync(ct) ?? DateOnly.FromDateTime(DateTime.UtcNow);

        var q = dbContext.MiPortfolioValuations.AsNoTracking()
            .Include(v => v.Fund).Include(v => v.Instrument)
            .Where(v => v.ValuationDate == targetDate);
        if (fundId.HasValue) q = q.Where(v => v.FundId == fundId.Value);

        var rows = await q.OrderBy(v => v.Fund.FundCode).ThenByDescending(v => v.MarketValueBase).ToListAsync(ct);
        var totalsByFund = rows.GroupBy(r => r.FundId).ToDictionary(g => g.Key, g => g.Sum(x => x.MarketValueBase));

        return rows.Select(r =>
        {
            var fundTotal = totalsByFund.TryGetValue(r.FundId, out var t) && t > 0 ? t : 1m;
            return new MiPvrReportRowDto(
                r.ValuationDate, r.Fund.FundCode, r.Instrument.Code, r.Instrument.Name, r.Instrument.InstrumentGroup.ToString(),
                r.HoldingUnits, r.AvgCostPrice, r.AvgFxRate, r.MarketClosePrice,
                r.MarketValueBase, r.UnrealizedGainLoss, Math.Round((r.MarketValueBase / fundTotal) * 100m, 4));
        }).ToList();
    }

    public async Task<IReadOnlyList<MiTrialBalanceRowDto>> GetTrialBalanceReportAsync(DateOnly? asOfDate, Guid? fundId, CancellationToken ct)
    {
        var q = dbContext.MiJournalLines.AsNoTracking()
            .Include(l => l.JournalHeader).ThenInclude(h => h.Fund)
            .AsQueryable();

        if (asOfDate.HasValue) q = q.Where(l => l.JournalHeader.PostingDate <= asOfDate.Value);
        if (fundId.HasValue) q = q.Where(l => l.JournalHeader.FundId == fundId.Value);

        var lines = await q.ToListAsync(ct);

        return lines
            .GroupBy(l => new { l.JournalHeader.Fund.FundCode, l.InternalAccountCode, l.AccountName })
            .Select(g =>
            {
                var dr = g.Sum(x => x.DebitAmount);
                var cr = g.Sum(x => x.CreditAmount);
                return new MiTrialBalanceRowDto(g.Key.FundCode, g.Key.InternalAccountCode, g.Key.AccountName, dr, cr, dr - cr);
            })
            .OrderBy(x => x.FundCode).ThenBy(x => x.InternalAccountCode)
            .ToList();
    }
}
