using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.ProductMi;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Services;

public sealed class ProductMiPortfolioOmsService(
    AppDbContext dbContext,
    ProductMiReferenceService refService,
    DocumentSequenceService sequenceService,
    ICurrentUserService currentUser)
{
    public const string MenuOms = "MI_OMS";
    public const string MenuDealing = "MI_DEALING";
    public const string MenuCorpAction = "MI_CORP_ACTION";

    // =========================================================================
    // 1. Fund Exposure Limits & High-Risk / AML Alert Monitoring
    // =========================================================================
    public async Task<IReadOnlyList<MiFundExposureLimitDto>> GetExposureLimitsAsync(CancellationToken ct) =>
        (await dbContext.MiFundExposureLimits.AsNoTracking().Include(x => x.Fund).OrderBy(x => x.RuleCategory).ToListAsync(ct))
            .Select(x => new MiFundExposureLimitDto(
                x.Id, x.FundId, x.Fund?.FundCode, x.RuleCategory, x.TargetCode,
                x.MinRating, x.MinPct, x.MaxPct, x.IsHardBlock,
                x.EffectiveFrom, x.EffectiveTo, x.Notes, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiFundExposureLimitDto> SaveExposureLimitAsync(SaveMiFundExposureLimitRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.TargetCode)) throw new ValidationException("Target Code is required.");
        var e = new MiFundExposureLimit
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_EXP_LIMIT", "EXP", ct: ct),
            FundId = req.FundId,
            RuleCategory = req.RuleCategory,
            TargetCode = req.TargetCode.Trim().ToUpperInvariant(),
            MinRating = req.MinRating?.Trim(),
            MinPct = req.MinPct,
            MaxPct = req.MaxPct,
            IsHardBlock = req.IsHardBlock,
            EffectiveFrom = req.EffectiveFrom,
            EffectiveTo = req.EffectiveTo,
            Notes = req.Notes?.Trim()
        };
        dbContext.MiFundExposureLimits.Add(e);
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuOms, $"Exposure Limit {e.TargetCode}", $"{e.RuleCategory} Max:{e.MaxPct}%", null, ct);
        return (await GetExposureLimitsAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiHighRiskAlertDto>> GetHighRiskAlertsAsync(MiAlertResolutionStatus? status, CancellationToken ct)
    {
        var q = dbContext.MiHighRiskAlerts.AsNoTracking().Include(x => x.Fund).Include(x => x.FundClient).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ResolutionStatus == status.Value);
        return (await q.OrderByDescending(x => x.AlertDate).ToListAsync(ct))
            .Select(x => new MiHighRiskAlertDto(
                x.Id, x.AlertDate, x.AlertSource, x.AlertCategory,
                x.ReferenceEntityType, x.ReferenceEntityId, x.ReferenceDocNo,
                x.FundId, x.Fund?.FundCode, x.FundClientId, x.FundClient?.DisplayName,
                x.TriggerReason, x.ResolutionStatus, x.ResolutionNotes, x.ResolvedBy, x.ResolvedAt))
            .ToList();
    }

    public async Task<MiHighRiskAlertDto> ResolveHighRiskAlertAsync(Guid id, ResolveAlertRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.ResolutionNotes)) throw new ValidationException("Resolution notes are mandatory.");
        var e = await dbContext.MiHighRiskAlerts.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("High-risk alert not found.");
        e.ResolutionStatus = req.ResolutionStatus;
        e.ResolutionNotes = req.ResolutionNotes.Trim();
        e.ResolvedBy = currentUser.Username ?? "SYSTEM";
        e.ResolvedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(ct);
        return (await GetHighRiskAlertsAsync(null, ct)).First(x => x.Id == id);
    }

    public async Task<IReadOnlyList<MiAmlTransactionAlertDto>> GetAmlAlertsAsync(MiAlertResolutionStatus? status, CancellationToken ct)
    {
        var q = dbContext.MiAmlTransactionAlerts.AsNoTracking().Include(x => x.Fund).Include(x => x.FundClient).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ResolutionStatus == status.Value);
        return (await q.OrderByDescending(x => x.AlertDate).ToListAsync(ct))
            .Select(x => new MiAmlTransactionAlertDto(
                x.Id, x.AlertDate, x.FundId, x.Fund?.FundCode, x.FundClientId, x.FundClient?.DisplayName,
                x.AmlRuleCode, x.TransactionAmount, x.TriggerSummary,
                x.ResolutionStatus, x.ResolutionNotes, x.ResolvedBy, x.ResolvedAt))
            .ToList();
    }

    public async Task<MiAmlTransactionAlertDto> ResolveAmlAlertAsync(Guid id, ResolveAlertRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.ResolutionNotes)) throw new ValidationException("Resolution notes are mandatory.");
        var e = await dbContext.MiAmlTransactionAlerts.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("AML alert not found.");
        e.ResolutionStatus = req.ResolutionStatus;
        e.ResolutionNotes = req.ResolutionNotes.Trim();
        e.ResolvedBy = currentUser.Username ?? "SYSTEM";
        e.ResolvedAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(ct);
        return (await GetAmlAlertsAsync(null, ct)).First(x => x.Id == id);
    }

    // =========================================================================
    // 2. Front Office OMS Orders (Equity, Bond/SRBI, Time Deposit, Mutual Fund)
    // =========================================================================
    public async Task<IReadOnlyList<MiInvestmentOrderDto>> GetOrdersAsync(
        MiInstrumentGroup? group, ApprovalStatus? status, Guid? fundId, string? search, CancellationToken ct)
    {
        var q = dbContext.MiInvestmentOrders.AsNoTracking()
            .Include(x => x.Fund)
            .Include(x => x.Instrument)
            .Include(x => x.Currency)
            .Include(x => x.EquityDetail).ThenInclude(d => d!.IndicativeBroker)
            .Include(x => x.BondDetail).ThenInclude(d => d!.CounterpartFund)
            .Include(x => x.TimeDepositDetail).ThenInclude(d => d!.Bank)
            .Include(x => x.MutualFundDetail)
            .Include(x => x.Executions)
            .AsQueryable();

        if (group.HasValue) q = q.Where(x => x.InstrumentGroup == group.Value);
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x => x.DocumentNumber.ToLower().Contains(s) || x.Fund.FundCode.ToLower().Contains(s) || x.Instrument.Code.ToLower().Contains(s));
        }

        return (await q.OrderByDescending(x => x.OrderDate).ThenByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(MapOrder)
            .ToList();
    }

    public async Task<MiInvestmentOrderDto> CreateOrderAsync(CreateMiInvestmentOrderRequest req, CancellationToken ct)
    {
        var fund = await dbContext.MiFunds.AsNoTracking().FirstOrDefaultAsync(f => f.Id == req.FundId, ct)
            ?? throw new NotFoundException("Fund not found.");
        if (fund.IsDormant) throw new ValidationException($"Fund '{fund.FundCode}' is dormant.");

        var instrument = await dbContext.MiInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Id == req.InstrumentId, ct)
            ?? throw new NotFoundException("Instrument not found.");

        var group = instrument.InstrumentGroup;
        var prefix = group switch
        {
            MiInstrumentGroup.Equity => "OME",
            MiInstrumentGroup.Bond => "OMB",
            MiInstrumentGroup.TimeDeposit => "OMD",
            MiInstrumentGroup.MutualFund => "OMM",
            _ => "OMS"
        };

        // Calculate standardized OrderQuantity & OrderGrossAmount per instrument group
        decimal quantity = req.OrderQuantity;
        decimal targetPrice = req.TargetPrice;
        decimal grossAmount;

        if (group == MiInstrumentGroup.Equity)
        {
            var lots = req.OrderLots is > 0 ? req.OrderLots.Value : Math.Round(req.OrderQuantity / Math.Max(1, instrument.LotSize), 4);
            quantity = lots * Math.Max(1, instrument.LotSize);
            if (targetPrice <= 0) throw new ValidationException("Target Price must be > 0 for Equity order.");
            grossAmount = Math.Round(quantity * targetPrice, 4);
        }
        else if (group == MiInstrumentGroup.Bond)
        {
            var nominal = req.NominalAmount is > 0 ? req.NominalAmount.Value : req.OrderQuantity;
            var clean = req.CleanPrice is > 0 ? req.CleanPrice.Value : req.TargetPrice;
            if (nominal <= 0 || clean <= 0) throw new ValidationException("Nominal Amount and Clean Price are required for Bond / SRBI order.");
            quantity = nominal;
            targetPrice = clean;
            grossAmount = Math.Round((nominal * clean / 100m) + (req.AccruedInterest ?? 0m), 4);
        }
        else if (group == MiInstrumentGroup.TimeDeposit)
        {
            if (!req.BankId.HasValue) throw new ValidationException("Bank is mandatory for Time Deposit order.");
            if (req.OrderQuantity <= 0) throw new ValidationException("Principal Amount must be > 0 for Time Deposit.");
            quantity = req.OrderQuantity;
            targetPrice = 1m;
            grossAmount = Math.Round(req.OrderQuantity, 4);
        }
        else
        {
            if (req.OrderQuantity <= 0 || req.TargetPrice <= 0) throw new ValidationException("Quantity and Estimated NAV must be > 0.");
            grossAmount = req.InputMethod == MiOrderInputMethod.Amount
                ? Math.Round(req.OrderQuantity, 4)
                : Math.Round(req.OrderQuantity * req.TargetPrice, 4);
        }

        // Pre-Trade Exposure Check against MST_FundExposureLimit
        var aumSnap = req.AumNettSnapshot is > 0 ? req.AumNettSnapshot.Value : 50000000000m;
        var cashSnap = req.CashAvailableSnapshot is > 0 ? req.CashAvailableSnapshot.Value : 10000000000m;
        var orderPctOfAum = aumSnap > 0 ? Math.Round((grossAmount / aumSnap) * 100m, 4) : 0m;

        var activeLimits = await dbContext.MiFundExposureLimits.AsNoTracking()
            .Where(l => l.ApprovalStatus == ApprovalStatus.Approved &&
                        (l.FundId == null || l.FundId == fund.Id) &&
                        l.EffectiveFrom <= req.OrderDate &&
                        (l.EffectiveTo == null || l.EffectiveTo >= req.OrderDate))
            .ToListAsync(ct);

        var breaches = new List<string>();
        foreach (var lim in activeLimits)
        {
            if (lim.RuleCategory == MiExposureRuleCategory.SingleIssuer && lim.MaxPct.HasValue && orderPctOfAum > lim.MaxPct.Value)
            {
                var msg = $"SingleIssuer breach ({lim.TargetCode}): Order {orderPctOfAum:N2}% > Max {lim.MaxPct:N2}% AUM";
                if (lim.IsHardBlock) throw new ConflictException($"HARD BLOCK — {msg}");
                breaches.Add(msg);
            }
            if (lim.RuleCategory == MiExposureRuleCategory.CashFloor && lim.MinPct.HasValue &&
                req.OrderAction is MiOrderAction.Buy or MiOrderAction.Placement)
            {
                var remainingCashPct = aumSnap > 0 ? Math.Round(((cashSnap - grossAmount) / aumSnap) * 100m, 4) : 0m;
                if (remainingCashPct < lim.MinPct.Value)
                {
                    var msg = $"CashFloor breach ({lim.TargetCode}): Remaining cash {remainingCashPct:N2}% < Min {lim.MinPct:N2}% AUM";
                    if (lim.IsHardBlock) throw new ConflictException($"HARD BLOCK — {msg}");
                    breaches.Add(msg);
                }
            }
        }

        var order = new MiInvestmentOrder
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync($"MI_OMS_{prefix}", prefix, ct: ct),
            OrderDate = req.OrderDate,
            ValueDate = req.ValueDate,
            FundId = fund.Id,
            FundCashAccountId = req.FundCashAccountId,
            InstrumentId = instrument.Id,
            CurrencyId = instrument.CurrencyId,
            InstrumentGroup = group,
            OrderAction = req.OrderAction,
            InputMethod = req.InputMethod,
            OrderQuantity = quantity,
            TargetPrice = targetPrice,
            OrderGrossAmount = grossAmount,
            CashAvailableSnapshot = cashSnap,
            AumNettSnapshot = aumSnap,
            DealingStatus = MiDealingStatus.Open,
            SettlementStatus = MiSettlementStatus.Pending,
            IsExposureBreached = breaches.Count > 0,
            BreachNotes = breaches.Count > 0 ? string.Join("; ", breaches) : null,
            Remarks = req.Remarks?.Trim()
        };
        dbContext.MiInvestmentOrders.Add(order);

        // Attach 1-to-1 Specialized Extension Detail Table
        if (group == MiInstrumentGroup.Equity)
        {
            var lots = req.OrderLots is > 0 ? req.OrderLots.Value : Math.Round(quantity / Math.Max(1, instrument.LotSize), 4);
            dbContext.MiOrderEquityDetails.Add(new MiOrderEquityDetail
            {
                Id = Guid.NewGuid(),
                InvestmentOrderId = order.Id,
                OrderLots = lots,
                BoardType = req.BoardType ?? MiBoardType.RG,
                IsOffshore = req.IsOffshore || instrument.IsOffshore,
                IndicativeBrokerId = req.IndicativeBrokerId
            });
        }
        else if (group == MiInstrumentGroup.Bond)
        {
            dbContext.MiOrderBondDetails.Add(new MiOrderBondDetail
            {
                Id = Guid.NewGuid(),
                InvestmentOrderId = order.Id,
                BondSubType = instrument.SubType,
                NominalAmount = quantity,
                CleanPrice = targetPrice,
                YieldPct = req.YieldPct,
                AccruedDays = req.AccruedDays ?? 0,
                AccruedInterest = req.AccruedInterest ?? 0m,
                IsNettMode = req.IsNettMode,
                IsCrossFund = req.IsCrossFund,
                CounterpartFundId = req.CounterpartFundId
            });
        }
        else if (group == MiInstrumentGroup.TimeDeposit)
        {
            var placementDate = req.PlacementDate ?? req.OrderDate;
            var maturityDate = req.MaturityDate ?? placementDate.AddDays(30);
            var tenor = Math.Max(1, maturityDate.DayNumber - placementDate.DayNumber);
            // Enforce AmountToTransfer = 0 on Liquidate (fixes legacy bug #65335409)
            var amtToTransfer = req.OrderAction == MiOrderAction.Liquidate
                ? 0m
                : (req.AmountToTransfer ?? (req.OrderAction == MiOrderAction.Rollover ? 0m : grossAmount));

            dbContext.MiOrderTimeDepositDetails.Add(new MiOrderTimeDepositDetail
            {
                Id = Guid.NewGuid(),
                InvestmentOrderId = order.Id,
                BankId = req.BankId!.Value,
                BankBranchId = req.BankBranchId,
                ParentDepositOrderId = req.ParentDepositOrderId,
                PrincipalAmount = grossAmount,
                InterestRatePct = req.InterestRatePct ?? 5.5m,
                InterestDaysBasis = req.InterestDaysBasis ?? MiInterestDaysBasis.Actual365,
                PlacementDate = placementDate,
                MaturityDate = maturityDate,
                TenorDays = tenor,
                InterestPaymentType = req.InterestPaymentType ?? MiInterestPaymentType.Maturity,
                AmountToTransfer = amtToTransfer
            });
        }
        else
        {
            var feePct = req.FeePct ?? 0m;
            var feeAmt = Math.Round(grossAmount * (feePct / 100m), 4);
            var estUnits = targetPrice > 0 ? Math.Round(grossAmount / targetPrice, 10) : 0m;
            dbContext.MiOrderMutualFundDetails.Add(new MiOrderMutualFundDetail
            {
                Id = Guid.NewGuid(),
                InvestmentOrderId = order.Id,
                EstimatedNav = targetPrice,
                EstimatedUnits = estUnits,
                FeePct = feePct,
                FeeAmount = feeAmt
            });
        }

        // Auto-raise HighRiskAlert if soft exposure breach occurred
        if (order.IsExposureBreached)
        {
            dbContext.MiHighRiskAlerts.Add(new MiHighRiskAlert
            {
                Id = Guid.NewGuid(),
                AlertDate = DateTime.UtcNow,
                AlertSource = "OMS_PRETRADE",
                AlertCategory = "ExposureBreach",
                ReferenceEntityType = nameof(MiInvestmentOrder),
                ReferenceEntityId = order.Id,
                ReferenceDocNo = order.DocumentNumber,
                FundId = fund.Id,
                TriggerReason = order.BreachNotes!,
                ResolutionStatus = MiAlertResolutionStatus.Open
            });
        }

        await dbContext.SaveChangesAsync(ct);

        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(order, "SUBMIT", MenuOms, $"OMS {group} {order.OrderAction} {instrument.Code}", $"Fund {fund.FundCode} | Gross {order.OrderGrossAmount:N2}", null, ct);

        return (await GetOrdersAsync(null, null, null, null, ct)).First(x => x.Id == order.Id);
    }

    public async Task<MiInvestmentOrderDto> WorkflowOrderAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiInvestmentOrders.Include(x => x.Fund).Include(x => x.Instrument)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("OMS order not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuOms, $"OMS {e.InstrumentGroup} {e.OrderAction} {e.Instrument.Code}", $"Fund {e.Fund.FundCode}", remarks, ct);
        return (await GetOrdersAsync(null, null, null, null, ct)).First(x => x.Id == id);
    }

    // =========================================================================
    // 3. Dealing Instructions (Broker Execution) & Settlement Instructions
    // =========================================================================
    public async Task<IReadOnlyList<MiInvestmentExecutionDto>> GetExecutionsAsync(CancellationToken ct) =>
        (await dbContext.MiInvestmentExecutions.AsNoTracking()
            .Include(x => x.InvestmentOrder).ThenInclude(o => o.Fund)
            .Include(x => x.InvestmentOrder).ThenInclude(o => o.Instrument)
            .Include(x => x.Counterpart)
            .Include(x => x.Settlements)
            .OrderByDescending(x => x.DealDate).ThenByDescending(x => x.CreatedAt)
            .ToListAsync(ct))
            .Select(x => new MiInvestmentExecutionDto(
                x.Id, x.InvestmentOrderId, x.InvestmentOrder.DocumentNumber, x.InvestmentOrder.Fund.FundCode,
                x.InvestmentOrder.Instrument.Code, x.InvestmentOrder.InstrumentGroup, x.InvestmentOrder.OrderAction,
                x.CounterpartId, $"{x.Counterpart.Code} - {x.Counterpart.Name}", x.DealDate,
                x.DonePrice, x.DoneLot, x.DoneVolume, x.PrincipalAmount,
                x.AcqDate, x.AcqPrice, x.AcqVolume,
                x.CommissionAmount, x.LevyAmount, x.KpeiAmount, x.VatAmount, x.WhtAmount, x.CapitalGainTaxAmount,
                x.NetProceeds, x.BrokerReference, x.Settlements.Count, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiInvestmentExecutionDto> CreateExecutionAsync(CreateMiInvestmentExecutionRequest req, CancellationToken ct)
    {
        var order = await dbContext.MiInvestmentOrders
            .Include(o => o.Instrument)
            .Include(o => o.Executions)
            .FirstOrDefaultAsync(o => o.Id == req.InvestmentOrderId, ct)
            ?? throw new NotFoundException("OMS order not found.");

        if (order.ApprovalStatus != ApprovalStatus.Approved)
            throw new ConflictException("Only Approved OMS orders can be dealt in Dealing Instruction.");

        var doneVolume = req.OverrideDoneVolume is > 0
            ? req.OverrideDoneVolume.Value
            : (order.InstrumentGroup == MiInstrumentGroup.Equity ? req.DoneLot * Math.Max(1, order.Instrument.LotSize) : req.DoneLot);

        var principal = order.InstrumentGroup == MiInstrumentGroup.Bond
            ? Math.Round(doneVolume * req.DonePrice / 100m, 4)
            : Math.Round(doneVolume * req.DonePrice, 4);

        // Auto-lookup broker commission rule
        var commRule = await dbContext.MiCounterpartCommissions.AsNoTracking()
            .Where(c => c.ApprovalStatus == ApprovalStatus.Approved &&
                        c.CounterpartId == req.CounterpartId &&
                        (c.FundId == order.FundId || c.FundId == null) &&
                        c.EffectiveDate <= req.DealDate)
            .OrderByDescending(c => c.FundId.HasValue)
            .ThenByDescending(c => c.EffectiveDate)
            .FirstOrDefaultAsync(ct);

        var commission = commRule is not null ? Math.Round(principal * (commRule.CommissionPct / 100m), 4) : 0m;
        var levy = commRule is not null ? Math.Round(principal * (commRule.LevyPct / 100m), 4) : 0m;
        var kpei = commRule is not null ? Math.Round(principal * (commRule.KpeiPct / 100m), 4) : 0m;
        var vat = commRule is not null ? Math.Round(commission * (commRule.VatPct / 100m), 4) : 0m;
        var wht = commRule is not null ? Math.Round(commission * (commRule.WhtPct / 100m), 4) : 0m;
        var sellTax = order.InstrumentGroup == MiInstrumentGroup.Equity && order.OrderAction == MiOrderAction.Sell
            ? Math.Round(principal * 0.001m, 4) // 0.1% PPh final penjualan saham BEI
            : 0m;

        var totalCharges = commission + levy + kpei + vat - wht + sellTax;
        var netProceeds = order.OrderAction is MiOrderAction.Buy or MiOrderAction.Placement
            ? principal + totalCharges
            : Math.Max(0, principal - totalCharges);

        var exec = new MiInvestmentExecution
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_DEALING", "DLG", ct: ct),
            InvestmentOrderId = order.Id,
            CounterpartId = req.CounterpartId,
            CounterpartCommissionId = commRule?.Id,
            DealDate = req.DealDate,
            DonePrice = req.DonePrice,
            DoneLot = req.DoneLot,
            DoneVolume = doneVolume,
            PrincipalAmount = principal,
            AcqDate = req.AcqDate,
            AcqPrice = req.AcqPrice,
            AcqVolume = req.AcqVolume,
            CommissionAmount = commission,
            LevyAmount = levy,
            KpeiAmount = kpei,
            VatAmount = vat,
            WhtAmount = wht,
            CapitalGainTaxAmount = sellTax,
            NetProceeds = netProceeds,
            BrokerReference = req.BrokerReference?.Trim()
        };
        dbContext.MiInvestmentExecutions.Add(exec);

        var cumulativeDone = order.Executions.Sum(e => e.DoneVolume) + doneVolume;
        order.DealingStatus = cumulativeDone >= order.OrderQuantity ? MiDealingStatus.Dealt : MiDealingStatus.PartiallyDealt;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(exec, "SUBMIT", MenuDealing, $"Dealing {exec.DocumentNumber}", $"Order {order.DocumentNumber} | Net {exec.NetProceeds:N2}", null, ct);

        return (await GetExecutionsAsync(ct)).First(x => x.Id == exec.Id);
    }

    public async Task<MiInvestmentExecutionDto> WorkflowExecutionAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiInvestmentExecutions.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Execution not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuDealing, $"Dealing {e.DocumentNumber}", $"Net {e.NetProceeds:N2}", remarks, ct);
        return (await GetExecutionsAsync(ct)).First(x => x.Id == id);
    }

    public async Task<IReadOnlyList<MiInvestmentSettlementDto>> GetSettlementsAsync(CancellationToken ct) =>
        (await dbContext.MiInvestmentSettlements.AsNoTracking()
            .Include(x => x.InvestmentExecution).ThenInclude(e => e.InvestmentOrder).ThenInclude(o => o.Fund)
            .Include(x => x.InvestmentExecution).ThenInclude(e => e.InvestmentOrder).ThenInclude(o => o.Instrument)
            .Include(x => x.FundCashAccount)
            .OrderByDescending(x => x.ScheduledSettlementDate)
            .ToListAsync(ct))
            .Select(x => new MiInvestmentSettlementDto(
                x.Id, x.InvestmentExecutionId, x.InvestmentExecution.DocumentNumber,
                x.InvestmentExecution.InvestmentOrder.DocumentNumber,
                x.InvestmentExecution.InvestmentOrder.Fund.FundCode,
                x.InvestmentExecution.InvestmentOrder.Instrument.Code,
                x.InvestmentExecution.InvestmentOrder.InstrumentGroup,
                x.ScheduledSettlementDate, x.ActualSettlementDate, x.SettlementMode,
                x.FundCashAccountId, x.FundCashAccount?.AccountNumber, x.SettlementAmount,
                x.IsMaturedDeposit, x.PtpExportedAt, x.SettlementStatus,
                x.SettlementReference, x.Notes, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiInvestmentSettlementDto> CreateSettlementAsync(CreateMiInvestmentSettlementRequest req, CancellationToken ct)
    {
        var exec = await dbContext.MiInvestmentExecutions.Include(e => e.InvestmentOrder)
            .FirstOrDefaultAsync(e => e.Id == req.InvestmentExecutionId, ct)
            ?? throw new NotFoundException("Dealing execution not found.");

        if (exec.ApprovalStatus != ApprovalStatus.Approved)
            throw new ConflictException("Dealing execution must be Approved before creating a Settlement Instruction.");

        var entity = new MiInvestmentSettlement
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_SETTLE", "STL", ct: ct),
            InvestmentExecutionId = exec.Id,
            ScheduledSettlementDate = req.ScheduledSettlementDate,
            SettlementMode = req.SettlementMode,
            FundCashAccountId = req.FundCashAccountId ?? exec.InvestmentOrder.FundCashAccountId,
            SettlementAmount = exec.NetProceeds,
            IsMaturedDeposit = req.IsMaturedDeposit,
            SettlementStatus = MiSettlementStatus.Pending,
            SettlementReference = req.SettlementReference?.Trim(),
            Notes = req.Notes?.Trim()
        };
        dbContext.MiInvestmentSettlements.Add(entity);
        await dbContext.SaveChangesAsync(ct);

        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(entity, "SUBMIT", MenuDealing, $"Settlement {entity.DocumentNumber}", $"Amount {entity.SettlementAmount:N2}", null, ct);

        return (await GetSettlementsAsync(ct)).First(x => x.Id == entity.Id);
    }

    public async Task<MiInvestmentSettlementDto> ConfirmSettlementAsync(Guid id, ConfirmSettlementRequest req, CancellationToken ct)
    {
        var s = await dbContext.MiInvestmentSettlements
            .Include(x => x.InvestmentExecution).ThenInclude(e => e.InvestmentOrder)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Settlement instruction not found.");

        s.ActualSettlementDate = req.ActualSettlementDate;
        if (!string.IsNullOrWhiteSpace(req.SettlementReference)) s.SettlementReference = req.SettlementReference.Trim();
        if (req.ExportPtp) s.PtpExportedAt = DateTime.UtcNow;
        s.SettlementStatus = s.IsMaturedDeposit ? MiSettlementStatus.Matured : MiSettlementStatus.Settled;
        s.InvestmentExecution.InvestmentOrder.SettlementStatus = s.SettlementStatus;

        await dbContext.SaveChangesAsync(ct);
        return (await GetSettlementsAsync(ct)).First(x => x.Id == id);
    }

    // =========================================================================
    // 4. Corporate Actions, Exercise & Asset Movement
    // =========================================================================
    public async Task<IReadOnlyList<MiCorporateActionDto>> GetCorporateActionsAsync(CancellationToken ct) =>
        (await dbContext.MiCorporateActions.AsNoTracking()
            .Include(x => x.Instrument)
            .Include(x => x.Entitlements).ThenInclude(e => e.Fund)
            .OrderByDescending(x => x.CumDate)
            .ToListAsync(ct))
            .Select(x => new MiCorporateActionDto(
                x.Id, x.InstrumentId, x.Instrument.Code, x.Instrument.Name, x.ActionType,
                x.CumDate, x.ExDate, x.RecordingDate, x.PaymentDate,
                x.RatioNumerator, x.RatioDenominator, x.AmountPerUnit, x.TaxRatePct,
                x.AccountingGenerated, x.Notes,
                x.Entitlements.Select(e => new MiCorporateActionEntitlementDto(
                    e.Id, e.FundId, e.Fund.FundCode, e.EligibleQuantity, e.GrossEntitlementAmount, e.TaxAmount, e.NetEntitlementAmount, e.AdditionalUnits)).ToList(),
                ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiCorporateActionDto> CreateCorporateActionAsync(CreateMiCorporateActionRequest req, CancellationToken ct)
    {
        var e = new MiCorporateAction
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_CORP_ACT", "CA", ct: ct),
            InstrumentId = req.InstrumentId,
            ActionType = req.ActionType,
            CumDate = req.CumDate,
            ExDate = req.ExDate,
            RecordingDate = req.RecordingDate,
            PaymentDate = req.PaymentDate,
            RatioNumerator = req.RatioNumerator,
            RatioDenominator = req.RatioDenominator,
            AmountPerUnit = req.AmountPerUnit,
            TaxRatePct = req.TaxRatePct,
            Notes = req.Notes?.Trim()
        };
        dbContext.MiCorporateActions.Add(e);

        if (req.SampleFundId.HasValue && req.SampleEligibleQuantity is > 0)
        {
            var gross = Math.Round(req.SampleEligibleQuantity.Value * req.AmountPerUnit, 4);
            var tax = Math.Round(gross * (req.TaxRatePct / 100m), 4);
            var addUnits = req.RatioNumerator is > 0 && req.RatioDenominator is > 0
                ? Math.Round(req.SampleEligibleQuantity.Value * (req.RatioNumerator.Value / req.RatioDenominator.Value), 10)
                : 0m;
            dbContext.MiCorporateActionEntitlements.Add(new MiCorporateActionEntitlement
            {
                Id = Guid.NewGuid(),
                CorporateActionId = e.Id,
                FundId = req.SampleFundId.Value,
                EligibleQuantity = req.SampleEligibleQuantity.Value,
                GrossEntitlementAmount = gross,
                TaxAmount = tax,
                NetEntitlementAmount = gross - tax,
                AdditionalUnits = addUnits
            });
        }

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuCorpAction, $"Corporate Action {e.ActionType}", $"Cum {e.CumDate:yyyy-MM-dd}", null, ct);

        return (await GetCorporateActionsAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiExerciseDto>> GetExercisesAsync(CancellationToken ct) =>
        (await dbContext.MiExercises.AsNoTracking()
            .Include(x => x.Fund).Include(x => x.SourceInstrument).Include(x => x.TargetInstrument)
            .OrderByDescending(x => x.ExerciseDate).ToListAsync(ct))
            .Select(x => new MiExerciseDto(
                x.Id, x.ExerciseDate, x.FundId, x.Fund.FundCode,
                x.SourceInstrumentId, x.SourceInstrument.Code, x.TargetInstrumentId, x.TargetInstrument.Code,
                x.ExerciseQuantity, x.ExercisePrice, x.TotalExerciseAmount, x.Notes, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiExerciseDto> CreateExerciseAsync(CreateMiExerciseRequest req, CancellationToken ct)
    {
        var e = new MiExercise
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_EXERCISE", "EXR", ct: ct),
            ExerciseDate = req.ExerciseDate,
            FundId = req.FundId,
            SourceInstrumentId = req.SourceInstrumentId,
            TargetInstrumentId = req.TargetInstrumentId,
            ExerciseQuantity = req.ExerciseQuantity,
            ExercisePrice = req.ExercisePrice,
            TotalExerciseAmount = Math.Round(req.ExerciseQuantity * req.ExercisePrice, 4),
            Notes = req.Notes?.Trim()
        };
        dbContext.MiExercises.Add(e);
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuCorpAction, $"Exercise {e.DocumentNumber}", $"Amount {e.TotalExerciseAmount:N2}", null, ct);
        return (await GetExercisesAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiAssetMovementDto>> GetAssetMovementsAsync(CancellationToken ct) =>
        (await dbContext.MiAssetMovements.AsNoTracking()
            .Include(x => x.FromFund).Include(x => x.ToFund).Include(x => x.Instrument)
            .OrderByDescending(x => x.MovementDate).ToListAsync(ct))
            .Select(x => new MiAssetMovementDto(
                x.Id, x.MovementDate, x.FromFundId, x.FromFund.FundCode, x.ToFundId, x.ToFund.FundCode,
                x.InstrumentId, x.Instrument.Code, x.InstrumentGroup,
                x.CurrentBalanceUnits, x.MovePercentage, x.MoveUnits, x.ValuationPrice, x.MoveValue,
                x.Reason, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiAssetMovementDto> CreateAssetMovementAsync(CreateMiAssetMovementRequest req, CancellationToken ct)
    {
        if (req.FromFundId == req.ToFundId) throw new ValidationException("From Fund and To Fund must be different.");
        if (req.MovePercentage is <= 0 or > 100) throw new ValidationException("Move Percentage must be between 0 and 100.");

        var ins = await dbContext.MiInstruments.AsNoTracking().FirstOrDefaultAsync(i => i.Id == req.InstrumentId, ct)
            ?? throw new NotFoundException("Instrument not found.");

        var moveUnits = Math.Round(req.CurrentBalanceUnits * (req.MovePercentage / 100m), 10);
        var moveValue = ins.InstrumentGroup == MiInstrumentGroup.Bond
            ? Math.Round(moveUnits * req.ValuationPrice / 100m, 4)
            : Math.Round(moveUnits * req.ValuationPrice, 4);

        var e = new MiAssetMovement
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_ASSET_MOV", "AMV", ct: ct),
            MovementDate = req.MovementDate,
            FromFundId = req.FromFundId,
            ToFundId = req.ToFundId,
            InstrumentId = ins.Id,
            InstrumentGroup = ins.InstrumentGroup,
            CurrentBalanceUnits = req.CurrentBalanceUnits,
            MovePercentage = req.MovePercentage,
            MoveUnits = moveUnits,
            ValuationPrice = req.ValuationPrice,
            MoveValue = moveValue,
            Reason = req.Reason?.Trim()
        };
        dbContext.MiAssetMovements.Add(e);
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuCorpAction, $"Asset Movement {ins.Code} ({req.MovePercentage}%)", e.Reason, null, ct);
        return (await GetAssetMovementsAsync(ct)).First(x => x.Id == e.Id);
    }

    private static MiInvestmentOrderDto MapOrder(MiInvestmentOrder x) => new(
        x.Id, x.OrderDate, x.ValueDate,
        x.FundId, x.Fund.FundCode, x.Fund.FundName, x.FundCashAccountId,
        x.InstrumentId, x.Instrument.Code, x.Instrument.Name, x.Instrument.SubType,
        x.CurrencyId, x.Currency.Code, x.InstrumentGroup, x.OrderAction, x.InputMethod,
        x.OrderQuantity, x.TargetPrice, x.OrderGrossAmount,
        x.CashAvailableSnapshot, x.AumNettSnapshot,
        x.DealingStatus, x.SettlementStatus,
        x.IsExposureBreached, x.BreachNotes, x.Remarks,
        x.EquityDetail is null ? null : new MiOrderEquityDetailDto(
            x.EquityDetail.OrderLots, x.EquityDetail.BoardType, x.EquityDetail.IsOffshore,
            x.EquityDetail.FxCurrencyId, x.EquityDetail.FxRate, x.EquityDetail.IndicativeBrokerId, x.EquityDetail.IndicativeBroker?.Name),
        x.BondDetail is null ? null : new MiOrderBondDetailDto(
            x.BondDetail.BondSubType, x.BondDetail.NominalAmount, x.BondDetail.CleanPrice, x.BondDetail.YieldPct,
            x.BondDetail.AccruedDays, x.BondDetail.AccruedInterest, x.BondDetail.IsNettMode, x.BondDetail.IsCrossFund,
            x.BondDetail.CounterpartFundId, x.BondDetail.CounterpartFund?.FundCode),
        x.TimeDepositDetail is null ? null : new MiOrderTimeDepositDetailDto(
            x.TimeDepositDetail.BankId, x.TimeDepositDetail.Bank.Name, x.TimeDepositDetail.BankBranchId,
            x.TimeDepositDetail.ParentDepositOrderId, x.TimeDepositDetail.PrincipalAmount, x.TimeDepositDetail.InterestRatePct,
            x.TimeDepositDetail.InterestDaysBasis, x.TimeDepositDetail.PlacementDate, x.TimeDepositDetail.MaturityDate,
            x.TimeDepositDetail.TenorDays, x.TimeDepositDetail.InterestPaymentType, x.TimeDepositDetail.AmountToTransfer),
        x.MutualFundDetail is null ? null : new MiOrderMutualFundDetailDto(
            x.MutualFundDetail.EstimatedNav, x.MutualFundDetail.EstimatedUnits, x.MutualFundDetail.FeePct, x.MutualFundDetail.FeeAmount),
        x.Executions.Count,
        ProductMiReferenceService.MapMeta(x));
}
