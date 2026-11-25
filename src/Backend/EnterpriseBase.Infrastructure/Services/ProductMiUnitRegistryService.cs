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
                c.CurrencyId, c.Currency.Code, c.AccountNumber, c.AccountName, c.Purpose,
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

    // =========================================================================
    // 2. APERD Import Staging & Promotion (Transaction From APERD)
    // =========================================================================
    public async Task<IReadOnlyList<MiAperdImportBatchDto>> GetAperdBatchesAsync(CancellationToken ct)
    {
        var batches = await dbContext.MiAperdImportBatches.AsNoTracking()
            .Include(b => b.Rows).ThenInclude(r => r.ResolvedFundClient)
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(ct);

        return batches.Select(b => new MiAperdImportBatchDto(
            b.Id, b.BatchNumber, b.ValueDate, b.SellingAgentCode, b.FileName,
            b.TotalRows, b.ValidRows, b.PromotedRows, b.FailedRows, b.Notes, b.CreatedAt,
            b.Rows.OrderBy(r => r.SaReferenceNo).Select(r => new MiAperdStagingRowDto(
                r.Id, r.BatchId, r.ValueDate, r.SellingAgentCode, r.SaReferenceNo,
                r.FundCode, r.ResolvedFundId, r.ClientSid, r.IfuaNo, r.ResolvedFundClientId, r.ResolvedFundClient?.DisplayName,
                r.TransactionType, r.GrossAmount, r.FeeAmount, r.NetAmount, r.UnitAmount,
                r.PaymentStatus, r.ProcessingStatus, r.ValidationError, r.PromotedUnitTransactionId)).ToList()
        )).ToList();
    }

    public async Task<MiAperdImportBatchDto> ImportAperdBatchAsync(CreateAperdImportBatchRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.SellingAgentCode) || req.Rows.Count == 0)
            throw new ValidationException("Selling Agent Code and at least one staging row are required.");

        var funds = await dbContext.MiFunds.AsNoTracking().ToListAsync(ct);
        var clients = await dbContext.MiFundClients.AsNoTracking().ToListAsync(ct);

        var batch = new MiAperdImportBatch
        {
            Id = Guid.NewGuid(),
            BatchNumber = await sequenceService.NextAsync("MI_APERD_BATCH", "APRD", ct: ct),
            ValueDate = req.ValueDate,
            SellingAgentCode = req.SellingAgentCode.Trim().ToUpperInvariant(),
            FileName = req.FileName?.Trim() ?? $"APERD_{req.SellingAgentCode}_{req.ValueDate:yyyyMMdd}.txt",
            TotalRows = req.Rows.Count,
            Notes = req.Notes?.Trim()
        };
        dbContext.MiAperdImportBatches.Add(batch);

        int validCount = 0, failedCount = 0;
        foreach (var row in req.Rows)
        {
            var matchedFund = funds.FirstOrDefault(f =>
                f.FundCode.Equals(row.FundCode.Trim(), StringComparison.OrdinalIgnoreCase) ||
                (f.SinvestCode != null && f.SinvestCode.Equals(row.FundCode.Trim(), StringComparison.OrdinalIgnoreCase)));

            var matchedClient = clients.FirstOrDefault(c =>
                (!string.IsNullOrWhiteSpace(row.IfuaNo) && string.Equals(c.IfuaNumber, row.IfuaNo.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(row.ClientSid) && string.Equals(c.SidNumber, row.ClientSid.Trim(), StringComparison.OrdinalIgnoreCase)));

            var errors = new List<string>();
            if (matchedFund is null) errors.Add($"Unknown Fund '{row.FundCode}'");
            if (matchedClient is null) errors.Add($"Unknown Client SID/IFUA '{row.ClientSid ?? row.IfuaNo}'");
            if (row.GrossAmount <= 0) errors.Add("Gross Amount must be > 0");

            var isValid = errors.Count == 0;
            if (isValid) validCount++; else failedCount++;

            dbContext.MiAperdTransactionStagings.Add(new MiAperdTransactionStaging
            {
                Id = Guid.NewGuid(),
                BatchId = batch.Id,
                ValueDate = req.ValueDate,
                SellingAgentCode = batch.SellingAgentCode,
                SaReferenceNo = row.SaReferenceNo.Trim(),
                FundCode = row.FundCode.Trim().ToUpperInvariant(),
                ResolvedFundId = matchedFund?.Id,
                ClientSid = row.ClientSid?.Trim().ToUpperInvariant(),
                IfuaNo = row.IfuaNo?.Trim().ToUpperInvariant(),
                ResolvedFundClientId = matchedClient?.Id,
                TransactionType = row.TransactionType,
                GrossAmount = row.GrossAmount,
                FeeAmount = row.FeeAmount,
                NetAmount = Math.Max(0, row.GrossAmount - row.FeeAmount),
                UnitAmount = row.UnitAmount,
                PaymentStatus = row.PaymentStatus.Trim().ToUpperInvariant(),
                ProcessingStatus = isValid ? MiAperdStagingStatus.Validated : MiAperdStagingStatus.Failed,
                ValidationError = errors.Count > 0 ? string.Join("; ", errors) : null
            });
        }

        batch.ValidRows = validCount;
        batch.FailedRows = failedCount;
        await dbContext.SaveChangesAsync(ct);

        return (await GetAperdBatchesAsync(ct)).First(b => b.Id == batch.Id);
    }

    public async Task<PromoteAperdResultDto> PromoteAperdBatchAsync(Guid batchId, bool submitImmediately, CancellationToken ct)
    {
        var batch = await dbContext.MiAperdImportBatches.Include(b => b.Rows)
            .FirstOrDefaultAsync(b => b.Id == batchId, ct)
            ?? throw new NotFoundException("APERD import batch not found.");

        var agent = await dbContext.MiAgents.AsNoTracking()
            .FirstOrDefaultAsync(a => a.AgentCode == batch.SellingAgentCode, ct);

        int promoted = 0, skipped = 0;
        var createdDocs = new List<string>();

        foreach (var row in batch.Rows)
        {
            if (row.ProcessingStatus != MiAperdStagingStatus.Validated || !row.ResolvedFundId.HasValue || !row.ResolvedFundClientId.HasValue)
            {
                skipped++;
                continue;
            }

            var created = await CreateUnitTransactionAsync(new CreateMiUnitTransactionRequest(
                EntryDate: row.ValueDate,
                NavDate: row.ValueDate,
                PaymentDate: row.ValueDate,
                TransactionType: row.TransactionType,
                TransactionChannel: MiUnitTransactionChannel.APERD,
                FundId: row.ResolvedFundId.Value,
                FundCashAccountId: null,
                CounterpartFundId: null,
                CounterpartCashAccountId: null,
                FundClientId: row.ResolvedFundClientId.Value,
                ClientBankAccountId: null,
                AgentId: agent?.Id,
                InputMode: MiUnitInputMode.Amount,
                InputValue: row.GrossAmount,
                FeeType: MiFeeType.Amount,
                FeeCalculationType: MiFeeCalculationType.Include,
                FeeInputValue: row.FeeAmount,
                OverrideNavPerUnit: null,
                CounterpartNavPerUnit: null,
                PaymentMethod: "Transfer",
                TransferType: "S-INVEST",
                SinvestReference: row.SaReferenceNo,
                Description: $"Promoted from APERD Batch {batch.BatchNumber} ({batch.SellingAgentCode})",
                SubmitImmediately: submitImmediately
            ), ct);

            var primary = created.First();
            row.ProcessingStatus = MiAperdStagingStatus.Promoted;
            row.PromotedUnitTransactionId = primary.Id;

            // Link back AperdStagingId on the created transaction
            var trxEntity = await dbContext.MiUnitTransactions.FirstOrDefaultAsync(t => t.Id == primary.Id, ct);
            if (trxEntity is not null) trxEntity.AperdStagingId = row.Id;

            promoted++;
            createdDocs.Add(primary.Workflow.DocumentNumber);
        }

        batch.PromotedRows += promoted;
        await dbContext.SaveChangesAsync(ct);

        return new PromoteAperdResultDto(promoted, skipped, createdDocs);
    }

    // =========================================================================
    // 3. Distributed Income (Create, Post, Revise, Workflow)
    // =========================================================================
    public async Task<IReadOnlyList<MiDistributedIncomeDto>> GetDistributedIncomesAsync(CancellationToken ct)
    {
        var items = await dbContext.MiDistributedIncomes.AsNoTracking()
            .Include(x => x.Fund)
            .Include(x => x.Allocations).ThenInclude(a => a.FundClient)
            .OrderByDescending(x => x.CumDate)
            .ToListAsync(ct);

        return items.Select(MapDistributedIncome).ToList();
    }

    public async Task<MiDistributedIncomeDto> CreateDistributedIncomeAsync(CreateMiDistributedIncomeRequest req, CancellationToken ct)
    {
        if (req.IncomePerUnit <= 0 || req.NavPerUnit <= 0)
            throw new ValidationException("Income Per Unit and NAV Per Unit must be greater than zero.");

        var fund = await dbContext.MiFunds.AsNoTracking().FirstOrDefaultAsync(f => f.Id == req.FundId, ct)
            ?? throw new NotFoundException("Fund not found.");

        var entity = new MiDistributedIncome
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_DIST_INC", "DI", ct: ct),
            FundId = req.FundId,
            CumDate = req.CumDate,
            ExDate = req.ExDate,
            PaymentDate = req.PaymentDate,
            DistributionPolicyType = req.DistributionPolicyType,
            NavDate = req.NavDate,
            NavPerUnit = req.NavPerUnit,
            IncomePerUnit = req.IncomePerUnit,
            CashThresholdAmount = req.CashThresholdAmount,
            PostingStatus = MiPostingStatus.Draft,
            Notes = req.Notes?.Trim()
        };

        dbContext.MiDistributedIncomes.Add(entity);
        await dbContext.SaveChangesAsync(ct);

        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(entity, "SUBMIT", MenuDistIncome, $"Distributed Income {fund.FundCode} {req.CumDate:yyyy-MM-dd}", $"DI/Unit {req.IncomePerUnit}", null, ct);

        return (await GetDistributedIncomesAsync(ct)).First(x => x.Id == entity.Id);
    }

    public async Task<MiDistributedIncomeDto> PostOrReviseDistributedIncomeAsync(Guid id, bool isRevise, CancellationToken ct)
    {
        var di = await dbContext.MiDistributedIncomes
            .Include(x => x.Allocations)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Distributed income record not found.");

        if (di.ApprovalStatus != ApprovalStatus.Approved)
            throw new ConflictException("Distributed Income must be Approved before Posting / Revising allocations.");

        // Remove previous allocations cleanly on Revise
        if (di.Allocations.Count > 0)
        {
            foreach (var oldAlloc in di.Allocations.ToList())
                dbContext.MiDistributedIncomeAllocations.Remove(oldAlloc);
        }

        // Pull latest FCP positions for the Fund on or before CumDate
        var latestPosDate = await dbContext.MiUnitClientPositions.AsNoTracking()
            .Where(p => p.FundId == di.FundId && p.PositionDate <= di.CumDate && p.ClosingUnits > 0)
            .Select(p => (DateOnly?)p.PositionDate)
            .MaxAsync(ct);

        var eligiblePositions = latestPosDate.HasValue
            ? await dbContext.MiUnitClientPositions.AsNoTracking()
                .Where(p => p.FundId == di.FundId && p.PositionDate == latestPosDate.Value && p.ClosingUnits > 0)
                .ToListAsync(ct)
            : [];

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
                ? Math.Round(gross / di.NavPerUnit, 10)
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
        }

        di.TotalCashAmount = totalDistributed;
        var now = DateTime.UtcNow;
        var actor = currentUser.Username ?? "SYSTEM";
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
        (await dbContext.MiRegularInstructionProjects.AsNoTracking().OrderBy(x => x.ProjectCode).ToListAsync(ct))
            .Select(x => new MiRegularInstructionProjectDto(x.Id, x.ProjectCode, x.Name, x.Description, ProductMiReferenceService.MapMeta(x))).ToList();

    public async Task<MiRegularInstructionProjectDto> SaveRegularProjectAsync(SaveMiRegularInstructionProjectRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.ProjectCode) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Project Code and Name are required.");
        var e = new MiRegularInstructionProject
        {
            Id = Guid.NewGuid(),
            DocumentNumber = await sequenceService.NextAsync("MI_REG_PROJ", "RIP", ct: ct),
            ProjectCode = req.ProjectCode.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            Description = req.Description?.Trim()
        };
        dbContext.MiRegularInstructionProjects.Add(e);
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuDistIncome, $"Regular Project {e.ProjectCode}", e.Name, null, ct);
        return new MiRegularInstructionProjectDto(e.Id, e.ProjectCode, e.Name, e.Description, ProductMiReferenceService.MapMeta(e));
    }

    public async Task<IReadOnlyList<MiRegularInstructionDto>> GetRegularInstructionsAsync(CancellationToken ct) =>
        (await dbContext.MiRegularInstructions.AsNoTracking()
            .Include(x => x.FundClient).Include(x => x.Fund).Include(x => x.FundCashAccount).Include(x => x.Project)
            .OrderByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(x => new MiRegularInstructionDto(
                x.Id, x.FundClientId, x.FundClient.ClientCode, x.FundClient.DisplayName,
                x.FundId, x.Fund.FundCode, x.FundCashAccountId, x.FundCashAccount?.AccountNumber,
                x.ProjectId, x.Project?.Name, x.TransactionType, x.StartDate, x.ExpirationDate, x.DebitDayOfMonth,
                x.GrossAmount, x.FeeType, x.FeeValue, x.IsActive, x.Notes, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiRegularInstructionDto> SaveRegularInstructionAsync(SaveMiRegularInstructionRequest req, CancellationToken ct)
    {
        if (req.GrossAmount <= 0) throw new ValidationException("Gross Amount must be greater than zero.");
        if (req.ExpirationDate < req.StartDate) throw new ValidationException("Expiration Date cannot be before Start Date.");

        var e = new MiRegularInstruction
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
            IsActive = req.IsActive,
            Notes = req.Notes?.Trim()
        };
        dbContext.MiRegularInstructions.Add(e);
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuDistIncome, $"Regular Instruction {e.DocumentNumber}", $"Amount {e.GrossAmount:N2}", null, ct);
        return (await GetRegularInstructionsAsync(ct)).First(x => x.Id == e.Id);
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

    public async Task<IReadOnlyList<MiUnitFeeSummaryDto>> GetUnitFeeSummariesAsync(DateOnly? from, DateOnly? to, Guid? fundId, CancellationToken ct)
    {
        var q = dbContext.MiUnitFeeSummaries.AsNoTracking()
            .Include(x => x.Fund).Include(x => x.FundClient).Include(x => x.Agent).AsQueryable();
        if (from.HasValue) q = q.Where(x => x.PositionDate >= from.Value);
        if (to.HasValue) q = q.Where(x => x.PositionDate <= to.Value);
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);

        return (await q.OrderByDescending(x => x.PositionDate).ThenBy(x => x.Fund.FundCode).ToListAsync(ct))
            .Select(x => new MiUnitFeeSummaryDto(
                x.Id, x.PeriodFrom, x.PeriodTo, x.PositionDate,
                x.FundId, x.Fund.FundCode, x.FundClientId, x.FundClient.ClientCode, x.FundClient.DisplayName,
                x.AgentId, x.Agent?.Name, x.ClosingUnits, x.AumValue,
                x.ManagementFeePct, x.ManagementFeeAmount, x.SharingFeePct, x.SharingFeeAmount, x.BatchTag))
            .ToList();
    }

    public async Task<IReadOnlyList<MiUnitFeeSummaryDto>> GenerateUnitFeeSummaryAsync(GenerateUnitFeeSummaryRequest req, CancellationToken ct)
    {
        if (req.PeriodTo < req.PeriodFrom)
            throw new ValidationException("Period To cannot be before Period From.");

        var batchTag = $"FEE-{req.PeriodFrom:yyyyMMdd}-{req.PeriodTo:yyyyMMdd}";

        var posQuery = dbContext.MiUnitClientPositions.AsNoTracking()
            .Include(p => p.Fund)
            .Include(p => p.FundClient)
            .Where(p => p.PositionDate >= req.PeriodFrom && p.PositionDate <= req.PeriodTo && p.ClosingUnits > 0);
        if (req.FundId.HasValue) posQuery = posQuery.Where(p => p.FundId == req.FundId.Value);
        if (req.FundClientId.HasValue) posQuery = posQuery.Where(p => p.FundClientId == req.FundClientId.Value);

        var positions = await posQuery.ToListAsync(ct);
        var feeRules = await dbContext.MiAgentFeeRules.AsNoTracking()
            .Where(r => r.ApprovalStatus == ApprovalStatus.Approved && r.SharingFeeType == MiSharingFeeType.ManagementFee)
            .OrderByDescending(r => r.EffectiveFrom)
            .ToListAsync(ct);

        // Clear existing summaries for the same date range & filter (idempotent)
        var existing = await dbContext.MiUnitFeeSummaries
            .Where(s => s.PositionDate >= req.PeriodFrom && s.PositionDate <= req.PeriodTo &&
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

            dbContext.MiUnitFeeSummaries.Add(new MiUnitFeeSummary
            {
                Id = Guid.NewGuid(),
                PeriodFrom = req.PeriodFrom,
                PeriodTo = req.PeriodTo,
                PositionDate = p.PositionDate,
                FundId = p.FundId,
                FundClientId = p.FundClientId,
                AgentId = p.FundClient.AgentId,
                ClosingUnits = p.ClosingUnits,
                AumValue = p.MarketValue,
                ManagementFeePct = p.Fund.ManagementFeePct,
                ManagementFeeAmount = dailyMgmtFee,
                SharingFeePct = sharePct,
                SharingFeeAmount = shareAmt,
                BatchTag = batchTag
            });
        }

        await dbContext.SaveChangesAsync(ct);
        return await GetUnitFeeSummariesAsync(req.PeriodFrom, req.PeriodTo, req.FundId, ct);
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
                i.ExternalAccountRef, i.InternalUnits, i.ExternalUnits, i.VarianceUnits,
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
            var internalUnits = await ResolveClientUnitBalanceAsync(row.FundId, row.FundClientId, req.AsOfDate, ct);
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
                MatchStatus = isMatch ? MiReconcileMatchStatus.Matched : MiReconcileMatchStatus.Variance
            });
        }

        batch.MatchedCount = matched;
        batch.VarianceCount = variance;
        await dbContext.SaveChangesAsync(ct);

        return (await GetUnitReconcileBatchesAsync(ct)).First(b => b.Id == batch.Id);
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
    {
        var lastPos = await dbContext.MiUnitClientPositions.AsNoTracking()
            .Where(p => p.FundId == fundId && p.FundClientId == clientId && p.PositionDate <= asOfDate)
            .OrderByDescending(p => p.PositionDate)
            .FirstOrDefaultAsync(ct);
        return lastPos?.ClosingUnits ?? 0m;
    }

    private static MiUnitTransactionDto MapUnitTransaction(MiUnitTransaction x) => new(
        x.Id, x.EntryDate, x.NavDate, x.PaymentDate,
        x.TransactionType, x.TransactionChannel,
        x.FundId, x.Fund.FundCode, x.Fund.FundName,
        x.FundCashAccountId,
        x.FundCashAccount is null ? null : $"{x.FundCashAccount.Bank?.Code} {x.FundCashAccount.AccountNumber}",
        x.CounterpartFundId, x.CounterpartFund?.FundCode, x.CounterpartCashAccountId, x.LinkedSwitchPairId,
        x.TransferGroupId, x.TransferDirection, x.CounterpartClientId, x.CounterpartClient?.DisplayName,
        x.FundClientId, x.FundClient.ClientCode, x.FundClient.DisplayName,
        x.ClientBankAccountId,
        x.ClientBankAccount is null ? null : $"{x.ClientBankAccount.Bank?.Code} {x.ClientBankAccount.AccountNumber}",
        x.AgentId, x.Agent?.Name, x.CurrencyId, x.Currency.Code,
        x.InputMode, x.GrossAmount, x.FeeType, x.FeeCalculationType,
        x.FeePct, x.FeeAmount, x.TaxAmount, x.NetAmount, x.TotalCashAmount,
        x.NavPerUnit, x.EstimatedUnits, x.SettledUnits,
        x.PaymentMethod, x.TransferType, x.SinvestReference, x.Description,
        x.IsHighRiskBreached, x.BreachReason,
        ProductMiReferenceService.MapMeta(x));

    private static MiDistributedIncomeDto MapDistributedIncome(MiDistributedIncome x) => new(
        x.Id, x.FundId, x.Fund.FundCode, x.Fund.FundName,
        x.CumDate, x.ExDate, x.PaymentDate, x.DistributionPolicyType,
        x.NavDate, x.NavPerUnit, x.TotalCashAmount, x.IncomePerUnit, x.CashThresholdAmount,
        x.PostingStatus, x.PostedAt, x.PostedBy, x.RevisedAt, x.RevisedBy,
        x.Notes, x.Allocations.Count,
        x.Allocations.Select(a => new MiDistributedIncomeAllocationDto(
            a.Id, a.FundClientId, a.FundClient.ClientCode, a.FundClient.DisplayName,
            a.EligibleUnits, a.GrossIncomeAmount, a.TaxAmount, a.NetIncomeAmount, a.PayoutMode, a.ReinvestedUnits)).ToList(),
        ProductMiReferenceService.MapMeta(x));
}
