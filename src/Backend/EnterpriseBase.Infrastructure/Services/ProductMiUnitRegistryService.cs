using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.ProductMi;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Services;

public sealed class ProductMiUnitRegistryService(
    AppDbContext dbContext,
    ProductMiReferenceService refService,
    DocumentSequenceService sequenceService,
    ICurrentUserService currentUser)
{
    public const string MenuUnitTrx = "MI_UNIT_TRX";
    public const string MenuDistIncome = "MI_DIST_INCOME";

    // =========================================================================
    // 1. Unified Unit Transactions (Subscription, Redemption, Switching, Transfer)
    // =========================================================================
    public async Task<IReadOnlyList<MiUnitTransactionDto>> GetUnitTransactionsAsync(
        ApprovalStatus? status,
        MiUnitTransactionType? type,
        MiUnitTransactionChannel? channel,
        Guid? fundId,
        DateOnly? dateFrom,
        DateOnly? dateTo,
        string? search,
        CancellationToken ct)
    {
        var q = dbContext.MiUnitTransactions.AsNoTracking()
            .Include(x => x.Fund)
            .Include(x => x.FundCashAccount).ThenInclude(c => c!.Bank)
            .Include(x => x.CounterpartFund)
            .Include(x => x.CounterpartClient)
            .Include(x => x.FundClient)
            .Include(x => x.ClientBankAccount).ThenInclude(b => b!.Bank)
            .Include(x => x.Agent)
            .Include(x => x.Currency)
            .AsQueryable();

        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (type.HasValue) q = q.Where(x => x.TransactionType == type.Value);
        if (channel.HasValue) q = q.Where(x => x.TransactionChannel == channel.Value);
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);
        if (dateFrom.HasValue) q = q.Where(x => x.NavDate >= dateFrom.Value);
        if (dateTo.HasValue) q = q.Where(x => x.NavDate <= dateTo.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x =>
                x.DocumentNumber.ToLower().Contains(s) ||
                x.Fund.FundCode.ToLower().Contains(s) ||
                x.FundClient.DisplayName.ToLower().Contains(s) ||
                x.FundClient.ClientCode.ToLower().Contains(s) ||
                (x.SinvestReference != null && x.SinvestReference.ToLower().Contains(s)));
        }

        return (await q.OrderByDescending(x => x.NavDate).ThenByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(MapUnitTransaction)
            .ToList();
    }

    public async Task<MiUnitTransactionPreviewContextDto> GetTransactionPreviewContextAsync(
        Guid fundId, Guid clientId, DateOnly navDate, Guid? counterpartFundId, CancellationToken ct)
    {
        var fund = await dbContext.MiFunds.AsNoTracking()
            .Include(f => f.Currency)
            .Include(f => f.CashAccounts).ThenInclude(c => c.Bank)
            .Include(f => f.CashAccounts).ThenInclude(c => c.BankBranch)
            .Include(f => f.CashAccounts).ThenInclude(c => c.Currency)
            .Include(f => f.CashAccounts).ThenInclude(c => c.Agent)
            .FirstOrDefaultAsync(f => f.Id == fundId, ct)
            ?? throw new NotFoundException("Fund not found.");

        var client = await dbContext.MiFundClients.AsNoTracking()
            .Include(c => c.EffectiveRiskTier)
            .Include(c => c.BankAccounts).ThenInclude(b => b.Bank)
            .Include(c => c.BankAccounts).ThenInclude(b => b.BankBranch)
            .Include(c => c.BankAccounts).ThenInclude(b => b.Currency)
            .FirstOrDefaultAsync(c => c.Id == clientId, ct)
            ?? throw new NotFoundException("Fund client not found.");

        var (navPerUnit, navSource) = await ResolveNavWithSourceAsync(fund.Id, navDate, ct);
        decimal? counterpartNav = null;
        if (counterpartFundId.HasValue && counterpartFundId.Value != fund.Id)
            counterpartNav = (await ResolveNavWithSourceAsync(counterpartFundId.Value, navDate, ct)).Nav;

        var currentUnits = await ResolveClientUnitBalanceAsync(fund.Id, client.Id, navDate, ct);
        var defaultPaymentDate = await AddBusinessDaysAsync(navDate, fund.DefaultRedemptionPaymentDays, ct);

        var fundRiskRule = await dbContext.MiFundRiskProfileRules.AsNoTracking()
            .Include(r => r.RiskAppetiteTier)
            .FirstOrDefaultAsync(r => r.FundId == fund.Id && r.ApprovalStatus == ApprovalStatus.Approved, ct);

        var defaultBankId = client.BankAccounts.FirstOrDefault(b => b.IsDefaultRedemption)?.Id
                            ?? client.BankAccounts.FirstOrDefault()?.Id;

        return new MiUnitTransactionPreviewContextDto(
            fund.Id, fund.FundCode, fund.Currency.Code,
            navPerUnit, navSource, counterpartNav,
            currentUnits, currentUnits <= 0m,
            defaultPaymentDate, fund.DefaultRedemptionPaymentDays,
            defaultBankId, client.AgentId,
            client.IsSuspended, client.CantSubscribe, client.CantRedeem, client.CantSwitch,
            client.IsWatchlistFlagged, client.EffectiveRiskTier?.Code, fundRiskRule?.RiskAppetiteTier.Code,
            fund.AllowSwitching, fund.IsDormant,
            fund.MinInitialSubscription, fund.MinSubsequentSubscription,
            fund.MinRedemptionAmount, fund.MinRemainingBalanceUnits, fund.MinRemainingBalanceAmount,
            fund.MaxRedemptionPerDayAmount, fund.MaxSwitchingPerDayAmount,
            fund.MinSwitchOutAmount, fund.MinSwitchInAmount,
            fund.DefaultSubscriptionFeePct, fund.DefaultRedemptionFeePct, fund.DefaultSwitchingFeePct,
            fund.MaxSubscriptionFeePct, fund.MaxRedemptionFeePct, fund.MaxSwitchingFeePct,
            fund.NavDecimalPrecision, fund.UnitDecimalPlaces,
            client.BankAccounts.Select(b => new MiClientBankAccountDto(
                b.Id, b.BankId, b.Bank.Name, b.BankBranchId, b.BankBranch?.Name,
                b.CurrencyId, b.Currency.Code, b.AccountNumber, b.AccountHolderName,
                b.BicCode, b.BiMemberCode, b.IsDefaultRedemption)).ToList(),
            fund.CashAccounts.Select(c => new MiFundCashAccountDto(
                c.Id, c.FundId, fund.FundCode, c.BankId, c.Bank.Name, c.BankBranchId, c.BankBranch?.Name,
                c.CurrencyId, c.Currency.Code, c.AgentId, c.Agent?.AgentCode, c.Agent?.Name,
                c.AccountNumber, c.AccountName, c.Purpose,
                c.IsPublic, c.IsDefaultInvestment, ProductMiReferenceService.MapMeta(c))).ToList());
    }

    public async Task<IReadOnlyList<MiUnitTransactionDto>> CreateUnitTransactionAsync(CreateMiUnitTransactionRequest req, CancellationToken ct)
    {
        var fund = await dbContext.MiFunds.AsNoTracking()
            .Include(f => f.Currency)
            .Include(f => f.CashAccounts)
            .FirstOrDefaultAsync(f => f.Id == req.FundId, ct)
            ?? throw new NotFoundException("Fund not found.");

        if (fund.IsDormant)
            throw new ValidationException($"Fund '{fund.FundCode}' is dormant and cannot accept transactions.");
        if (fund.ApprovalStatus != ApprovalStatus.Approved)
            throw new ValidationException($"Fund '{fund.FundCode}' is not Approved (status: {fund.ApprovalStatus}).");

        var client = await dbContext.MiFundClients.AsNoTracking()
            .Include(c => c.EffectiveRiskTier)
            .Include(c => c.BankAccounts)
            .FirstOrDefaultAsync(c => c.Id == req.FundClientId, ct)
            ?? throw new NotFoundException("Fund client not found.");

        if (client.IsSuspended)
            throw new ConflictException($"Client '{client.ClientCode}' is currently SUSPENDED and blocked from transacting.");
        if (client.ApprovalStatus != ApprovalStatus.Approved)
            throw new ValidationException($"Client '{client.ClientCode}' KYC is not Approved yet (status: {client.ApprovalStatus}).");

        // Enforce Client Restriction Flags (Freedcamp CantSubs / CantRedempt / CantSwitch)
        if (req.TransactionType == MiUnitTransactionType.Subscription && client.CantSubscribe)
            throw new ConflictException($"Client '{client.ClientCode}' is restricted from Subscriptions (CantSubscribe flag active).");
        if (req.TransactionType == MiUnitTransactionType.Redemption && client.CantRedeem)
            throw new ConflictException($"Client '{client.ClientCode}' is restricted from Redemptions (CantRedeem flag active).");
        if (req.TransactionType == MiUnitTransactionType.SwitchingOut && client.CantSwitch)
            throw new ConflictException($"Client '{client.ClientCode}' is restricted from Switching (CantSwitch flag active).");
        if (req.TransactionType == MiUnitTransactionType.SwitchingOut && !fund.AllowSwitching)
            throw new ValidationException($"Fund '{fund.FundCode}' does not allow Switching (AllowSwitching is disabled).");

        // Duplicate (SinvestReference, NavDate) check (#72090380)
        if (!string.IsNullOrWhiteSpace(req.SinvestReference))
        {
            var sinvRef = req.SinvestReference.Trim();
            var dup = await dbContext.MiUnitTransactions.AsNoTracking()
                .AnyAsync(t => t.SinvestReference == sinvRef && t.NavDate == req.NavDate && t.ApprovalStatus != ApprovalStatus.Void, ct);
            if (dup)
                throw new ConflictException($"Duplicate S-INVEST Reference '{sinvRef}' on NAV Date {req.NavDate:yyyy-MM-dd}.");
        }

        // Validate PaymentDate >= NavDate if manually supplied; otherwise auto-compute T+N skipping weekends & MST_MarketHoliday (#67925481)
        DateOnly? resolvedPaymentDate = req.PaymentDate;
        if (resolvedPaymentDate.HasValue && resolvedPaymentDate.Value < req.NavDate)
            throw new ValidationException("Payment Date cannot be earlier than NAV Date.");
        if (!resolvedPaymentDate.HasValue && req.TransactionType is MiUnitTransactionType.Redemption or MiUnitTransactionType.SwitchingOut)
            resolvedPaymentDate = await AddBusinessDaysAsync(req.NavDate, fund.DefaultRedemptionPaymentDays, ct);

        // Validate FundCashAccount belongs to Fund; auto-resolve default if omitted
        Guid? resolvedFundCashId = req.FundCashAccountId;
        if (resolvedFundCashId.HasValue)
        {
            if (!fund.CashAccounts.Any(c => c.Id == resolvedFundCashId.Value))
                throw new ValidationException("Selected Fund Cash Account does not belong to the chosen Fund.");
        }
        else
        {
            var expectedPurpose = req.TransactionType == MiUnitTransactionType.Redemption
                ? MiCashAccountPurpose.Redemption
                : MiCashAccountPurpose.Subscription;
            resolvedFundCashId = fund.CashAccounts.FirstOrDefault(c => c.Purpose == expectedPurpose)?.Id
                                 ?? fund.CashAccounts.FirstOrDefault(c => c.IsDefaultInvestment)?.Id
                                 ?? fund.CashAccounts.FirstOrDefault()?.Id;
        }

        // Redemption Bank Recipient validation (Freedcamp #62973530, #67127950, #67989249):
        // PaymentMethod is OPTIONAL (defaults cleanly), whereas Bank Recipient (ClientBankAccountId) is MANDATORY & auto-defaulted!
        Guid? resolvedClientBankId = req.ClientBankAccountId;
        if (req.TransactionType == MiUnitTransactionType.Redemption)
        {
            resolvedClientBankId ??= client.BankAccounts.FirstOrDefault(b => b.IsDefaultRedemption)?.Id
                                     ?? client.BankAccounts.FirstOrDefault()?.Id;
            if (!resolvedClientBankId.HasValue)
                throw new ValidationException("Client must have a valid Redemption Bank Account.");
            if (!client.BankAccounts.Any(b => b.Id == resolvedClientBankId.Value))
                throw new ValidationException("Selected Client Bank Account does not belong to this client.");
        }

        // Fee validation against Fund Fee Caps
        if (req.FeeInputValue < 0m)
            throw new ValidationException("Fee value cannot be negative.");
        if (req.FeeType == MiFeeType.Percent)
        {
            var maxAllowedFee = req.TransactionType switch
            {
                MiUnitTransactionType.Subscription => fund.MaxSubscriptionFeePct,
                MiUnitTransactionType.Redemption => fund.MaxRedemptionFeePct,
                MiUnitTransactionType.SwitchingOut => fund.MaxSwitchingFeePct,
                _ => 100m
            };
            if (maxAllowedFee > 0m && req.FeeInputValue > maxAllowedFee)
                throw new ValidationException($"Fee {req.FeeInputValue:N2}% exceeds Fund '{fund.FundCode}' maximum cap of {maxAllowedFee:N2}%.");
        }

        // Resolve NAV: Override -> CloseNav (TRX_CloseNav) -> Latest Position -> 1000
        var navPerUnit = req.OverrideNavPerUnit is > 0
            ? req.OverrideNavPerUnit.Value
            : (await ResolveNavWithSourceAsync(fund.Id, req.NavDate, ct)).Nav;

        var currentUnits = await ResolveClientUnitBalanceAsync(fund.Id, client.Id, req.NavDate, ct);

        // =====================================================================
        // Special Flow: Transfer Unit / Inheritance 1-to-N Split (#68592240, #70304059)
        // =====================================================================
        if (req.TransactionType == MiUnitTransactionType.UnitTransfer)
        {
            var recipients = req.TransferRecipients ?? [];
            if (recipients.Count == 0)
                throw new ValidationException("Unit Transfer requires at least one Recipient Client (FundClientTo) with positive unit allocation.");

            var dupRecipients = recipients.GroupBy(r => r.RecipientClientId).Where(g => g.Count() > 1).ToList();
            if (dupRecipients.Count > 0)
                throw new ValidationException("Duplicate recipient clients are not allowed in a single Unit Transfer.");

            decimal totalTransferUnits = 0m;
            var resolvedRecipients = new List<(MiFundClient Client, decimal Units, string? Remarks)>();
            foreach (var r in recipients)
            {
                if (r.RecipientClientId == client.Id)
                    throw new ValidationException("Recipient client cannot be the same as the source client.");
                if (r.Units <= 0m)
                    throw new ValidationException("Transferred unit quantity for every recipient must be greater than zero.");

                var recClient = await dbContext.MiFundClients.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Id == r.RecipientClientId, ct)
                    ?? throw new NotFoundException($"Recipient client '{r.RecipientClientId}' not found.");
                if (recClient.IsSuspended)
                    throw new ConflictException($"Recipient client '{recClient.ClientCode}' is suspended.");

                var roundedRecUnits = ApplyRounding(r.Units, fund.UnitDecimalPlaces, fund.UnitRoundingMode);
                totalTransferUnits += roundedRecUnits;
                resolvedRecipients.Add((recClient, roundedRecUnits, r.Remarks));
            }

            if (totalTransferUnits > currentUnits + 0.000001m)
                throw new ValidationException($"Insufficient unit balance for transfer: requested {totalTransferUnits:N4} units exceeds available {currentUnits:N4} units.");

            var transferGroupId = Guid.NewGuid();
            var transferEntities = new List<MiUnitTransaction>();
            var totalGross = Math.Round(totalTransferUnits * navPerUnit, 4);

            var outTrx = new MiUnitTransaction
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_UR_TRF", "TRF", ct: ct),
                EntryDate = req.EntryDate,
                NavDate = req.NavDate,
                PaymentDate = req.PaymentDate ?? req.NavDate,
                TransactionType = MiUnitTransactionType.UnitTransfer,
                TransactionChannel = req.TransactionChannel,
                FundId = fund.Id,
                FundCashAccountId = resolvedFundCashId,
                TransferGroupId = transferGroupId,
                TransferDirection = "OUT",
                CounterpartClientId = resolvedRecipients.Count == 1 ? resolvedRecipients[0].Client.Id : null,
                FundClientId = client.Id,
                AgentId = req.AgentId ?? client.AgentId,
                CurrencyId = fund.CurrencyId,
                InputMode = MiUnitInputMode.Unit,
                GrossAmount = totalGross,
                FeeType = MiFeeType.Amount,
                FeeCalculationType = MiFeeCalculationType.Include,
                FeePct = 0m,
                FeeAmount = 0m,
                NetAmount = totalGross,
                TotalCashAmount = 0m,
                NavPerUnit = navPerUnit,
                EstimatedUnits = totalTransferUnits,
                SettledUnits = totalTransferUnits,
                PaymentMethod = "InternalTransfer",
                TransferType = req.TransferType ?? "UnitTransfer",
                TransactionSubType = "TransferUnit",
                SinvestReference = req.SinvestReference?.Trim(),
                Description = req.Description?.Trim() ?? $"Unit Transfer Out to {resolvedRecipients.Count} recipient(s)",
                IsHighRiskBreached = client.IsWatchlistFlagged,
                BreachReason = client.IsWatchlistFlagged ? $"Source Client Watchlist Flagged ({client.WatchlistMatchSummary})" : null
            };
            transferEntities.Add(outTrx);

            foreach (var (recClient, recUnits, recRemarks) in resolvedRecipients)
            {
                var recGross = Math.Round(recUnits * navPerUnit, 4);
                transferEntities.Add(new MiUnitTransaction
                {
                    Id = Guid.NewGuid(),
                    DocumentNumber = await sequenceService.NextAsync("MI_UR_TRF", "TRF", ct: ct),
                    EntryDate = req.EntryDate,
                    NavDate = req.NavDate,
                    PaymentDate = req.PaymentDate ?? req.NavDate,
                    TransactionType = MiUnitTransactionType.UnitTransfer,
                    TransactionChannel = req.TransactionChannel,
                    FundId = fund.Id,
                    FundCashAccountId = resolvedFundCashId,
                    TransferGroupId = transferGroupId,
                    TransferDirection = "IN",
                    CounterpartClientId = client.Id,
                    FundClientId = recClient.Id,
                    AgentId = req.AgentId ?? recClient.AgentId,
                    CurrencyId = fund.CurrencyId,
                    InputMode = MiUnitInputMode.Unit,
                    GrossAmount = recGross,
                    FeeType = MiFeeType.Amount,
                    FeeCalculationType = MiFeeCalculationType.Include,
                    FeePct = 0m,
                    FeeAmount = 0m,
                    NetAmount = recGross,
                    TotalCashAmount = 0m,
                    NavPerUnit = navPerUnit,
                    EstimatedUnits = recUnits,
                    SettledUnits = recUnits,
                    PaymentMethod = "InternalTransfer",
                    TransferType = req.TransferType ?? "UnitTransfer",
                    TransactionSubType = "TransferUnit",
                    SinvestReference = req.SinvestReference?.Trim(),
                    Description = recRemarks?.Trim() ?? $"Unit Transfer In from {client.ClientCode} ({client.DisplayName})",
                    IsHighRiskBreached = recClient.IsWatchlistFlagged,
                    BreachReason = recClient.IsWatchlistFlagged ? $"Recipient Client Watchlist Flagged ({recClient.WatchlistMatchSummary})" : null
                });
            }

            dbContext.MiUnitTransactions.AddRange(transferEntities);
            await dbContext.SaveChangesAsync(ct);

            if (req.SubmitImmediately)
            {
                foreach (var te in transferEntities)
                {
                    await refService.ApplyWorkflowActionAsync(
                        te, "SUBMIT", MenuUnitTrx,
                        $"UnitTransfer ({te.TransferDirection}) {te.DocumentNumber}",
                        $"Fund {fund.FundCode} | Units {te.SettledUnits:N4}",
                        null, ct);
                }
            }

            var tIds = transferEntities.Select(x => x.Id).ToHashSet();
            var tLoaded = await GetUnitTransactionsAsync(null, null, null, null, null, null, null, ct);
            return tLoaded.Where(x => tIds.Contains(x.Id)).ToList();
        }

        // Standard Subscription / Redemption / SwitchingOut flow
        decimal inputValue = req.InputValue;
        if (req.InputMode == MiUnitInputMode.AllUnit)
        {
            if (req.TransactionType == MiUnitTransactionType.Subscription)
                throw new ValidationException("AllUnit input mode is only valid for Redemption or Switching.");
            if (currentUnits <= 0)
                throw new ValidationException("Client has no available units to redeem/switch all.");
            inputValue = currentUnits;
        }
        else if (inputValue <= 0)
        {
            throw new ValidationException("Transaction amount / unit value must be greater than zero.");
        }

        // Compute Gross, Fee, Net, TotalCash, and Units using Fund's rounding precision & mode
        decimal grossAmount, feePct = 0m, feeAmount, netAmount, totalCashAmount, units;

        if (req.InputMode == MiUnitInputMode.Amount)
        {
            grossAmount = Math.Round(inputValue, 4);
            if (req.FeeType == MiFeeType.Percent)
            {
                feePct = req.FeeInputValue;
                if (req.FeeCalculationType == MiFeeCalculationType.Include)
                {
                    netAmount = Math.Round(grossAmount / (1m + (feePct / 100m)), 4);
                    feeAmount = grossAmount - netAmount;
                    totalCashAmount = grossAmount;
                }
                else
                {
                    feeAmount = Math.Round(grossAmount * (feePct / 100m), 4);
                    netAmount = grossAmount;
                    totalCashAmount = grossAmount + feeAmount;
                }
            }
            else
            {
                feeAmount = Math.Round(req.FeeInputValue, 4);
                feePct = grossAmount > 0 ? Math.Round((feeAmount / grossAmount) * 100m, 4) : 0m;
                if (req.FeeCalculationType == MiFeeCalculationType.Include)
                {
                    netAmount = Math.Max(0, grossAmount - feeAmount);
                    totalCashAmount = grossAmount;
                }
                else
                {
                    netAmount = grossAmount;
                    totalCashAmount = grossAmount + feeAmount;
                }
            }
            units = ApplyRounding(netAmount / navPerUnit, fund.UnitDecimalPlaces, fund.UnitRoundingMode);
        }
        else
        {
            // Unit or AllUnit mode
            units = req.InputMode == MiUnitInputMode.AllUnit
                ? currentUnits
                : ApplyRounding(inputValue, fund.UnitDecimalPlaces, fund.UnitRoundingMode);
            grossAmount = Math.Round(units * navPerUnit, 4);
            if (req.FeeType == MiFeeType.Percent)
            {
                feePct = req.FeeInputValue;
                feeAmount = Math.Round(grossAmount * (feePct / 100m), 4);
            }
            else
            {
                feeAmount = Math.Round(req.FeeInputValue, 4);
                feePct = grossAmount > 0 ? Math.Round((feeAmount / grossAmount) * 100m, 4) : 0m;
            }
            netAmount = Math.Max(0, grossAmount - feeAmount);
            totalCashAmount = netAmount;
        }

        // Strict Available Unit Balance check for Partial Redemption & SwitchingOut (#73656748)
        if (req.TransactionType is MiUnitTransactionType.Redemption or MiUnitTransactionType.SwitchingOut &&
            units > currentUnits + 0.000001m)
        {
            throw new ValidationException($"Insufficient unit balance on Fund '{fund.FundCode}': requested {units:N4} units exceeds available {currentUnits:N4} units.");
        }

        // Pre-Check High Risk, Risk Profile Mismatch & Fund Threshold Breach Engine (Freedcamp #64641342, #64652644)
        var breachReasons = new List<string>();
        if (client.IsWatchlistFlagged)
            breachReasons.Add($"Client Watchlist Flagged ({client.WatchlistMatchSummary})");
        if (fund.IsHighRiskInvestment)
            breachReasons.Add($"Fund '{fund.FundCode}' is flagged High-Risk Investment");

        var fundRiskRule = await dbContext.MiFundRiskProfileRules.AsNoTracking()
            .Include(r => r.RiskAppetiteTier)
            .FirstOrDefaultAsync(r => r.FundId == fund.Id && r.ApprovalStatus == ApprovalStatus.Approved, ct);

        if (fundRiskRule is not null && client.EffectiveRiskTier is not null &&
            client.EffectiveRiskTier.RiskLevelOrder < fundRiskRule.RiskAppetiteTier.RiskLevelOrder)
        {
            breachReasons.Add($"Risk Profile Mismatch: Investor ({client.EffectiveRiskTier.Code}) < Fund ({fundRiskRule.RiskAppetiteTier.Code})");
        }

        // Fund Threshold Checks (trigger HighRiskMonitoring Breach without blocking Draft save)
        if (req.TransactionType == MiUnitTransactionType.Subscription)
        {
            bool isInitial = currentUnits <= 0m;
            if (isInitial && fund.MinInitialSubscription > 0 && grossAmount < fund.MinInitialSubscription)
                breachReasons.Add($"Below Min Initial Subscription ({grossAmount:N2} < {fund.MinInitialSubscription:N2})");
            else if (!isInitial && fund.MinSubsequentSubscription > 0 && grossAmount < fund.MinSubsequentSubscription)
                breachReasons.Add($"Below Min Subsequent Subscription ({grossAmount:N2} < {fund.MinSubsequentSubscription:N2})");
        }
        else if (req.TransactionType == MiUnitTransactionType.Redemption)
        {
            if (fund.MinRedemptionAmount > 0 && req.InputMode != MiUnitInputMode.AllUnit && grossAmount < fund.MinRedemptionAmount)
                breachReasons.Add($"Below Min Redemption Amount ({grossAmount:N2} < {fund.MinRedemptionAmount:N2})");

            var remainingUnits = Math.Max(0m, currentUnits - units);
            if (req.InputMode != MiUnitInputMode.AllUnit && remainingUnits > 0m)
            {
                if (fund.MinRemainingBalanceUnits > 0 && remainingUnits < fund.MinRemainingBalanceUnits)
                    breachReasons.Add($"Remaining Balance ({remainingUnits:N4} units) below Fund minimum ({fund.MinRemainingBalanceUnits:N4} units)");
                var remainingAmt = remainingUnits * navPerUnit;
                if (fund.MinRemainingBalanceAmount > 0 && remainingAmt < fund.MinRemainingBalanceAmount)
                    breachReasons.Add($"Remaining Balance ({remainingAmt:N2}) below Fund minimum ({fund.MinRemainingBalanceAmount:N2})");
            }

            if (fund.MaxRedemptionPerDayAmount is > 0)
            {
                var todayRedempSum = await dbContext.MiUnitTransactions.AsNoTracking()
                    .Where(t => t.FundId == fund.Id && t.NavDate == req.NavDate &&
                                t.TransactionType == MiUnitTransactionType.Redemption &&
                                t.ApprovalStatus != ApprovalStatus.Void && t.ApprovalStatus != ApprovalStatus.Rejected)
                    .SumAsync(t => (decimal?)t.GrossAmount, ct) ?? 0m;
                if (todayRedempSum + grossAmount > fund.MaxRedemptionPerDayAmount.Value)
                    breachReasons.Add($"Daily Redemption ({todayRedempSum + grossAmount:N2}) exceeds Fund Max/Day ({fund.MaxRedemptionPerDayAmount.Value:N2})");
            }
        }
        else if (req.TransactionType == MiUnitTransactionType.SwitchingOut)
        {
            if (fund.MinSwitchOutAmount > 0 && req.InputMode != MiUnitInputMode.AllUnit && grossAmount < fund.MinSwitchOutAmount)
                breachReasons.Add($"Below Min Switch Out Amount ({grossAmount:N2} < {fund.MinSwitchOutAmount:N2})");

            var remainingUnits = Math.Max(0m, currentUnits - units);
            if (req.InputMode != MiUnitInputMode.AllUnit && remainingUnits > 0m && fund.MinRemainingBalanceUnits > 0 && remainingUnits < fund.MinRemainingBalanceUnits)
                breachReasons.Add($"Remaining Balance after Switch ({remainingUnits:N4} units) below Fund minimum ({fund.MinRemainingBalanceUnits:N4} units)");

            if (fund.MaxSwitchingPerDayAmount is > 0)
            {
                var todaySwitchSum = await dbContext.MiUnitTransactions.AsNoTracking()
                    .Where(t => t.FundId == fund.Id && t.NavDate == req.NavDate &&
                                t.TransactionType == MiUnitTransactionType.SwitchingOut &&
                                t.ApprovalStatus != ApprovalStatus.Void && t.ApprovalStatus != ApprovalStatus.Rejected)
                    .SumAsync(t => (decimal?)t.GrossAmount, ct) ?? 0m;
                if (todaySwitchSum + grossAmount > fund.MaxSwitchingPerDayAmount.Value)
                    breachReasons.Add($"Daily Switching ({todaySwitchSum + grossAmount:N2}) exceeds Fund Max/Day ({fund.MaxSwitchingPerDayAmount.Value:N2})");
            }
        }

        var createdEntities = new List<MiUnitTransaction>();

        if (req.TransactionType == MiUnitTransactionType.SwitchingOut)
        {
            if (!req.CounterpartFundId.HasValue || req.CounterpartFundId.Value == req.FundId)
                throw new ValidationException("Target Fund (Fund To) must be selected and different from Fund From for Switching.");

            var fundTo = await dbContext.MiFunds.AsNoTracking().Include(f => f.CashAccounts)
                .FirstOrDefaultAsync(f => f.Id == req.CounterpartFundId.Value, ct)
                ?? throw new NotFoundException("Target Fund (Fund To) not found.");

            if (fundTo.IsDormant || fundTo.ApprovalStatus != ApprovalStatus.Approved)
                throw new ValidationException($"Target Fund '{fundTo.FundCode}' is dormant or not approved.");
            if (fundTo.CurrencyId != fund.CurrencyId)
                throw new ValidationException($"Switching requires same currency ({fund.Currency.Code} != target fund currency).");
            if (fundTo.MinSwitchInAmount > 0 && netAmount < fundTo.MinSwitchInAmount)
                breachReasons.Add($"Net Switch-In ({netAmount:N2}) below Target Fund Min Switch-In ({fundTo.MinSwitchInAmount:N2})");

            var isBreachedSw = breachReasons.Count > 0;
            var breachTextSw = isBreachedSw ? string.Join("; ", breachReasons) : null;

            var pairId = Guid.NewGuid();
            var navTo = req.CounterpartNavPerUnit is > 0
                ? req.CounterpartNavPerUnit.Value
                : (await ResolveNavWithSourceAsync(fundTo.Id, req.NavDate, ct)).Nav;

            var resolvedTargetCashId = req.CounterpartCashAccountId
                ?? fundTo.CashAccounts.FirstOrDefault(c => c.Purpose == MiCashAccountPurpose.Subscription)?.Id
                ?? fundTo.CashAccounts.FirstOrDefault()?.Id;

            var swOut = new MiUnitTransaction
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_UR_SWO", "SWO", ct: ct),
                EntryDate = req.EntryDate,
                NavDate = req.NavDate,
                PaymentDate = resolvedPaymentDate ?? req.NavDate,
                TransactionType = MiUnitTransactionType.SwitchingOut,
                TransactionChannel = req.TransactionChannel,
                FundId = fund.Id,
                FundCashAccountId = resolvedFundCashId,
                CounterpartFundId = fundTo.Id,
                CounterpartCashAccountId = resolvedTargetCashId,
                LinkedSwitchPairId = pairId,
                FundClientId = client.Id,
                AgentId = req.AgentId ?? client.AgentId,
                CurrencyId = fund.CurrencyId,
                InputMode = req.InputMode,
                GrossAmount = grossAmount,
                FeeType = req.FeeType,
                FeeCalculationType = req.FeeCalculationType,
                FeePct = feePct,
                FeeAmount = feeAmount,
                NetAmount = netAmount,
                TotalCashAmount = grossAmount,
                NavPerUnit = navPerUnit,
                EstimatedUnits = units,
                SettledUnits = units,
                PaymentMethod = req.PaymentMethod ?? "InternalSwitch",
                TransferType = req.TransferType,
                SinvestReference = req.SinvestReference?.Trim(),
                Description = req.Description?.Trim() ?? $"Switching Out {fund.FundCode} -> {fundTo.FundCode}",
                IsHighRiskBreached = isBreachedSw,
                BreachReason = breachTextSw
            };

            var swInUnits = ApplyRounding(netAmount / navTo, fundTo.UnitDecimalPlaces, fundTo.UnitRoundingMode);
            var swIn = new MiUnitTransaction
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_UR_SWI", "SWI", ct: ct),
                EntryDate = req.EntryDate,
                NavDate = req.NavDate,
                PaymentDate = resolvedPaymentDate ?? req.NavDate,
                TransactionType = MiUnitTransactionType.SwitchingIn,
                TransactionChannel = req.TransactionChannel,
                FundId = fundTo.Id,
                FundCashAccountId = resolvedTargetCashId,
                CounterpartFundId = fund.Id,
                CounterpartCashAccountId = resolvedFundCashId,
                LinkedSwitchPairId = pairId,
                FundClientId = client.Id,
                AgentId = req.AgentId ?? client.AgentId,
                CurrencyId = fundTo.CurrencyId,
                InputMode = MiUnitInputMode.Amount,
                GrossAmount = netAmount,
                FeeType = MiFeeType.Percent,
                FeeCalculationType = MiFeeCalculationType.Include,
                FeePct = 0m,
                FeeAmount = 0m,
                NetAmount = netAmount,
                TotalCashAmount = netAmount,
                NavPerUnit = navTo,
                EstimatedUnits = swInUnits,
                SettledUnits = swInUnits,
                PaymentMethod = "InternalSwitch",
                TransferType = req.TransferType,
                SinvestReference = req.SinvestReference?.Trim(),
                Description = req.Description?.Trim() ?? $"Switching In {fund.FundCode} -> {fundTo.FundCode}",
                IsHighRiskBreached = isBreachedSw,
                BreachReason = breachTextSw
            };

            dbContext.MiUnitTransactions.AddRange(swOut, swIn);
            createdEntities.Add(swOut);
            createdEntities.Add(swIn);
        }
        else
        {
            var isBreached = breachReasons.Count > 0;
            var breachText = isBreached ? string.Join("; ", breachReasons) : null;

            var prefix = req.TransactionType switch
            {
                MiUnitTransactionType.Subscription => "SUB",
                MiUnitTransactionType.Redemption => "RED",
                _ => "URT"
            };

            var trx = new MiUnitTransaction
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync($"MI_UR_{prefix}", prefix, ct: ct),
                EntryDate = req.EntryDate,
                NavDate = req.NavDate,
                PaymentDate = resolvedPaymentDate,
                TransactionType = req.TransactionType,
                TransactionChannel = req.TransactionChannel,
                FundId = fund.Id,
                FundCashAccountId = resolvedFundCashId,
                FundClientId = client.Id,
                ClientBankAccountId = resolvedClientBankId,
                AgentId = req.AgentId ?? client.AgentId,
                CurrencyId = fund.CurrencyId,
                InputMode = req.InputMode,
                GrossAmount = grossAmount,
                FeeType = req.FeeType,
                FeeCalculationType = req.FeeCalculationType,
                FeePct = feePct,
                FeeAmount = feeAmount,
                TaxAmount = Math.Max(0m, Math.Round(req.TaxAmount, 4)),
                NetAmount = netAmount,
                TotalCashAmount = totalCashAmount,
                NavPerUnit = navPerUnit,
                EstimatedUnits = units,
                SettledUnits = units,
                PaymentMethod = string.IsNullOrWhiteSpace(req.PaymentMethod) ? "BankTransfer" : req.PaymentMethod.Trim(),
                TransferType = req.TransferType?.Trim(),
                SinvestReference = req.SinvestReference?.Trim(),
                Description = req.Description?.Trim(),
                IsHighRiskBreached = isBreached,
                BreachReason = breachText
            };

            dbContext.MiUnitTransactions.Add(trx);
            createdEntities.Add(trx);
        }

        await dbContext.SaveChangesAsync(ct);

        if (req.SubmitImmediately)
        {
            foreach (var e in createdEntities)
            {
                await refService.ApplyWorkflowActionAsync(
                    e, "SUBMIT", MenuUnitTrx,
                    $"{e.TransactionType} {e.DocumentNumber} — {client.DisplayName}",
                    $"Fund {fund.FundCode} | Net {e.NetAmount:N2} | Units {e.SettledUnits:N4}" + (e.IsHighRiskBreached ? " | BREACH!" : ""),
                    null, ct);
            }
        }

        var ids = createdEntities.Select(x => x.Id).ToHashSet();
        var loaded = await GetUnitTransactionsAsync(null, null, null, null, null, null, null, ct);
        return loaded.Where(x => ids.Contains(x.Id)).ToList();
    }

    public async Task<MiUnitTransactionDto> WorkflowUnitTransactionAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiUnitTransactions.Include(x => x.Fund).Include(x => x.FundClient)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Unit transaction not found.");

        await refService.ApplyWorkflowActionAsync(
            e, action, MenuUnitTrx,
            $"{e.TransactionType} {e.DocumentNumber} — {e.FundClient.DisplayName}",
            $"Fund {e.Fund.FundCode} | Net {e.NetAmount:N2}",
            remarks, ct);

        return (await GetUnitTransactionsAsync(null, null, null, null, null, null, null, ct)).First(x => x.Id == id);
    }

    public async Task<MiUnitTransactionDto> UpdateUnitTransactionAsync(Guid id, CreateMiUnitTransactionRequest req, CancellationToken ct)
    {
        var existing = await dbContext.MiUnitTransactions.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Unit transaction not found.");
        if (!existing.IsEditable)
            throw new ConflictException("Only Draft unit transactions can be edited.");
        if (existing.TransactionType == MiUnitTransactionType.UnitTransfer)
            throw new ConflictException("Unit Transfer transactions cannot be edited in-place; void and recreate instead.");

        var fund = await dbContext.MiFunds.AsNoTracking().Include(f => f.Currency).Include(f => f.CashAccounts)
            .FirstOrDefaultAsync(f => f.Id == req.FundId, ct) ?? throw new NotFoundException("Fund not found.");
        if (fund.IsDormant) throw new ValidationException($"Fund '{fund.FundCode}' is dormant.");

        var client = await dbContext.MiFundClients.AsNoTracking().Include(c => c.BankAccounts)
            .FirstOrDefaultAsync(c => c.Id == req.FundClientId, ct) ?? throw new NotFoundException("Fund client not found.");
        if (client.IsSuspended) throw new ConflictException($"Client '{client.ClientCode}' is suspended.");

        if (req.PaymentDate.HasValue && req.PaymentDate.Value < req.NavDate)
            throw new ValidationException("Payment Date cannot be earlier than NAV Date.");
        if (req.InputMode != MiUnitInputMode.AllUnit && req.InputValue <= 0)
            throw new ValidationException("Transaction amount / unit value must be greater than zero.");

        var navPerUnit = req.OverrideNavPerUnit is > 0
            ? req.OverrideNavPerUnit.Value
            : (await ResolveNavWithSourceAsync(fund.Id, req.NavDate, ct)).Nav;

        var currentUnits = await ResolveClientUnitBalanceAsync(fund.Id, client.Id, req.NavDate, ct);
        decimal inputVal = req.InputMode == MiUnitInputMode.AllUnit ? currentUnits : req.InputValue;
        decimal gross, feePct, feeAmt, net, totalCash, units;

        if (req.InputMode == MiUnitInputMode.Amount)
        {
            gross = Math.Round(inputVal, 4);
            if (req.FeeType == MiFeeType.Percent)
            {
                feePct = req.FeeInputValue;
                if (req.FeeCalculationType == MiFeeCalculationType.Include)
                {
                    net = Math.Round(gross / (1m + (feePct / 100m)), 4);
                    feeAmt = gross - net;
                    totalCash = gross;
                }
                else
                {
                    feeAmt = Math.Round(gross * (feePct / 100m), 4);
                    net = gross;
                    totalCash = gross + feeAmt;
                }
            }
            else
            {
                feeAmt = Math.Round(req.FeeInputValue, 4);
                feePct = gross > 0 ? Math.Round((feeAmt / gross) * 100m, 4) : 0m;
                net = req.FeeCalculationType == MiFeeCalculationType.Include ? Math.Max(0, gross - feeAmt) : gross;
                totalCash = req.FeeCalculationType == MiFeeCalculationType.Include ? gross : gross + feeAmt;
            }
            units = ApplyRounding(net / navPerUnit, fund.UnitDecimalPlaces, fund.UnitRoundingMode);
        }
        else
        {
            units = req.InputMode == MiUnitInputMode.AllUnit ? currentUnits : ApplyRounding(inputVal, fund.UnitDecimalPlaces, fund.UnitRoundingMode);
            gross = Math.Round(units * navPerUnit, 4);
            feePct = req.FeeType == MiFeeType.Percent ? req.FeeInputValue : (gross > 0 ? Math.Round((req.FeeInputValue / gross) * 100m, 4) : 0m);
            feeAmt = req.FeeType == MiFeeType.Percent ? Math.Round(gross * (feePct / 100m), 4) : Math.Round(req.FeeInputValue, 4);
            net = Math.Max(0, gross - feeAmt);
            totalCash = net;
        }

        existing.EntryDate = req.EntryDate;
        existing.NavDate = req.NavDate;
        existing.PaymentDate = req.PaymentDate ?? existing.PaymentDate;
        existing.FundId = req.FundId;
        existing.FundCashAccountId = req.FundCashAccountId ?? existing.FundCashAccountId;
        existing.FundClientId = req.FundClientId;
        existing.ClientBankAccountId = req.ClientBankAccountId ?? existing.ClientBankAccountId;
        existing.AgentId = req.AgentId ?? client.AgentId;
        existing.CurrencyId = fund.CurrencyId;
        existing.InputMode = req.InputMode;
        existing.GrossAmount = gross;
        existing.FeeType = req.FeeType;
        existing.FeeCalculationType = req.FeeCalculationType;
        existing.FeePct = feePct;
        existing.FeeAmount = feeAmt;
        existing.TaxAmount = Math.Max(0m, Math.Round(req.TaxAmount, 4));
        existing.NetAmount = net;
        existing.TotalCashAmount = totalCash;
        existing.NavPerUnit = navPerUnit;
        existing.EstimatedUnits = units;
        existing.SettledUnits = units;
        existing.PaymentMethod = string.IsNullOrWhiteSpace(req.PaymentMethod) ? existing.PaymentMethod : req.PaymentMethod.Trim();
        existing.TransferType = req.TransferType?.Trim();
        existing.SinvestReference = req.SinvestReference?.Trim();
        existing.Description = req.Description?.Trim();

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && existing.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(existing, "SUBMIT", MenuUnitTrx, $"{existing.TransactionType} {existing.DocumentNumber}", $"Fund {fund.FundCode}", null, ct);

        return (await GetUnitTransactionsAsync(null, null, null, null, null, null, null, ct)).First(x => x.Id == id);
    }

    public async Task<MiUnitTransactionDto> PostUnitTransactionAsync(Guid id, CancellationToken ct)
    {
        var e = await dbContext.MiUnitTransactions.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Unit transaction not found.");
        if (e.ApprovalStatus != ApprovalStatus.Approved)
            throw new ConflictException("Unit transaction must be Approved before Posting.");
        if (e.PostingStatus == MiPostingStatus.Posted)
            throw new ConflictException("Unit transaction is already Posted.");

        var now = DateTime.UtcNow;
        var actor = currentUser.Username ?? "SYSTEM";
        e.PostingStatus = MiPostingStatus.Posted;
        e.PostedAt = now;
        e.PostedBy = actor;

        if (e.LinkedSwitchPairId.HasValue)
        {
            var pair = await dbContext.MiUnitTransactions
                .Where(x => x.LinkedSwitchPairId == e.LinkedSwitchPairId && x.Id != e.Id && x.ApprovalStatus == ApprovalStatus.Approved)
                .ToListAsync(ct);
            foreach (var p in pair)
            {
                p.PostingStatus = MiPostingStatus.Posted;
                p.PostedAt = now;
                p.PostedBy = actor;
            }
        }

        await dbContext.SaveChangesAsync(ct);
        return (await GetUnitTransactionsAsync(null, null, null, null, null, null, null, ct)).First(x => x.Id == id);
    }

    /// <summary>
    /// Revise Posted/Approved Unit Transaction.
    /// Implements Freedcamp #69796994 &amp; #69797000:
    /// - Transfer Unit IN cannot be revised directly (must revise from Transfer Unit OUT).
    /// - Revising Transfer Unit OUT returns OUT to Draft/Revised and auto-voids all linked IN recipient rows.
    /// </summary>
    public async Task<MiUnitTransactionDto> ReviseUnitTransactionAsync(Guid id, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiUnitTransactions.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Unit transaction not found.");

        if (e.TransactionType == MiUnitTransactionType.UnitTransfer &&
            string.Equals(e.TransferDirection, "IN", StringComparison.OrdinalIgnoreCase))
        {
            throw new ConflictException("Unit Transfer IN cannot be revised directly. Please revise the source Unit Transfer OUT transaction.");
        }

        var now = DateTime.UtcNow;
        var actor = currentUser.Username ?? "SYSTEM";

        e.ApprovalStatus = ApprovalStatus.Draft;
        e.PostingStatus = MiPostingStatus.Revised;
        e.RevisedAt = now;
        e.RevisedBy = actor;
        e.StatusRemarks = string.IsNullOrWhiteSpace(remarks) ? "Revised to Draft" : remarks.Trim();

        if (e.TransactionType == MiUnitTransactionType.UnitTransfer && e.TransferGroupId.HasValue)
        {
            var linkedIn = await dbContext.MiUnitTransactions
                .Where(x => x.TransferGroupId == e.TransferGroupId && x.Id != e.Id && x.TransferDirection == "IN")
                .ToListAsync(ct);
            foreach (var rec in linkedIn)
            {
                rec.ApprovalStatus = ApprovalStatus.Void;
                rec.PostingStatus = MiPostingStatus.Voided;
                rec.RevisedAt = now;
                rec.RevisedBy = actor;
                rec.StatusRemarks = $"Auto-voided due to Revise of source {e.DocumentNumber}";
            }
        }
        else if (e.LinkedSwitchPairId.HasValue)
        {
            var pair = await dbContext.MiUnitTransactions
                .Where(x => x.LinkedSwitchPairId == e.LinkedSwitchPairId && x.Id != e.Id)
                .ToListAsync(ct);
            foreach (var p in pair)
            {
                p.ApprovalStatus = ApprovalStatus.Draft;
                p.PostingStatus = MiPostingStatus.Revised;
                p.RevisedAt = now;
                p.RevisedBy = actor;
                p.StatusRemarks = e.StatusRemarks;
            }
        }

        await dbContext.SaveChangesAsync(ct);
        return (await GetUnitTransactionsAsync(null, null, null, null, null, null, null, ct)).First(x => x.Id == id);
    }

    public async Task<MiTextExportFileDto> ExportUnitTransactionsAsync(
        string format, MiUnitTransactionType? type, DateOnly? dateFrom, DateOnly? dateTo, Guid? fundId, CancellationToken ct)
    {
        var q = dbContext.MiUnitTransactions.AsNoTracking()
            .Include(x => x.Fund)
            .Include(x => x.CounterpartFund)
            .Include(x => x.FundClient)
            .Include(x => x.ClientBankAccount).ThenInclude(b => b!.Bank)
            .Include(x => x.Currency)
            .Where(x => x.ApprovalStatus != ApprovalStatus.Void);
        if (type.HasValue) q = q.Where(x => x.TransactionType == type.Value);
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);
        if (dateFrom.HasValue) q = q.Where(x => x.NavDate >= dateFrom.Value);
        if (dateTo.HasValue) q = q.Where(x => x.NavDate <= dateTo.Value);

        var rows = await q.OrderBy(x => x.NavDate).ThenBy(x => x.DocumentNumber).ToListAsync(ct);
        var fmt = (format ?? "SINVEST").Trim().ToUpperInvariant();
        var typeTag = type?.ToString() ?? "ALL";
        var sb = new System.Text.StringBuilder();

        if (fmt == "BATCH_AMOUNT")
        {
            sb.AppendLine("DOC_NO,NAV_DATE,PAYMENT_DATE,TYPE,FUND_CODE,CLIENT_ID,CLIENT_SID,IFUA,CLIENT_NAME,GROSS_AMOUNT,FEE_AMOUNT,NET_AMOUNT,UNITS,BANK_ACC_NO,BANK_ACC_NAME");
            foreach (var r in rows)
            {
                sb.AppendLine(string.Join(',',
                    r.DocumentNumber, r.NavDate.ToString("yyyy-MM-dd"), r.PaymentDate?.ToString("yyyy-MM-dd") ?? "",
                    r.TransactionType, r.Fund.FundCode, r.FundClient.ClientCode, r.FundClient.SidNumber ?? "",
                    r.FundClient.IfuaNumber ?? "", $"\"{r.FundClient.DisplayName.Replace("\"", "\"\"")}\"",
                    r.GrossAmount.ToString("F4"), r.FeeAmount.ToString("F4"), r.NetAmount.ToString("F4"), r.SettledUnits.ToString("F6"),
                    r.ClientBankAccount?.AccountNumber ?? "", $"\"{(r.ClientBankAccount?.AccountHolderName ?? "").Replace("\"", "\"\"")}\""));
            }
            return new MiTextExportFileDto($"BATCH_{typeTag}_{DateTime.UtcNow:yyyyMMddHHmm}.csv", "text/csv", sb.ToString(), rows.Count);
        }

        // S-INVEST PTP pipe-delimited format (#64029270, #64029321, #66623428, #66628612)
        if (type == MiUnitTransactionType.Redemption)
        {
            sb.AppendLine("TRX_DATE|TRX_TYPE|REF_NO|IFUA|FUND_SINVEST|CURRENCY|INPUT_MODE|AMOUNT|UNITS|FEE_PCT|FEE_AMT|PAYMENT_DATE|BANK_BIC|BI_MEMBER_CODE|BANK_ACCOUNT_NO");
            foreach (var r in rows)
            {
                sb.AppendLine(string.Join('|',
                    r.NavDate.ToString("yyyyMMdd"), "RED", r.SinvestReference ?? r.DocumentNumber,
                    r.FundClient.IfuaNumber ?? r.FundClient.ClientCode,
                    r.Fund.SinvestCode ?? r.Fund.FundCode, r.Currency.Code,
                    r.InputMode, r.GrossAmount.ToString("F4"), r.SettledUnits.ToString("F6"),
                    r.FeePct.ToString("F4"), r.FeeAmount.ToString("F4"),
                    r.PaymentDate?.ToString("yyyyMMdd") ?? r.NavDate.ToString("yyyyMMdd"),
                    r.ClientBankAccount?.BicCode ?? "", r.ClientBankAccount?.BiMemberCode ?? "",
                    r.ClientBankAccount?.AccountNumber ?? ""));
            }
        }
        else if (type == MiUnitTransactionType.SwitchingOut)
        {
            // Freedcamp #66628612: Switching S-INVEST export omits Col 3 Reference No
            sb.AppendLine("TRX_DATE|TRX_TYPE|IFUA|FUND_FROM|FUND_TO|CURRENCY|UNITS|AMOUNT|FEE_PCT|FEE_AMT");
            foreach (var r in rows)
            {
                sb.AppendLine(string.Join('|',
                    r.NavDate.ToString("yyyyMMdd"), "SWC",
                    r.FundClient.IfuaNumber ?? r.FundClient.ClientCode,
                    r.Fund.SinvestCode ?? r.Fund.FundCode,
                    r.CounterpartFund?.SinvestCode ?? r.CounterpartFund?.FundCode ?? "",
                    r.Currency.Code, r.SettledUnits.ToString("F6"), r.GrossAmount.ToString("F4"),
                    r.FeePct.ToString("F4"), r.FeeAmount.ToString("F4")));
            }
        }
        else
        {
            sb.AppendLine("TRX_DATE|TRX_TYPE|REF_NO|IFUA|FUND_SINVEST|CURRENCY|GROSS_AMOUNT|FEE_PCT|FEE_AMT|NET_AMOUNT|UNITS");
            foreach (var r in rows)
            {
                sb.AppendLine(string.Join('|',
                    r.NavDate.ToString("yyyyMMdd"), "SUB", r.SinvestReference ?? r.DocumentNumber,
                    r.FundClient.IfuaNumber ?? r.FundClient.ClientCode,
                    r.Fund.SinvestCode ?? r.Fund.FundCode, r.Currency.Code,
                    r.GrossAmount.ToString("F4"), r.FeePct.ToString("F4"), r.FeeAmount.ToString("F4"),
                    r.NetAmount.ToString("F4"), r.SettledUnits.ToString("F6")));
            }
        }

        return new MiTextExportFileDto($"SINVEST_{typeTag}_{DateTime.UtcNow:yyyyMMddHHmm}.txt", "text/plain", sb.ToString(), rows.Count);
    }

    /// <summary>
    /// Bulk Import Unit Transactions from CSV / Pipe-delimited text (#70041021, #70055079, #72090380).
    /// Format: NavDate|FundCode|ClientCodeOrIFUA|AmountOrUnits|FeePct|SinvestRef[|TargetFundCode]
    /// </summary>
    public async Task<ImportUnitTrxResultDto> ImportUnitTransactionsTextAsync(ImportUnitTrxTextRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.RawText))
            throw new ValidationException("Import content cannot be empty.");

        var funds = await dbContext.MiFunds.AsNoTracking().ToListAsync(ct);
        var clients = await dbContext.MiFundClients.AsNoTracking().ToListAsync(ct);

        int imported = 0, skipped = 0;
        var messages = new List<string>();
        var lines = req.RawText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("NAV_DATE", StringComparison.OrdinalIgnoreCase) || line.StartsWith("TRX_DATE", StringComparison.OrdinalIgnoreCase))
                continue;

            var sep = line.Contains('|') ? '|' : (line.Contains('\t') ? '\t' : ',');
            var cols = line.Split(sep).Select(c => c.Trim()).ToArray();
            if (cols.Length < 4)
            {
                skipped++;
                messages.Add($"Invalid column count: '{line}'");
                continue;
            }

            if (!DateOnly.TryParse(cols[0], out var navDate) &&
                !DateOnly.TryParseExact(cols[0], "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out navDate))
            {
                skipped++;
                messages.Add($"Invalid NavDate '{cols[0]}'");
                continue;
            }

            var fundKey = cols[1];
            var clientKey = cols[2];
            if (!decimal.TryParse(cols[3], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var val) || val <= 0)
            {
                skipped++;
                messages.Add($"Invalid amount/units '{cols[3]}'");
                continue;
            }

            decimal feePct = 0m;
            if (cols.Length >= 5 && !string.IsNullOrWhiteSpace(cols[4]))
                decimal.TryParse(cols[4], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out feePct);
            var sinvRef = cols.Length >= 6 && !string.IsNullOrWhiteSpace(cols[5]) ? cols[5] : null;
            var targetFundKey = cols.Length >= 7 && !string.IsNullOrWhiteSpace(cols[6]) ? cols[6] : null;

            var fund = funds.FirstOrDefault(f => f.FundCode.Equals(fundKey, StringComparison.OrdinalIgnoreCase) || (f.SinvestCode != null && f.SinvestCode.Equals(fundKey, StringComparison.OrdinalIgnoreCase)));
            var client = clients.FirstOrDefault(c => c.ClientCode.Equals(clientKey, StringComparison.OrdinalIgnoreCase) || (c.IfuaNumber != null && c.IfuaNumber.Equals(clientKey, StringComparison.OrdinalIgnoreCase)) || (c.SidNumber != null && c.SidNumber.Equals(clientKey, StringComparison.OrdinalIgnoreCase)));
            var targetFund = string.IsNullOrWhiteSpace(targetFundKey) ? null : funds.FirstOrDefault(f => f.FundCode.Equals(targetFundKey, StringComparison.OrdinalIgnoreCase) || (f.SinvestCode != null && f.SinvestCode.Equals(targetFundKey, StringComparison.OrdinalIgnoreCase)));

            if (fund is null || client is null)
            {
                skipped++;
                messages.Add($"Unresolved Fund '{fundKey}' or Client '{clientKey}'.");
                continue;
            }

            // Freedcamp #72090380: skip if duplicate (SinvestReference, NavDate) already active
            if (!string.IsNullOrWhiteSpace(sinvRef))
            {
                var dup = await dbContext.MiUnitTransactions.AsNoTracking()
                    .AnyAsync(t => t.SinvestReference == sinvRef && t.NavDate == navDate && t.ApprovalStatus != ApprovalStatus.Void, ct);
                if (dup)
                {
                    skipped++;
                    messages.Add($"Skipped duplicate S-INVEST Ref '{sinvRef}' on {navDate:yyyy-MM-dd}.");
                    continue;
                }
            }

            try
            {
                await CreateUnitTransactionAsync(new CreateMiUnitTransactionRequest(
                    EntryDate: navDate, NavDate: navDate, PaymentDate: null,
                    TransactionType: req.TransactionType, TransactionChannel: req.TransactionChannel,
                    FundId: fund.Id, FundCashAccountId: null,
                    CounterpartFundId: targetFund?.Id, CounterpartCashAccountId: null,
                    FundClientId: client.Id, ClientBankAccountId: null, AgentId: client.AgentId,
                    InputMode: req.TransactionType == MiUnitTransactionType.Subscription ? MiUnitInputMode.Amount : MiUnitInputMode.Unit,
                    InputValue: val, FeeType: MiFeeType.Percent, FeeCalculationType: MiFeeCalculationType.Include,
                    FeeInputValue: feePct, OverrideNavPerUnit: null, CounterpartNavPerUnit: null,
                    PaymentMethod: "BankTransfer", TransferType: "S-INVEST", SinvestReference: sinvRef,
                    Description: "Imported via Batch Text/CSV Upload", SubmitImmediately: req.SubmitImmediately
                ), ct);
                imported++;
            }
            catch (Exception ex)
            {
                skipped++;
                messages.Add($"Row '{sinvRef ?? clientKey}': {ex.Message}");
            }
        }

        return new ImportUnitTrxResultDto(imported, skipped, messages);
    }

    // =========================================================================
    // 2. APERD Import Staging & Promotion (Transaction From APERD)
    // =========================================================================
    public async Task<IReadOnlyList<MiAperdImportBatchDto>> GetAperdBatchesAsync(DateOnly? valueDate, CancellationToken ct)
    {
        var agentsByCode = (await dbContext.MiAgents.AsNoTracking().ToListAsync(ct))
            .ToDictionary(a => a.AgentCode, a => a.Name, StringComparer.OrdinalIgnoreCase);

        var q = dbContext.MiAperdImportBatches.AsNoTracking()
            .Include(b => b.Rows).ThenInclude(r => r.ResolvedFundClient)
            .AsQueryable();
        if (valueDate.HasValue) q = q.Where(b => b.ValueDate == valueDate.Value);

        var batches = await q.OrderByDescending(b => b.CreatedAt).ToListAsync(ct);

        return batches.Select(b => new MiAperdImportBatchDto(
            b.Id, b.BatchNumber, b.ValueDate, b.SellingAgentCode, b.FileName,
            b.TotalRows, b.ValidRows, b.PromotedRows, b.FailedRows, b.Notes, b.CreatedAt,
            b.Rows.OrderBy(r => r.SaReferenceNo).Select(r => new MiAperdStagingRowDto(
                r.Id, r.BatchId, r.ValueDate, r.PaymentDate,
                r.SellingAgentCode, agentsByCode.TryGetValue(r.SellingAgentCode, out var agName) ? agName : null,
                r.SaReferenceNo, r.ReferenceNo,
                r.FundCode, r.ResolvedFundId, r.CounterpartFundCode, r.ResolvedCounterpartFundId,
                r.ClientSid, r.IfuaNo, r.ResolvedFundClientId, r.ResolvedFundClient?.DisplayName,
                r.TransactionType, r.GrossAmount, r.FeePct, r.FeeAmount, r.NetAmount, r.UnitAmount,
                r.PaymentStatus, r.ProcessingStatus, r.ValidationError, r.PromotedUnitTransactionId)).ToList()
        )).ToList();
    }

    public async Task<MiAperdImportBatchDto> ImportAperdBatchAsync(CreateAperdImportBatchRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.SellingAgentCode) || req.Rows.Count == 0)
            throw new ValidationException("Selling Agent Code and at least one staging row are required.");

        var companyCodes = (await dbContext.MiCompanies.AsNoTracking().Select(c => c.Code).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var agentCodes = (await dbContext.MiAgents.AsNoTracking().Select(a => a.AgentCode).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Freedcamp #67884683: Exclude rows whose SA Code matches Company.Code (Direct transactions)
        var filteredRows = req.Rows.Where(r =>
        {
            var rowSa = string.IsNullOrWhiteSpace(r.RowSellingAgentCode) ? req.SellingAgentCode.Trim() : r.RowSellingAgentCode.Trim();
            return !companyCodes.Contains(rowSa);
        }).ToList();

        if (filteredRows.Count == 0)
            throw new ValidationException("All rows belonged to Company ID (Direct channel) and were excluded from APERD Staging.");

        // Freedcamp #66203842: Reject entire batch if any SA Code is not registered in MST_Agent
        var missingAgents = filteredRows
            .Select(r => (string.IsNullOrWhiteSpace(r.RowSellingAgentCode) ? req.SellingAgentCode : r.RowSellingAgentCode).Trim().ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(code => !agentCodes.Contains(code))
            .ToList();
        if (missingAgents.Count > 0)
            throw new ValidationException($"Selling Agent Code {string.Join(", ", missingAgents)} not found in Agent, please input Agent first.");

        var funds = await dbContext.MiFunds.AsNoTracking().ToListAsync(ct);
        var clients = await dbContext.MiFundClients.AsNoTracking().ToListAsync(ct);

        var batch = new MiAperdImportBatch
        {
            Id = Guid.NewGuid(),
            BatchNumber = await sequenceService.NextAsync("MI_APERD_BATCH", "APRD", ct: ct),
            ValueDate = req.ValueDate,
            SellingAgentCode = req.SellingAgentCode.Trim().ToUpperInvariant(),
            FileName = req.FileName?.Trim() ?? $"APERD_{req.SellingAgentCode}_{req.ValueDate:yyyyMMdd}.csv",
            TotalRows = filteredRows.Count,
            Notes = req.Notes?.Trim()
        };
        dbContext.MiAperdImportBatches.Add(batch);

        int validCount = 0, failedCount = 0;
        foreach (var row in filteredRows)
        {
            var rowSaCode = (string.IsNullOrWhiteSpace(row.RowSellingAgentCode) ? batch.SellingAgentCode : row.RowSellingAgentCode).Trim().ToUpperInvariant();
            var matchedFund = funds.FirstOrDefault(f =>
                f.FundCode.Equals(row.FundCode.Trim(), StringComparison.OrdinalIgnoreCase) ||
                (f.SinvestCode != null && f.SinvestCode.Equals(row.FundCode.Trim(), StringComparison.OrdinalIgnoreCase)));

            var matchedCounterpart = string.IsNullOrWhiteSpace(row.CounterpartFundCode) ? null : funds.FirstOrDefault(f =>
                f.FundCode.Equals(row.CounterpartFundCode.Trim(), StringComparison.OrdinalIgnoreCase) ||
                (f.SinvestCode != null && f.SinvestCode.Equals(row.CounterpartFundCode.Trim(), StringComparison.OrdinalIgnoreCase)));

            var matchedClient = clients.FirstOrDefault(c =>
                (!string.IsNullOrWhiteSpace(row.IfuaNo) && string.Equals(c.IfuaNumber, row.IfuaNo.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(row.ClientSid) && string.Equals(c.SidNumber, row.ClientSid.Trim(), StringComparison.OrdinalIgnoreCase)));

            var errors = new List<string>();
            if (matchedFund is null) errors.Add($"Unknown Fund '{row.FundCode}'");
            if (row.TransactionType == MiUnitTransactionType.SwitchingOut && matchedCounterpart is null)
                errors.Add($"Unknown Target Fund '{row.CounterpartFundCode}' for Switching");
            if (matchedClient is null) errors.Add($"Unknown Client SID/IFUA '{row.ClientSid ?? row.IfuaNo}'");
            if (row.GrossAmount <= 0 && (row.UnitAmount is null or <= 0)) errors.Add("Gross Amount or Unit Amount must be > 0");

            var isValid = errors.Count == 0;
            if (isValid) validCount++; else failedCount++;

            var computedFeeAmt = row.FeeAmount > 0 ? row.FeeAmount : (row.FeePct > 0 ? Math.Round(row.GrossAmount * (row.FeePct / 100m), 4) : 0m);
            var computedFeePct = row.FeePct > 0 ? row.FeePct : (row.GrossAmount > 0 ? Math.Round((computedFeeAmt / row.GrossAmount) * 100m, 4) : 0m);

            dbContext.MiAperdTransactionStagings.Add(new MiAperdTransactionStaging
            {
                Id = Guid.NewGuid(),
                BatchId = batch.Id,
                ValueDate = req.ValueDate,
                PaymentDate = row.PaymentDate ?? req.ValueDate,
                SellingAgentCode = rowSaCode,
                SaReferenceNo = row.SaReferenceNo.Trim(),
                ReferenceNo = row.ReferenceNo?.Trim(),
                FundCode = row.FundCode.Trim().ToUpperInvariant(),
                ResolvedFundId = matchedFund?.Id,
                CounterpartFundCode = row.CounterpartFundCode?.Trim().ToUpperInvariant(),
                ResolvedCounterpartFundId = matchedCounterpart?.Id,
                ClientSid = row.ClientSid?.Trim().ToUpperInvariant(),
                IfuaNo = row.IfuaNo?.Trim().ToUpperInvariant(),
                ResolvedFundClientId = matchedClient?.Id,
                TransactionType = row.TransactionType,
                GrossAmount = row.GrossAmount,
                FeePct = computedFeePct,
                FeeAmount = computedFeeAmt,
                NetAmount = Math.Max(0, row.GrossAmount - computedFeeAmt),
                UnitAmount = row.UnitAmount,
                PaymentStatus = row.PaymentStatus.Trim().ToUpperInvariant(),
                ProcessingStatus = isValid ? MiAperdStagingStatus.Validated : MiAperdStagingStatus.Failed,
                ValidationError = errors.Count > 0 ? string.Join("; ", errors) : null
            });
        }

        batch.ValidRows = validCount;
        batch.FailedRows = failedCount;
        await dbContext.SaveChangesAsync(ct);

        return (await GetAperdBatchesAsync(null, ct)).First(b => b.Id == batch.Id);
    }

    /// <summary>
    /// Parse uploaded CSV/Pipe/Tab APERD Staging text file.
    /// Columns: SaCode|SaRefNo|FundCode|IfuaOrSid|TrxType|GrossAmount|FeePct|FeeAmount|UnitAmount|PaymentStatus[|TargetFundCode]
    /// </summary>
    public async Task<MiAperdImportBatchDto> ImportAperdTextAsync(ImportAperdTextRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.RawText))
            throw new ValidationException("APERD upload content cannot be empty.");

        var rows = new List<ImportAperdRowInput>();
        var lines = req.RawText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        string? detectedSa = req.SellingAgentCode?.Trim();

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("SA_CODE", StringComparison.OrdinalIgnoreCase) || line.StartsWith("SELLING_AGENT", StringComparison.OrdinalIgnoreCase))
                continue;
            var sep = line.Contains('|') ? '|' : (line.Contains('\t') ? '\t' : ',');
            var c = line.Split(sep).Select(x => x.Trim()).ToArray();
            if (c.Length < 6) continue;

            var saCode = string.IsNullOrWhiteSpace(c[0]) ? (detectedSa ?? "") : c[0];
            detectedSa ??= saCode;
            var saRef = c[1];
            var fundCode = c[2];
            var ifuaOrSid = c[3];
            var trxType = Enum.TryParse<MiUnitTransactionType>(c[4], true, out var parsedType)
                ? parsedType
                : (c[4].Contains("RED", StringComparison.OrdinalIgnoreCase) ? MiUnitTransactionType.Redemption
                    : c[4].Contains("SW", StringComparison.OrdinalIgnoreCase) ? MiUnitTransactionType.SwitchingOut
                    : MiUnitTransactionType.Subscription);
            decimal.TryParse(c[5], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var gross);
            decimal feePct = 0m, feeAmt = 0m;
            decimal? unitAmt = null;
            if (c.Length >= 7) decimal.TryParse(c[6], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out feePct);
            if (c.Length >= 8) decimal.TryParse(c[7], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out feeAmt);
            if (c.Length >= 9 && decimal.TryParse(c[8], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var u) && u > 0) unitAmt = u;
            var payStatus = c.Length >= 10 && !string.IsNullOrWhiteSpace(c[9]) ? c[9] : "PAID";
            var targetFund = c.Length >= 11 && !string.IsNullOrWhiteSpace(c[10]) ? c[10] : null;

            rows.Add(new ImportAperdRowInput(
                SaReferenceNo: saRef, FundCode: fundCode,
                ClientSid: ifuaOrSid.StartsWith("ID", StringComparison.OrdinalIgnoreCase) ? ifuaOrSid : null,
                IfuaNo: ifuaOrSid.StartsWith("ID", StringComparison.OrdinalIgnoreCase) ? null : ifuaOrSid,
                TransactionType: trxType, GrossAmount: gross, FeeAmount: feeAmt, UnitAmount: unitAmt,
                PaymentStatus: payStatus, PaymentDate: req.ValueDate, FeePct: feePct,
                ReferenceNo: saRef, CounterpartFundCode: targetFund, RowSellingAgentCode: saCode));
        }

        if (rows.Count == 0)
            throw new ValidationException("No valid APERD rows found in uploaded content.");

        return await ImportAperdBatchAsync(new CreateAperdImportBatchRequest(
            req.ValueDate, detectedSa ?? "APERD", req.FileName, req.Notes, rows), ct);
    }

    public async Task<PromoteAperdResultDto> PromoteAperdBatchAsync(Guid batchId, PromoteAperdRequest req, CancellationToken ct)
    {
        var batch = await dbContext.MiAperdImportBatches.Include(b => b.Rows)
            .FirstOrDefaultAsync(b => b.Id == batchId, ct)
            ?? throw new NotFoundException("APERD import batch not found.");

        var agentsByCode = (await dbContext.MiAgents.AsNoTracking().ToListAsync(ct))
            .ToDictionary(a => a.AgentCode, a => a.Id, StringComparer.OrdinalIgnoreCase);

        var rowFilter = req.RowIds is { Count: > 0 } ? req.RowIds.ToHashSet() : null;
        int promoted = 0, skipped = 0, replacedPending = 0;
        var createdDocs = new List<string>();

        foreach (var row in batch.Rows)
        {
            if (rowFilter is not null && !rowFilter.Contains(row.Id)) { skipped++; continue; }
            if (req.ValueDate.HasValue && row.ValueDate != req.ValueDate.Value) { skipped++; continue; }
            if ((row.ProcessingStatus != MiAperdStagingStatus.Validated && row.ProcessingStatus != MiAperdStagingStatus.Promoted) ||
                !row.ResolvedFundId.HasValue || !row.ResolvedFundClientId.HasValue)
            {
                skipped++;
                continue;
            }

            // Freedcamp #66250507: Delete-insert only if prior promoted APERD transaction is still Draft/Pending (never touch Approved)
            var priorPending = await dbContext.MiUnitTransactions
                .Where(t => t.TransactionChannel == MiUnitTransactionChannel.APERD &&
                            t.SinvestReference == row.SaReferenceNo &&
                            t.NavDate == row.ValueDate &&
                            (t.ApprovalStatus == ApprovalStatus.Draft || t.ApprovalStatus == ApprovalStatus.Pending))
                .ToListAsync(ct);

            if (priorPending.Count > 0)
            {
                foreach (var old in priorPending)
                    dbContext.MiUnitTransactions.Remove(old);
                await dbContext.SaveChangesAsync(ct);
                replacedPending += priorPending.Count;
            }
            else if (row.ProcessingStatus == MiAperdStagingStatus.Promoted)
            {
                skipped++;
                continue;
            }

            agentsByCode.TryGetValue(row.SellingAgentCode, out var agentId);
            var useUnitMode = row.TransactionType != MiUnitTransactionType.Subscription && row.UnitAmount is > 0;

            var created = await CreateUnitTransactionAsync(new CreateMiUnitTransactionRequest(
                EntryDate: row.ValueDate,
                NavDate: row.ValueDate,
                PaymentDate: row.PaymentDate ?? row.ValueDate,
                TransactionType: row.TransactionType,
                TransactionChannel: MiUnitTransactionChannel.APERD,
                FundId: row.ResolvedFundId.Value,
                FundCashAccountId: null,
                CounterpartFundId: row.ResolvedCounterpartFundId,
                CounterpartCashAccountId: null,
                FundClientId: row.ResolvedFundClientId.Value,
                ClientBankAccountId: null,
                AgentId: agentId == Guid.Empty ? null : agentId,
                InputMode: useUnitMode ? MiUnitInputMode.Unit : MiUnitInputMode.Amount,
                InputValue: useUnitMode ? row.UnitAmount!.Value : row.GrossAmount,
                FeeType: row.FeeAmount > 0 ? MiFeeType.Amount : MiFeeType.Percent,
                FeeCalculationType: MiFeeCalculationType.Include,
                FeeInputValue: row.FeeAmount > 0 ? row.FeeAmount : row.FeePct,
                OverrideNavPerUnit: null,
                CounterpartNavPerUnit: null,
                PaymentMethod: "Transfer",
                TransferType: "S-INVEST",
                SinvestReference: row.SaReferenceNo,
                Description: $"Promoted from APERD Batch {batch.BatchNumber} ({row.SellingAgentCode})",
                SubmitImmediately: req.SubmitImmediately
            ), ct);

            var primary = created.First();
            row.ProcessingStatus = MiAperdStagingStatus.Promoted;
            row.PromotedUnitTransactionId = primary.Id;

            var trxEntity = await dbContext.MiUnitTransactions.FirstOrDefaultAsync(t => t.Id == primary.Id, ct);
            if (trxEntity is not null) trxEntity.AperdStagingId = row.Id;

            promoted++;
            createdDocs.Add(primary.Workflow.DocumentNumber);
        }

        batch.PromotedRows = batch.Rows.Count(r => r.ProcessingStatus == MiAperdStagingStatus.Promoted);
        await dbContext.SaveChangesAsync(ct);

        return new PromoteAperdResultDto(promoted, skipped, replacedPending, createdDocs);
    }

    // =========================================================================
    // 3. Distributed Income (Preview, Create/Edit, Post, Revise, Export, Workflow)
    // =========================================================================
    public async Task<IReadOnlyList<MiDistributedIncomeDto>> GetDistributedIncomesAsync(CancellationToken ct)
    {
        var items = await dbContext.MiDistributedIncomes.AsNoTracking()
            .Include(x => x.Fund)
            .Include(x => x.Allocations).ThenInclude(a => a.FundClient).ThenInclude(c => c.Agent)
            .OrderByDescending(x => x.CumDate)
            .ToListAsync(ct);

        return items.Select(MapDistributedIncome).ToList();
    }

    private async Task<List<MiUnitClientPosition>> GetEligibleCumDatePositionsAsync(Guid fundId, DateOnly cumDate, CancellationToken ct)
    {
        var allPrior = await dbContext.MiUnitClientPositions.AsNoTracking()
            .Include(p => p.FundClient).ThenInclude(c => c.Agent)
            .Where(p => p.FundId == fundId && p.PositionDate <= cumDate)
            .OrderByDescending(p => p.PositionDate)
            .ToListAsync(ct);

        return allPrior
            .GroupBy(p => (p.FundClientId, p.PositionScope))
            .Select(g => g.First())
            .Where(p => p.ClosingUnits > 0)
            .ToList();
    }

    public async Task<DistributedIncomePreviewCalcDto> RecalculateDistributedIncomePreviewAsync(
        Guid fundId, DateOnly cumDate, DateOnly navDate, string calculationBasis,
        decimal? incomePerUnit, decimal? totalCashAmount, CancellationToken ct)
    {
        var fund = await dbContext.MiFunds.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fundId, ct)
            ?? throw new NotFoundException("Fund not found.");

        var (resolvedNav, navSource) = await ResolveNavWithSourceAsync(fundId, navDate, ct);
        var positions = await GetEligibleCumDatePositionsAsync(fundId, cumDate, ct);

        var eligibleUnits = positions.Sum(p => p.ClosingUnits);
        var directClients = positions.Where(p => p.PositionScope == MiSalesChannel.Direct).Select(p => p.FundClientId).Distinct().Count();
        var aperdClients = positions.Where(p => p.PositionScope == MiSalesChannel.APERD).Select(p => p.FundClientId).Distinct().Count();

        decimal computedIpu = incomePerUnit ?? 0m;
        decimal computedCash = totalCashAmount ?? 0m;

        if (string.Equals(calculationBasis, "TotalCash", StringComparison.OrdinalIgnoreCase))
        {
            computedIpu = eligibleUnits > 0 && computedCash > 0
                ? Math.Round(computedCash / eligibleUnits, 10)
                : 0m;
        }
        else
        {
            computedCash = Math.Round(eligibleUnits * computedIpu, 4);
        }

        return new DistributedIncomePreviewCalcDto(
            fund.Id, fund.FundCode, cumDate, navDate, resolvedNav, navSource,
            eligibleUnits, directClients, aperdClients, computedIpu, computedCash);
    }

    public async Task<MiDistributedIncomeDto> SaveDistributedIncomeAsync(Guid? id, CreateMiDistributedIncomeRequest req, CancellationToken ct)
    {
        var fund = await dbContext.MiFunds.AsNoTracking().FirstOrDefaultAsync(f => f.Id == req.FundId, ct)
            ?? throw new NotFoundException("Fund not found.");

        var positions = await GetEligibleCumDatePositionsAsync(req.FundId, req.CumDate, ct);
        var eligibleUnits = positions.Sum(p => p.ClosingUnits);

        var navPerUnit = req.NavPerUnit > 0
            ? req.NavPerUnit
            : (await ResolveNavWithSourceAsync(req.FundId, req.NavDate, ct)).Nav;

        var calcBasis = string.Equals(req.CalculationBasis, "TotalCash", StringComparison.OrdinalIgnoreCase) ? "TotalCash" : "PerUnit";
        var distMode = string.Equals(req.DistributionMode, "Projection", StringComparison.OrdinalIgnoreCase) ? "Projection" : "Confirmed";

        var incomePerUnit = req.IncomePerUnit;
        var totalCash = req.TotalCashAmountInput ?? 0m;

        if (calcBasis == "TotalCash")
        {
            if (totalCash <= 0)
                throw new ValidationException("Total Cash Amount must be greater than zero when Calculation Basis is TotalCash.");
            incomePerUnit = eligibleUnits > 0 ? Math.Round(totalCash / eligibleUnits, 10) : req.IncomePerUnit;
        }
        else
        {
            if (incomePerUnit <= 0)
                throw new ValidationException("Income Per Unit must be greater than zero.");
            totalCash = Math.Round(eligibleUnits * incomePerUnit, 4);
        }

        if (navPerUnit <= 0)
            throw new ValidationException("NAV Per Unit must be greater than zero.");

        MiDistributedIncome entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiDistributedIncomes.FirstOrDefaultAsync(x => x.Id == id.Value, ct)
                ?? throw new NotFoundException("Distributed income record not found.");
            if (entity.ApprovalStatus != ApprovalStatus.Draft)
                throw new ConflictException("Only Draft distributed income schedules can be edited.");

            entity.FundId = req.FundId;
            entity.CumDate = req.CumDate;
            entity.ExDate = req.ExDate;
            entity.PaymentDate = req.PaymentDate;
            entity.DistributionPolicyType = req.DistributionPolicyType;
            entity.DistributionMode = distMode;
            entity.CalculationBasis = calcBasis;
            entity.NavDate = req.NavDate;
            entity.NavPerUnit = navPerUnit;
            entity.EligibleUnitPosition = eligibleUnits;
            entity.IncomePerUnit = incomePerUnit;
            entity.TotalCashAmount = totalCash;
            entity.CashThresholdAmount = req.CashThresholdAmount;
            entity.Notes = req.Notes?.Trim();
        }
        else
        {
            entity = new MiDistributedIncome
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_DIST_INC", "DI", ct: ct),
                FundId = req.FundId,
                CumDate = req.CumDate,
                ExDate = req.ExDate,
                PaymentDate = req.PaymentDate,
                DistributionPolicyType = req.DistributionPolicyType,
                DistributionMode = distMode,
                CalculationBasis = calcBasis,
                NavDate = req.NavDate,
                NavPerUnit = navPerUnit,
                EligibleUnitPosition = eligibleUnits,
                IncomePerUnit = incomePerUnit,
                TotalCashAmount = totalCash,
                CashThresholdAmount = req.CashThresholdAmount,
                PostingStatus = MiPostingStatus.Draft,
                Notes = req.Notes?.Trim()
            };
            dbContext.MiDistributedIncomes.Add(entity);
        }

        await dbContext.SaveChangesAsync(ct);

        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(entity, "SUBMIT", MenuDistIncome, $"Distributed Income {fund.FundCode} {req.CumDate:yyyy-MM-dd}", $"DI/Unit {incomePerUnit}", null, ct);

        return (await GetDistributedIncomesAsync(ct)).First(x => x.Id == entity.Id);
    }

    public async Task<MiDistributedIncomeDto> PostOrReviseDistributedIncomeAsync(Guid id, bool isRevise, CancellationToken ct)
    {
        var di = await dbContext.MiDistributedIncomes
            .Include(x => x.Fund)
            .Include(x => x.Allocations)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Distributed income record not found.");

        if (di.ApprovalStatus != ApprovalStatus.Approved)
            throw new ConflictException("Distributed Income must be Approved before Posting / Revising allocations.");

        var now = DateTime.UtcNow;
        var actor = currentUser.Username ?? "SYSTEM";

        // Freedcamp #69750801 & #73923664: On Revise, block if any linked dividend transaction is already Posted in Client Subscription;
        // otherwise auto-void unposted linked dividend transactions without mutating CumDate FCP.
        var linkedTrx = await dbContext.MiUnitTransactions
            .Where(t => t.DistributedIncomeId == di.Id && t.ApprovalStatus != ApprovalStatus.Void && t.PostingStatus != MiPostingStatus.Voided)
            .ToListAsync(ct);

        if (isRevise)
        {
            if (linkedTrx.Any(t => t.PostingStatus == MiPostingStatus.Posted))
                throw new ConflictException("Data Already Posted in Client Subscription");

            foreach (var oldTrx in linkedTrx)
            {
                oldTrx.ApprovalStatus = ApprovalStatus.Void;
                oldTrx.PostingStatus = MiPostingStatus.Voided;
                oldTrx.RevisedAt = now;
                oldTrx.RevisedBy = actor;
                oldTrx.Description = $"{oldTrx.Description} [Auto-Voided on DI Revise]";
            }
        }
        else if (di.PostingStatus == MiPostingStatus.Posted)
        {
            throw new ConflictException("Distributed Income is already Posted. Use Revise to recalculate.");
        }

        // Remove previous allocations cleanly on Revise
        if (di.Allocations.Count > 0)
        {
            foreach (var oldAlloc in di.Allocations.ToList())
                dbContext.MiDistributedIncomeAllocations.Remove(oldAlloc);
        }

        // Pull latest FCP positions for the Fund on or before CumDate across Direct & APERD
        var eligiblePositions = await GetEligibleCumDatePositionsAsync(di.FundId, di.CumDate, ct);
        di.EligibleUnitPosition = eligiblePositions.Sum(p => p.ClosingUnits);

        if (string.Equals(di.CalculationBasis, "TotalCash", StringComparison.OrdinalIgnoreCase) && di.EligibleUnitPosition > 0 && di.TotalCashAmount > 0)
            di.IncomePerUnit = Math.Round(di.TotalCashAmount / di.EligibleUnitPosition, 10);

        decimal totalDistributed = 0m;
        foreach (var pos in eligiblePositions)
        {
            var gross = Math.Round(pos.ClosingUnits * di.IncomePerUnit, 4);
            var payoutMode = di.DistributionPolicyType;
            if (payoutMode == MiDistributionPolicyType.ThresholdCash && di.CashThresholdAmount.HasValue)
            {
                payoutMode = gross >= di.CashThresholdAmount.Value
                    ? MiDistributionPolicyType.Cash
                    : MiDistributionPolicyType.ReinvestUnit;
            }

            var reinvestedUnits = payoutMode == MiDistributionPolicyType.ReinvestUnit
                ? ApplyRounding(gross / di.NavPerUnit, di.Fund.UnitDecimalPlaces, di.Fund.UnitRoundingMode)
                : 0m;

            totalDistributed += gross;
            dbContext.MiDistributedIncomeAllocations.Add(new MiDistributedIncomeAllocation
            {
                Id = Guid.NewGuid(),
                DistributedIncomeId = di.Id,
                FundClientId = pos.FundClientId,
                EligibleUnits = pos.ClosingUnits,
                GrossIncomeAmount = gross,
                TaxAmount = 0m,
                NetIncomeAmount = gross,
                PayoutMode = payoutMode,
                ReinvestedUnits = reinvestedUnits
            });

            // Freedcamp #70672691, #70696138, #71810030: Create linked Unit Transaction (Dividend / DividendCash) for Direct & APERD
            var subType = payoutMode == MiDistributionPolicyType.ReinvestUnit ? "Dividend" : "DividendCash";
            var channel = pos.PositionScope == MiSalesChannel.APERD
                ? MiUnitTransactionChannel.APERD
                : MiUnitTransactionChannel.Direct;

            dbContext.MiUnitTransactions.Add(new MiUnitTransaction
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_UTRX_DIV", "DIV", ct: ct),
                EntryDate = di.ExDate,
                NavDate = di.ExDate,
                PaymentDate = di.PaymentDate,
                TransactionType = MiUnitTransactionType.Subscription,
                TransactionChannel = channel,
                TransactionSubType = subType,
                FundId = di.FundId,
                FundClientId = pos.FundClientId,
                AgentId = pos.FundClient.AgentId,
                CurrencyId = di.Fund.CurrencyId,
                InputMode = payoutMode == MiDistributionPolicyType.ReinvestUnit ? MiUnitInputMode.Unit : MiUnitInputMode.Amount,
                GrossAmount = gross,
                FeeType = MiFeeType.Amount,
                FeeCalculationType = MiFeeCalculationType.Include,
                FeePct = 0m,
                FeeAmount = 0m,
                TaxAmount = 0m,
                NetAmount = gross,
                TotalCashAmount = payoutMode == MiDistributionPolicyType.Cash ? gross : 0m,
                NavPerUnit = di.NavPerUnit,
                EstimatedUnits = reinvestedUnits,
                SettledUnits = reinvestedUnits,
                PaymentMethod = payoutMode == MiDistributionPolicyType.Cash ? "Transfer" : "Reinvest",
                TransferType = "Dividend",
                SinvestReference = di.DocumentNumber,
                Description = $"Auto-generated {subType} from {di.DocumentNumber} ({pos.PositionScope})",
                ApprovalStatus = ApprovalStatus.Draft,
                PostingStatus = MiPostingStatus.Draft,
                DistributedIncomeId = di.Id
            });
        }

        di.TotalCashAmount = totalDistributed;
        if (isRevise)
        {
            di.PostingStatus = MiPostingStatus.Revised;
            di.RevisedAt = now;
            di.RevisedBy = actor;
        }
        else
        {
            di.PostingStatus = MiPostingStatus.Posted;
            di.PostedAt = now;
            di.PostedBy = actor;
        }

        await dbContext.SaveChangesAsync(ct);
        return (await GetDistributedIncomesAsync(ct)).First(x => x.Id == id);
    }

    public async Task<MiTextExportFileDto> ExportDistributedIncomeAsync(Guid id, string mode, CancellationToken ct)
    {
        var di = await dbContext.MiDistributedIncomes.AsNoTracking()
            .Include(x => x.Fund)
            .Include(x => x.Allocations).ThenInclude(a => a.FundClient).ThenInclude(c => c.Agent)
            .Include(x => x.Allocations).ThenInclude(a => a.FundClient).ThenInclude(c => c.BankAccounts).ThenInclude(b => b.Bank)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Distributed income record not found.");

        var isBankRedm = string.Equals(mode, "BANK_REDM", StringComparison.OrdinalIgnoreCase);
        var lines = new List<string>();

        if (isBankRedm)
        {
            lines.Add("DocNo,FundCode,PaymentDate,ClientCode,ClientName,IFUA,BankName,AccountNo,AccountName,NetCashAmount");
            foreach (var a in di.Allocations.Where(x => x.PayoutMode == MiDistributionPolicyType.Cash))
            {
                var bank = a.FundClient.BankAccounts.FirstOrDefault(b => b.IsDefaultRedemption && b.ActiveStatus)
                           ?? a.FundClient.BankAccounts.FirstOrDefault(b => b.ActiveStatus)
                           ?? a.FundClient.BankAccounts.FirstOrDefault();
                lines.Add(string.Join(",",
                    di.DocumentNumber,
                    di.Fund.FundCode,
                    di.PaymentDate.ToString("yyyy-MM-dd"),
                    a.FundClient.ClientCode,
                    $"\"{a.FundClient.DisplayName.Replace("\"", "\"\"")}\"",
                    a.FundClient.IfuaNumber ?? "",
                    $"\"{(bank?.Bank?.Name ?? "").Replace("\"", "\"\"")}\"",
                    bank?.AccountNumber ?? "",
                    $"\"{(bank?.AccountHolderName ?? "").Replace("\"", "\"\"")}\"",
                    a.NetIncomeAmount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
            }
            return new MiTextExportFileDto($"DI_BANK_REDM_{di.Fund.FundCode}_{di.PaymentDate:yyyyMMdd}.csv", "text/csv", string.Join("\r\n", lines), Math.Max(0, lines.Count - 1));
        }
        else
        {
            lines.Add("DOC_NO|FUND_CODE|CUM_DATE|EX_DATE|PAY_DATE|CHANNEL|SA_CODE|SID|IFUA|ELIGIBLE_UNITS|GROSS_AMOUNT|PAYOUT_MODE|REINVEST_UNITS");
            foreach (var a in di.Allocations)
            {
                lines.Add(string.Join("|",
                    di.DocumentNumber,
                    di.Fund.FundCode,
                    di.CumDate.ToString("yyyyMMdd"),
                    di.ExDate.ToString("yyyyMMdd"),
                    di.PaymentDate.ToString("yyyyMMdd"),
                    a.FundClient.SalesChannel.ToString(),
                    a.FundClient.Agent?.AgentCode ?? "DIRECT",
                    a.FundClient.SidNumber ?? "",
                    a.FundClient.IfuaNumber ?? "",
                    a.EligibleUnits.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture),
                    a.GrossIncomeAmount.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                    a.PayoutMode.ToString(),
                    a.ReinvestedUnits.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)));
            }
            return new MiTextExportFileDto($"SINVEST_DI_{di.Fund.FundCode}_{di.CumDate:yyyyMMdd}.txt", "text/plain", string.Join("\r\n", lines), Math.Max(0, lines.Count - 1));
        }
    }

    public async Task<MiDistributedIncomeDto> WorkflowDistributedIncomeAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiDistributedIncomes.Include(x => x.Fund).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Distributed income record not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuDistIncome, $"Distributed Income {e.Fund.FundCode}", $"Cum {e.CumDate:yyyy-MM-dd}", remarks, ct);
        return (await GetDistributedIncomesAsync(ct)).First(x => x.Id == id);
    }

    // =========================================================================
    // 4. Regular Instructions & Projects
    // =========================================================================
    public async Task<IReadOnlyList<MiRegularInstructionProjectDto>> GetRegularProjectsAsync(CancellationToken ct) =>
        (await dbContext.MiRegularInstructionProjects.AsNoTracking()
            .Include(x => x.Bank)
            .OrderBy(x => x.ProjectCode).ToListAsync(ct))
            .Select(x => new MiRegularInstructionProjectDto(
                x.Id, x.ProjectCode, x.Name, x.BankId, x.Bank?.Name, x.Description, ProductMiReferenceService.MapMeta(x))).ToList();

    public async Task<MiRegularInstructionProjectDto> SaveRegularProjectAsync(Guid? id, SaveMiRegularInstructionProjectRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.ProjectCode) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Project Code and Name are required.");

        MiRegularInstructionProject e;
        if (id.HasValue)
        {
            e = await dbContext.MiRegularInstructionProjects.FirstOrDefaultAsync(x => x.Id == id.Value, ct)
                ?? throw new NotFoundException("Regular instruction project not found.");
            if (e.ApprovalStatus != ApprovalStatus.Draft)
                throw new ConflictException("Only Draft projects can be edited.");
            e.ProjectCode = req.ProjectCode.Trim().ToUpperInvariant();
            e.Name = req.Name.Trim();
            e.BankId = req.BankId;
            e.Description = req.Description?.Trim();
        }
        else
        {
            e = new MiRegularInstructionProject
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_REG_PROJ", "RIP", ct: ct),
                ProjectCode = req.ProjectCode.Trim().ToUpperInvariant(),
                Name = req.Name.Trim(),
                BankId = req.BankId,
                Description = req.Description?.Trim()
            };
            dbContext.MiRegularInstructionProjects.Add(e);
        }

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuDistIncome, $"Regular Project {e.ProjectCode}", e.Name, null, ct);

        return (await GetRegularProjectsAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<MiRegularInstructionProjectDto> WorkflowRegularProjectAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiRegularInstructionProjects.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Regular instruction project not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuDistIncome, $"Regular Project {e.ProjectCode}", e.Name, remarks, ct);
        return (await GetRegularProjectsAsync(ct)).First(x => x.Id == id);
    }

    public async Task<IReadOnlyList<MiRegularInstructionDto>> GetRegularInstructionsAsync(CancellationToken ct) =>
        (await dbContext.MiRegularInstructions.AsNoTracking()
            .Include(x => x.FundClient).Include(x => x.Fund).Include(x => x.FundCashAccount).Include(x => x.Project)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(x => new MiRegularInstructionDto(
                x.Id, x.FundClientId, x.FundClient.ClientCode, x.FundClient.DisplayName, x.FundClient.IfuaNumber,
                x.FundId, x.Fund.FundCode, x.FundCashAccountId, x.FundCashAccount?.AccountNumber,
                x.ProjectId, x.Project?.Name, x.TransactionType, x.StartDate, x.ExpirationDate, x.DebitDayOfMonth,
                x.GrossAmount, x.FeeType, x.FeeValue, x.NetAmount,
                x.LastGeneratedDate, x.GeneratedCount, x.IsActive, x.Notes, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiRegularInstructionDto> SaveRegularInstructionAsync(Guid? id, SaveMiRegularInstructionRequest req, CancellationToken ct)
    {
        if (req.GrossAmount <= 0) throw new ValidationException("Gross Amount must be greater than zero.");
        if (req.ExpirationDate < req.StartDate) throw new ValidationException("Expiration Date cannot be before Start Date.");

        var feeAmt = req.FeeType == MiFeeType.Percent
            ? Math.Round(req.GrossAmount * (req.FeeValue / 100m), 4)
            : req.FeeValue;
        var netAmt = Math.Round(req.GrossAmount - feeAmt, 4);
        if (netAmt <= 0) throw new ValidationException("Computed Nett Amount must be greater than zero.");

        MiRegularInstruction e;
        if (id.HasValue)
        {
            e = await dbContext.MiRegularInstructions.FirstOrDefaultAsync(x => x.Id == id.Value, ct)
                ?? throw new NotFoundException("Regular instruction not found.");
            if (e.ApprovalStatus != ApprovalStatus.Draft)
                throw new ConflictException("Only Draft regular instructions can be edited.");

            e.FundClientId = req.FundClientId;
            e.FundId = req.FundId;
            e.FundCashAccountId = req.FundCashAccountId;
            e.ProjectId = req.ProjectId;
            e.TransactionType = req.TransactionType;
            e.StartDate = req.StartDate;
            e.ExpirationDate = req.ExpirationDate;
            e.DebitDayOfMonth = Math.Clamp(req.DebitDayOfMonth, 1, 28);
            e.GrossAmount = req.GrossAmount;
            e.FeeType = req.FeeType;
            e.FeeValue = req.FeeValue;
            e.NetAmount = netAmt;
            e.IsActive = req.IsActive;
            e.Notes = req.Notes?.Trim();
        }
        else
        {
            e = new MiRegularInstruction
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_REG_INSTR", "REG", ct: ct),
                FundClientId = req.FundClientId,
                FundId = req.FundId,
                FundCashAccountId = req.FundCashAccountId,
                ProjectId = req.ProjectId,
                TransactionType = req.TransactionType,
                StartDate = req.StartDate,
                ExpirationDate = req.ExpirationDate,
                DebitDayOfMonth = Math.Clamp(req.DebitDayOfMonth, 1, 28),
                GrossAmount = req.GrossAmount,
                FeeType = req.FeeType,
                FeeValue = req.FeeValue,
                NetAmount = netAmt,
                IsActive = req.IsActive,
                Notes = req.Notes?.Trim()
            };
            dbContext.MiRegularInstructions.Add(e);
        }

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuDistIncome, $"Regular Instruction {e.DocumentNumber}", $"Amount {e.GrossAmount:N2}", null, ct);

        return (await GetRegularInstructionsAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<MiRegularInstructionDto> WorkflowRegularInstructionAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiRegularInstructions.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Regular instruction not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuDistIncome, $"Regular Instruction {e.DocumentNumber}", $"Amount {e.GrossAmount:N2}", remarks, ct);
        return (await GetRegularInstructionsAsync(ct)).First(x => x.Id == id);
    }

    public async Task<IReadOnlyList<GenerateRegularInstructionPreviewRowDto>> PreviewRegularInstructionsForGenerateAsync(
        DateOnly executionDate, Guid? projectId, Guid? fundId, CancellationToken ct)
    {
        var q = dbContext.MiRegularInstructions.AsNoTracking()
            .Include(x => x.Project)
            .Include(x => x.Fund).ThenInclude(f => f.Currency)
            .Include(x => x.FundClient).ThenInclude(c => c.BankAccounts).ThenInclude(b => b.Bank)
            .Where(x => x.IsActive &&
                        x.ApprovalStatus == ApprovalStatus.Approved &&
                        x.StartDate <= executionDate &&
                        x.ExpirationDate >= executionDate &&
                        x.DebitDayOfMonth == executionDate.Day);

        if (projectId.HasValue) q = q.Where(x => x.ProjectId == projectId.Value);
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);

        var list = await q.OrderBy(x => x.Fund.FundCode).ThenBy(x => x.FundClient.ClientCode).ToListAsync(ct);
        var ids = list.Select(x => x.Id).ToList();

        var existingGenIds = (await dbContext.MiUnitTransactions.AsNoTracking()
            .Where(t => t.RegularInstructionId != null && ids.Contains(t.RegularInstructionId.Value) &&
                        t.NavDate == executionDate && t.ApprovalStatus != ApprovalStatus.Void)
            .Select(t => t.RegularInstructionId!.Value)
            .ToListAsync(ct)).ToHashSet();

        return list.Select(r =>
        {
            var feeAmt = r.FeeType == MiFeeType.Percent
                ? Math.Round(r.GrossAmount * (r.FeeValue / 100m), 4)
                : r.FeeValue;
            var netAmt = r.NetAmount > 0 ? r.NetAmount : Math.Round(r.GrossAmount - feeAmt, 4);
            var bank = r.FundClient.BankAccounts.FirstOrDefault(b => b.IsDefaultRedemption && b.ActiveStatus)
                       ?? r.FundClient.BankAccounts.FirstOrDefault();

            return new GenerateRegularInstructionPreviewRowDto(
                r.Id, r.DocumentNumber, executionDate,
                r.Project?.Name, r.FundClient.IfuaNumber, r.FundClient.ClientCode, r.FundClient.DisplayName,
                r.Fund.FundCode, r.Fund.Currency.Code, r.GrossAmount, feeAmt, netAmt,
                bank?.Bank?.Name, bank?.AccountNumber, bank?.AccountHolderName,
                existingGenIds.Contains(r.Id) || r.LastGeneratedDate == executionDate);
        }).ToList();
    }

    public async Task<GenerateRegularInstructionResultDto> GenerateRegularInstructionsAsync(GenerateRegularInstructionRequest req, CancellationToken ct)
    {
        var preview = await PreviewRegularInstructionsForGenerateAsync(req.ExecutionDate, req.ProjectId, req.FundId, ct);
        var eligibleIds = preview.Where(p => !p.AlreadyGenerated).Select(p => p.RegularInstructionId).ToList();
        var skipped = preview.Count(p => p.AlreadyGenerated);

        var entities = await dbContext.MiRegularInstructions
            .Include(x => x.FundClient)
            .Where(x => eligibleIds.Contains(x.Id))
            .ToListAsync(ct);

        int generated = 0;
        decimal totalGross = 0m;
        var createdDocs = new List<string>();

        foreach (var r in entities)
        {
            var created = await CreateUnitTransactionAsync(new CreateMiUnitTransactionRequest(
                EntryDate: req.ExecutionDate,
                NavDate: req.ExecutionDate,
                PaymentDate: req.ExecutionDate,
                TransactionType: r.TransactionType,
                TransactionChannel: MiUnitTransactionChannel.RegularInstruction,
                FundId: r.FundId,
                FundCashAccountId: r.FundCashAccountId,
                CounterpartFundId: null,
                CounterpartCashAccountId: null,
                FundClientId: r.FundClientId,
                ClientBankAccountId: null,
                AgentId: r.FundClient.AgentId,
                InputMode: MiUnitInputMode.Amount,
                InputValue: r.GrossAmount,
                FeeType: r.FeeType,
                FeeCalculationType: MiFeeCalculationType.Include,
                FeeInputValue: r.FeeValue,
                OverrideNavPerUnit: null,
                CounterpartNavPerUnit: null,
                PaymentMethod: "AutoDebit",
                TransferType: "RegularInstruction",
                SinvestReference: r.DocumentNumber,
                Description: $"Generated from Regular Instruction {r.DocumentNumber} ({req.ExecutionDate:yyyy-MM-dd})",
                SubmitImmediately: req.SubmitImmediately
            ), ct);

            var primary = created.First();
            var trx = await dbContext.MiUnitTransactions.FirstOrDefaultAsync(t => t.Id == primary.Id, ct);
            if (trx is not null)
                trx.RegularInstructionId = r.Id;

            r.LastGeneratedDate = req.ExecutionDate;
            r.GeneratedCount += 1;
            generated++;
            totalGross += r.GrossAmount;
            createdDocs.Add(primary.Workflow.DocumentNumber);
        }

        await dbContext.SaveChangesAsync(ct);
        return new GenerateRegularInstructionResultDto(req.ExecutionDate, generated, skipped, totalGross, createdDocs);
    }

    // =========================================================================
    // 5. Fund Client Position (FCP & Avg NAV), Unit Fee Summary & Unit Reconcile
    // =========================================================================
    public async Task<IReadOnlyList<MiUnitClientPositionDto>> GetPositionsAsync(
        DateOnly? dateFrom, DateOnly? dateTo, Guid? fundId, MiSalesChannel? scope, CancellationToken ct)
    {
        var q = dbContext.MiUnitClientPositions.AsNoTracking()
            .Include(x => x.Fund).Include(x => x.FundClient).AsQueryable();

        if (dateFrom.HasValue) q = q.Where(x => x.PositionDate >= dateFrom.Value);
        if (dateTo.HasValue) q = q.Where(x => x.PositionDate <= dateTo.Value);
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);
        if (scope.HasValue) q = q.Where(x => x.PositionScope == scope.Value);

        // Sort ascending by date when date range filter applied (per Freedcamp spec #63653135)
        var ordered = (dateFrom.HasValue || dateTo.HasValue)
            ? q.OrderBy(x => x.PositionDate).ThenBy(x => x.Fund.FundCode)
            : q.OrderByDescending(x => x.PositionDate).ThenBy(x => x.Fund.FundCode);

        return (await ordered.ToListAsync(ct))
            .Select(x => new MiUnitClientPositionDto(
                x.Id, x.PositionDate, x.PositionScope, x.FundId, x.Fund.FundCode,
                x.FundClientId, x.FundClient.ClientCode, x.FundClient.DisplayName,
                x.FundClient.SidNumber, x.FundClient.IfuaNumber,
                x.OpeningUnits, x.SubscriptionUnits, x.RedemptionUnits,
                x.SwitchInUnits, x.SwitchOutUnits, x.DividendUnits, x.ClosingUnits,
                x.NavPerUnit, x.MarketValue, x.AverageUnitCostNav, x.BatchTag))
            .ToList();
    }

    public async Task<GenerateFcpResultDto> GenerateFcpAsync(GenerateFcpRequest req, CancellationToken ct)
    {
        var batchTag = $"FCP-{req.AsOfDate:yyyyMMdd}-{DateTime.UtcNow:HHmmss}";

        // Pull all approved Unit Transactions on AsOfDate
        var trxQuery = dbContext.MiUnitTransactions.AsNoTracking()
            .Where(t => t.ApprovalStatus == ApprovalStatus.Approved && t.NavDate == req.AsOfDate);
        if (req.FundId.HasValue) trxQuery = trxQuery.Where(t => t.FundId == req.FundId.Value);
        var dayTrx = await trxQuery.ToListAsync(ct);

        // Pull prior latest positions before AsOfDate
        var prevPositionsQuery = dbContext.MiUnitClientPositions.AsNoTracking()
            .Where(p => p.PositionDate < req.AsOfDate);
        if (req.FundId.HasValue) prevPositionsQuery = prevPositionsQuery.Where(p => p.FundId == req.FundId.Value);
        var prevPositions = (await prevPositionsQuery.OrderByDescending(p => p.PositionDate).ToListAsync(ct))
            .GroupBy(p => (p.FundId, p.FundClientId, p.PositionScope))
            .ToDictionary(g => g.Key, g => g.First());

        // Pull posted reinvested Distributed Income on AsOfDate
        var divAllocations = await dbContext.MiDistributedIncomeAllocations.AsNoTracking()
            .Include(a => a.DistributedIncome)
            .Include(a => a.FundClient)
            .Where(a => a.DistributedIncome.PostingStatus != MiPostingStatus.Draft &&
                        a.DistributedIncome.PostingStatus != MiPostingStatus.Voided &&
                        a.DistributedIncome.PaymentDate == req.AsOfDate &&
                        a.ReinvestedUnits > 0 &&
                        (!req.FundId.HasValue || a.DistributedIncome.FundId == req.FundId.Value))
            .ToListAsync(ct);

        // Build complete key set (FundId, FundClientId, Scope)
        var keys = new HashSet<(Guid FundId, Guid ClientId, MiSalesChannel Scope)>(prevPositions.Keys);
        foreach (var t in dayTrx)
            keys.Add((t.FundId, t.FundClientId, t.TransactionChannel == MiUnitTransactionChannel.APERD ? MiSalesChannel.APERD : MiSalesChannel.Direct));
        foreach (var d in divAllocations)
            keys.Add((d.DistributedIncome.FundId, d.FundClientId, d.FundClient.SalesChannel));

        // Remove existing FCP rows for AsOfDate (idempotent regenerate)
        var existingToday = await dbContext.MiUnitClientPositions
            .Where(p => p.PositionDate == req.AsOfDate && (!req.FundId.HasValue || p.FundId == req.FundId.Value))
            .ToListAsync(ct);
        foreach (var old in existingToday) dbContext.MiUnitClientPositions.Remove(old);

        int count = 0;
        foreach (var key in keys)
        {
            prevPositions.TryGetValue(key, out var prev);
            var openUnits = prev?.ClosingUnits ?? 0m;
            var prevAvgNav = prev?.AverageUnitCostNav ?? 0m;

            var relevantTrx = dayTrx.Where(t =>
                t.FundId == key.FundId &&
                t.FundClientId == key.ClientId &&
                (t.TransactionChannel == MiUnitTransactionChannel.APERD ? MiSalesChannel.APERD : MiSalesChannel.Direct) == key.Scope).ToList();

            var subUnits = relevantTrx.Where(t =>
                t.TransactionType == MiUnitTransactionType.Subscription ||
                (t.TransactionType == MiUnitTransactionType.UnitTransfer && string.Equals(t.TransferDirection, "IN", StringComparison.OrdinalIgnoreCase))).Sum(t => t.SettledUnits);
            var redUnits = relevantTrx.Where(t =>
                t.TransactionType == MiUnitTransactionType.Redemption ||
                (t.TransactionType == MiUnitTransactionType.UnitTransfer && string.Equals(t.TransferDirection, "OUT", StringComparison.OrdinalIgnoreCase))).Sum(t => t.SettledUnits);
            var swInUnits = relevantTrx.Where(t => t.TransactionType == MiUnitTransactionType.SwitchingIn).Sum(t => t.SettledUnits);
            var swOutUnits = relevantTrx.Where(t => t.TransactionType == MiUnitTransactionType.SwitchingOut).Sum(t => t.SettledUnits);
            var divUnits = divAllocations.Where(d => d.DistributedIncome.FundId == key.FundId && d.FundClientId == key.ClientId).Sum(d => d.ReinvestedUnits);

            var closingUnits = Math.Max(0m, openUnits + subUnits + swInUnits + divUnits - redUnits - swOutUnits);
            if (closingUnits == 0m && openUnits == 0m && relevantTrx.Count == 0) continue;

            var nav = req.DefaultNavPerUnit is > 0
                ? req.DefaultNavPerUnit.Value
                : relevantTrx.FirstOrDefault()?.NavPerUnit ?? (prev?.NavPerUnit > 0 ? prev.NavPerUnit : 1000m);

            // Weighted Average Unit Cost NAV
            var addedUnits = subUnits + swInUnits + divUnits;
            var addedCost = relevantTrx.Where(t => t.TransactionType is MiUnitTransactionType.Subscription or MiUnitTransactionType.SwitchingIn).Sum(t => t.NetAmount)
                            + (divUnits * nav);
            var totalCostUnits = openUnits + addedUnits;
            var avgNav = totalCostUnits > 0
                ? Math.Round(((openUnits * (prevAvgNav > 0 ? prevAvgNav : nav)) + addedCost) / totalCostUnits, 10)
                : nav;

            dbContext.MiUnitClientPositions.Add(new MiUnitClientPosition
            {
                Id = Guid.NewGuid(),
                PositionDate = req.AsOfDate,
                PositionScope = key.Scope,
                FundId = key.FundId,
                FundClientId = key.ClientId,
                OpeningUnits = openUnits,
                SubscriptionUnits = subUnits,
                RedemptionUnits = redUnits,
                SwitchInUnits = swInUnits,
                SwitchOutUnits = swOutUnits,
                DividendUnits = divUnits,
                ClosingUnits = closingUnits,
                NavPerUnit = nav,
                MarketValue = Math.Round(closingUnits * nav, 4),
                AverageUnitCostNav = avgNav,
                BatchTag = batchTag
            });
            count++;
        }

        await dbContext.SaveChangesAsync(ct);
        return new GenerateFcpResultDto(req.AsOfDate, count, batchTag);
    }

    public async Task<IReadOnlyList<MiUnitFeeSummaryDto>> GetUnitFeeSummariesAsync(
        DateOnly? from, DateOnly? to, Guid? fundId, string? feeScope, CancellationToken ct)
    {
        var q = dbContext.MiUnitFeeSummaries.AsNoTracking()
            .Include(x => x.Fund).Include(x => x.FundClient).Include(x => x.Agent).AsQueryable();
        if (from.HasValue) q = q.Where(x => x.PositionDate >= from.Value);
        if (to.HasValue) q = q.Where(x => x.PositionDate <= to.Value);
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);
        if (!string.IsNullOrWhiteSpace(feeScope) && !string.Equals(feeScope, "ALL", StringComparison.OrdinalIgnoreCase))
            q = q.Where(x => x.FeeScope == feeScope);

        return (await q.OrderByDescending(x => x.PositionDate).ThenBy(x => x.Fund.FundCode).ToListAsync(ct))
            .Select(x => new MiUnitFeeSummaryDto(
                x.Id, x.PeriodFrom, x.PeriodTo, x.PositionDate,
                x.FundId, x.Fund.FundCode, x.FundClientId, x.FundClient.ClientCode, x.FundClient.DisplayName,
                x.FundClient.SidNumber, x.FundClient.IfuaNumber,
                x.AgentId, x.Agent?.Name, x.FeeScope, x.ClosingUnits, x.AumValue,
                x.ManagementFeePct, x.ManagementFeeAmount, x.SharingFeePct, x.SharingFeeAmount,
                x.UseDsc, x.DscHoldingDays, x.DscFeePct, x.DscFeeAmount, x.BatchTag))
            .ToList();
    }

    public async Task<IReadOnlyList<MiUnitFeeSummaryDto>> GenerateUnitFeeSummaryAsync(GenerateUnitFeeSummaryRequest req, CancellationToken ct)
    {
        if (req.PeriodTo < req.PeriodFrom)
            throw new ValidationException("Period To cannot be before Period From.");

        var normalizedScope = string.Equals(req.FeeScope, "InDirect", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(req.FeeScope, "APERD", StringComparison.OrdinalIgnoreCase)
            ? "InDirect"
            : "Direct";

        var batchTag = $"FEE-{(normalizedScope == "InDirect" ? "IND" : "DIR")}-{req.PeriodFrom:yyyyMMdd}-{req.PeriodTo:yyyyMMdd}";

        var posQuery = dbContext.MiUnitClientPositions.AsNoTracking()
            .Include(p => p.Fund)
            .Include(p => p.FundClient)
            .Where(p => p.PositionDate >= req.PeriodFrom && p.PositionDate <= req.PeriodTo && p.ClosingUnits > 0);

        // Freedcamp #66533215 / #66533218: Separate Direct vs InDirect (APERD) fee generation
        if (normalizedScope == "InDirect")
            posQuery = posQuery.Where(p => p.PositionScope == MiSalesChannel.APERD);
        else
            posQuery = posQuery.Where(p => p.PositionScope == MiSalesChannel.Direct);

        if (req.FundId.HasValue) posQuery = posQuery.Where(p => p.FundId == req.FundId.Value);
        if (req.FundClientId.HasValue) posQuery = posQuery.Where(p => p.FundClientId == req.FundClientId.Value);

        var positions = await posQuery.ToListAsync(ct);
        var feeRules = await dbContext.MiAgentFeeRules.AsNoTracking()
            .Where(r => r.ApprovalStatus == ApprovalStatus.Approved && r.SharingFeeType == MiSharingFeeType.ManagementFee)
            .OrderByDescending(r => r.EffectiveFrom)
            .ToListAsync(ct);

        // Preload earliest Subscription / SwitchIn date per (FundId, FundClientId) for DSC holding-period calculation (#73672895 / #73673019)
        Dictionary<(Guid FundId, Guid ClientId), DateOnly> earliestSubDates = new();
        if (req.UseDsc && positions.Count > 0)
        {
            var fundIds = positions.Select(p => p.FundId).Distinct().ToList();
            var clientIds = positions.Select(p => p.FundClientId).Distinct().ToList();
            earliestSubDates = (await dbContext.MiUnitTransactions.AsNoTracking()
                .Where(t => t.ApprovalStatus == ApprovalStatus.Approved &&
                            fundIds.Contains(t.FundId) && clientIds.Contains(t.FundClientId) &&
                            (t.TransactionType == MiUnitTransactionType.Subscription || t.TransactionType == MiUnitTransactionType.SwitchingIn))
                .GroupBy(t => new { t.FundId, t.FundClientId })
                .Select(g => new { g.Key.FundId, g.Key.FundClientId, MinDate = g.Min(x => x.NavDate) })
                .ToListAsync(ct))
                .ToDictionary(x => (x.FundId, x.FundClientId), x => x.MinDate);
        }

        // Clear existing summaries for the same date range, scope & filter (idempotent)
        var existing = await dbContext.MiUnitFeeSummaries
            .Where(s => s.PositionDate >= req.PeriodFrom && s.PositionDate <= req.PeriodTo &&
                        s.FeeScope == normalizedScope &&
                        (!req.FundId.HasValue || s.FundId == req.FundId.Value) &&
                        (!req.FundClientId.HasValue || s.FundClientId == req.FundClientId.Value))
            .ToListAsync(ct);
        foreach (var old in existing) dbContext.MiUnitFeeSummaries.Remove(old);

        foreach (var p in positions)
        {
            var dailyMgmtFee = Math.Round(p.MarketValue * (p.Fund.ManagementFeePct / 100m) / 365m, 4);
            var matchedRule = p.FundClient.AgentId.HasValue
                ? feeRules.FirstOrDefault(r => r.AgentId == p.FundClient.AgentId.Value &&
                                               (r.FundId == p.FundId || r.FundId == null) &&
                                               r.EffectiveFrom <= p.PositionDate)
                : null;
            var sharePct = matchedRule?.SharePct ?? 0m;
            var shareAmt = Math.Round(dailyMgmtFee * (sharePct / 100m), 4);

            int? dscDays = null;
            decimal dscPct = 0m, dscAmt = 0m;
            if (req.UseDsc)
            {
                var startDate = earliestSubDates.TryGetValue((p.FundId, p.FundClientId), out var minSub)
                    ? minSub
                    : req.PeriodFrom;
                dscDays = Math.Max(0, p.PositionDate.DayNumber - startDate.DayNumber);
                dscPct = dscDays <= 365 ? 1.50m : (dscDays <= 730 ? 1.00m : (dscDays <= 1095 ? 0.50m : 0m));
                dscAmt = Math.Round(p.MarketValue * (dscPct / 100m), 4);
            }

            dbContext.MiUnitFeeSummaries.Add(new MiUnitFeeSummary
            {
                Id = Guid.NewGuid(),
                PeriodFrom = req.PeriodFrom,
                PeriodTo = req.PeriodTo,
                PositionDate = p.PositionDate,
                FundId = p.FundId,
                FundClientId = p.FundClientId,
                AgentId = p.FundClient.AgentId,
                FeeScope = normalizedScope,
                ClosingUnits = p.ClosingUnits,
                AumValue = p.MarketValue,
                ManagementFeePct = p.Fund.ManagementFeePct,
                ManagementFeeAmount = dailyMgmtFee,
                SharingFeePct = sharePct,
                SharingFeeAmount = shareAmt,
                UseDsc = req.UseDsc,
                DscHoldingDays = dscDays,
                DscFeePct = dscPct,
                DscFeeAmount = dscAmt,
                BatchTag = batchTag
            });
        }

        await dbContext.SaveChangesAsync(ct);
        return await GetUnitFeeSummariesAsync(req.PeriodFrom, req.PeriodTo, req.FundId, normalizedScope, ct);
    }

    public async Task<IReadOnlyList<MiUnitReconcileBatchDto>> GetUnitReconcileBatchesAsync(CancellationToken ct)
    {
        var batches = await dbContext.MiUnitReconcileBatches.AsNoTracking()
            .Include(b => b.Items).ThenInclude(i => i.Fund)
            .Include(b => b.Items).ThenInclude(i => i.FundClient)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(ct);

        return batches.Select(b => new MiUnitReconcileBatchDto(
            b.Id, b.BatchNumber, b.AsOfDate, b.SourceType,
            b.TotalItems, b.MatchedCount, b.VarianceCount, b.AdjustedCount, b.Notes, b.CreatedAt,
            b.Items.OrderBy(i => i.Fund.FundCode).Select(i => new MiUnitReconcileItemDto(
                i.Id, i.FundId, i.Fund.FundCode, i.FundClientId, i.FundClient.ClientCode, i.FundClient.DisplayName,
                i.ExternalAccountRef, i.InternalUnits, i.ExternalUnits, i.VarianceUnits, i.AdjustmentUnits,
                i.MatchStatus, i.AdjustmentRemarks, i.AdjustedAt, i.AdjustedBy)).ToList()
        )).ToList();
    }

    public async Task<MiUnitReconcileBatchDto> CreateUnitReconcileBatchAsync(CreateUnitReconcileRequest req, CancellationToken ct)
    {
        if (req.Rows.Count == 0)
            throw new ValidationException("At least one external unit balance row is required for reconciliation.");

        var batch = new MiUnitReconcileBatch
        {
            Id = Guid.NewGuid(),
            BatchNumber = await sequenceService.NextAsync("MI_UREC", "UREC", ct: ct),
            AsOfDate = req.AsOfDate,
            SourceType = req.SourceType,
            TotalItems = req.Rows.Count,
            Notes = req.Notes?.Trim()
        };
        dbContext.MiUnitReconcileBatches.Add(batch);

        int matched = 0, variance = 0;
        foreach (var row in req.Rows)
        {
            // Freedcamp #66772815: Combine Direct + APERD FCP units for reconciliation
            var internalUnits = await ResolveTotalClientUnitBalanceAsync(row.FundId, row.FundClientId, req.AsOfDate, ct);
            var diff = Math.Round(internalUnits - row.ExternalUnits, 10);
            var isMatch = Math.Abs(diff) < 0.0001m;
            if (isMatch) matched++; else variance++;

            dbContext.MiUnitReconcileItems.Add(new MiUnitReconcileItem
            {
                Id = Guid.NewGuid(),
                BatchId = batch.Id,
                FundId = row.FundId,
                FundClientId = row.FundClientId,
                ExternalAccountRef = row.ExternalAccountRef?.Trim(),
                InternalUnits = internalUnits,
                ExternalUnits = row.ExternalUnits,
                VarianceUnits = diff,
                AdjustmentUnits = 0m,
                MatchStatus = isMatch ? MiReconcileMatchStatus.Matched : MiReconcileMatchStatus.Variance
            });
        }

        batch.MatchedCount = matched;
        batch.VarianceCount = variance;
        await dbContext.SaveChangesAsync(ct);

        return (await GetUnitReconcileBatchesAsync(ct)).First(b => b.Id == batch.Id);
    }

    public async Task<MiUnitReconcileBatchDto> ImportUnitReconcileTextAsync(ImportUnitReconcileTextRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.RawText))
            throw new ValidationException("Reconcile file content cannot be empty.");

        var fundsByCode = (await dbContext.MiFunds.AsNoTracking().ToListAsync(ct))
            .ToDictionary(f => f.FundCode, f => f.Id, StringComparer.OrdinalIgnoreCase);
        var clients = await dbContext.MiFundClients.AsNoTracking().ToListAsync(ct);

        var rows = new List<UnitReconcileRowInput>();
        var lines = req.RawText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#') ||
                line.StartsWith("FUND", StringComparison.OrdinalIgnoreCase)) continue;

            var sep = line.Contains('|') ? '|' : (line.Contains('\t') ? '\t' : ',');
            var c = line.Split(sep).Select(x => x.Trim()).ToArray();
            if (c.Length < 3) continue;

            if (!fundsByCode.TryGetValue(c[0], out var fundId)) continue;
            var clientKey = c[1];
            var client = clients.FirstOrDefault(x =>
                string.Equals(x.IfuaNumber, clientKey, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.SidNumber, clientKey, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.ClientCode, clientKey, StringComparison.OrdinalIgnoreCase));
            if (client is null) continue;

            if (!decimal.TryParse(c[2], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var extUnits))
                continue;

            var extRef = c.Length >= 4 && !string.IsNullOrWhiteSpace(c[3]) ? c[3] : clientKey;
            rows.Add(new UnitReconcileRowInput(fundId, client.Id, extRef, extUnits));
        }

        if (rows.Count == 0)
            throw new ValidationException("No valid Fund/Client rows matched in uploaded reconcile content. Expected format: FundCode|IFUA_or_SID_or_ClientCode|ExternalUnits|ExternalRef");

        return await CreateUnitReconcileBatchAsync(new CreateUnitReconcileRequest(req.AsOfDate, req.SourceType, req.Notes, rows), ct);
    }

    public async Task<MiUnitReconcileBatchDto> AdjustUnitReconcileItemAsync(Guid itemId, AdjustUnitReconcileItemRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Remarks))
            throw new ValidationException("Adjustment remarks are mandatory.");

        var item = await dbContext.MiUnitReconcileItems.Include(i => i.Batch)
            .FirstOrDefaultAsync(i => i.Id == itemId, ct)
            ?? throw new NotFoundException("Reconcile item not found.");

        if (item.MatchStatus == MiReconcileMatchStatus.Variance)
        {
            item.Batch.VarianceCount = Math.Max(0, item.Batch.VarianceCount - 1);
            item.Batch.AdjustedCount += 1;
        }

        item.AdjustmentUnits = req.AdjustmentUnits ?? -item.VarianceUnits;
        item.MatchStatus = MiReconcileMatchStatus.Adjusted;
        item.AdjustmentRemarks = req.Remarks.Trim();
        item.AdjustedAt = DateTime.UtcNow;
        item.AdjustedBy = currentUser.Username ?? "SYSTEM";

        await dbContext.SaveChangesAsync(ct);
        return (await GetUnitReconcileBatchesAsync(ct)).First(b => b.Id == item.BatchId);
    }

    // =========================================================================
    // Helpers
    // =========================================================================
    private async Task<(decimal Nav, string Source)> ResolveNavWithSourceAsync(Guid fundId, DateOnly asOfDate, CancellationToken ct)
    {
        var exactCloseNav = await dbContext.MiCloseNavs.AsNoTracking()
            .Where(n => n.FundId == fundId && n.NavDate == asOfDate && n.NavPerUnit > 0)
            .OrderByDescending(n => n.UpdatedAt ?? n.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (exactCloseNav is not null)
            return (exactCloseNav.NavPerUnit, $"CloseNav ({exactCloseNav.NavDate:yyyy-MM-dd})");

        var priorCloseNav = await dbContext.MiCloseNavs.AsNoTracking()
            .Where(n => n.FundId == fundId && n.NavDate < asOfDate && n.NavPerUnit > 0)
            .OrderByDescending(n => n.NavDate)
            .FirstOrDefaultAsync(ct);
        if (priorCloseNav is not null)
            return (priorCloseNav.NavPerUnit, $"Latest CloseNav ({priorCloseNav.NavDate:yyyy-MM-dd})");

        var lastPos = await dbContext.MiUnitClientPositions.AsNoTracking()
            .Where(p => p.FundId == fundId && p.PositionDate <= asOfDate && p.NavPerUnit > 0)
            .OrderByDescending(p => p.PositionDate)
            .FirstOrDefaultAsync(ct);
        if (lastPos is not null)
            return (lastPos.NavPerUnit, $"FCP ({lastPos.PositionDate:yyyy-MM-dd})");

        return (1000.0000000000m, "ParDefault");
    }

    private async Task<DateOnly> AddBusinessDaysAsync(DateOnly startDate, int businessDays, CancellationToken ct)
    {
        if (businessDays <= 0) return startDate;
        var holidays = (await dbContext.MiMarketHolidays.AsNoTracking()
            .Where(h => h.ApprovalStatus == ApprovalStatus.Approved && h.IsSettlementHoliday &&
                        h.HolidayDate >= startDate && h.HolidayDate <= startDate.AddDays(businessDays * 3 + 14))
            .Select(h => h.HolidayDate)
            .ToListAsync(ct)).ToHashSet();

        var cur = startDate;
        int added = 0;
        while (added < businessDays)
        {
            cur = cur.AddDays(1);
            if (cur.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) continue;
            if (holidays.Contains(cur)) continue;
            added++;
        }
        return cur;
    }

    private static decimal ApplyRounding(decimal value, int decimalPlaces, MiRoundingMode mode)
    {
        var dp = Math.Clamp(decimalPlaces, 2, 10);
        var factor = (decimal)Math.Pow(10, dp);
        return mode switch
        {
            MiRoundingMode.RoundDown => Math.Floor(value * factor) / factor,
            MiRoundingMode.RoundUp => Math.Ceiling(value * factor) / factor,
            _ => Math.Round(value, dp, MidpointRounding.AwayFromZero)
        };
    }

    private async Task<decimal> ResolveClientUnitBalanceAsync(Guid fundId, Guid clientId, DateOnly asOfDate, CancellationToken ct)
        => await ResolveTotalClientUnitBalanceAsync(fundId, clientId, asOfDate, ct);

    private async Task<decimal> ResolveTotalClientUnitBalanceAsync(Guid fundId, Guid clientId, DateOnly asOfDate, CancellationToken ct)
    {
        var rows = await dbContext.MiUnitClientPositions.AsNoTracking()
            .Where(p => p.FundId == fundId && p.FundClientId == clientId && p.PositionDate <= asOfDate)
            .OrderByDescending(p => p.PositionDate)
            .ToListAsync(ct);

        return rows
            .GroupBy(p => p.PositionScope)
            .Sum(g => g.First().ClosingUnits);
    }

    private static MiUnitTransactionDto MapUnitTransaction(MiUnitTransaction x) => new(
        x.Id, x.EntryDate, x.NavDate, x.PaymentDate,
        x.TransactionType, x.TransactionChannel, x.TransactionSubType,
        x.FundId, x.Fund.FundCode, x.Fund.FundName,
        x.FundCashAccountId,
        x.FundCashAccount is null ? null : $"{x.FundCashAccount.Bank?.Code} {x.FundCashAccount.AccountNumber}",
        x.CounterpartFundId, x.CounterpartFund?.FundCode, x.CounterpartCashAccountId, x.LinkedSwitchPairId,
        x.TransferGroupId, x.TransferDirection, x.CounterpartClientId, x.CounterpartClient?.DisplayName,
        x.FundClientId, x.FundClient.ClientCode, x.FundClient.DisplayName, x.FundClient.IfuaNumber,
        x.ClientBankAccountId,
        x.ClientBankAccount is null ? null : $"{x.ClientBankAccount.Bank?.Code} {x.ClientBankAccount.AccountNumber}",
        x.AgentId, x.Agent?.Name, x.CurrencyId, x.Currency.Code,
        x.InputMode, x.GrossAmount, x.FeeType, x.FeeCalculationType,
        x.FeePct, x.FeeAmount, x.TaxAmount, x.NetAmount, x.TotalCashAmount,
        x.NavPerUnit, x.EstimatedUnits, x.SettledUnits,
        x.PaymentMethod, x.TransferType, x.SinvestReference, x.Description,
        x.IsHighRiskBreached, x.BreachReason,
        x.PostingStatus, x.PostedAt, x.PostedBy, x.RevisedAt, x.RevisedBy,
        x.DistributedIncomeId, x.RegularInstructionId,
        ProductMiReferenceService.MapMeta(x));

    private static MiDistributedIncomeDto MapDistributedIncome(MiDistributedIncome x) => new(
        x.Id, x.FundId, x.Fund.FundCode, x.Fund.FundName,
        x.CumDate, x.ExDate, x.PaymentDate, x.DistributionPolicyType,
        x.DistributionMode, x.CalculationBasis,
        x.NavDate, x.NavPerUnit, x.EligibleUnitPosition, x.TotalCashAmount, x.IncomePerUnit, x.CashThresholdAmount,
        x.PostingStatus, x.PostedAt, x.PostedBy, x.RevisedAt, x.RevisedBy,
        x.Notes, x.Allocations.Count,
        x.Allocations.Select(a => new MiDistributedIncomeAllocationDto(
            a.Id, a.FundClientId, a.FundClient.ClientCode, a.FundClient.DisplayName,
            a.FundClient.SidNumber, a.FundClient.IfuaNumber, a.FundClient.SalesChannel,
            a.FundClient.Agent?.AgentCode, a.FundClient.Agent?.Name,
            a.EligibleUnits, a.GrossIncomeAmount, a.TaxAmount, a.NetIncomeAmount, a.PayoutMode, a.ReinvestedUnits)).ToList(),
        ProductMiReferenceService.MapMeta(x));
}
