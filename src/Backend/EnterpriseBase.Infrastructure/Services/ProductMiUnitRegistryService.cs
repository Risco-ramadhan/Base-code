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
            .Include(x => x.CounterpartFund)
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
                x.FundClient.ClientCode.ToLower().Contains(s));
        }

        return (await q.OrderByDescending(x => x.NavDate).ThenByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(MapUnitTransaction)
            .ToList();
    }

    public async Task<IReadOnlyList<MiUnitTransactionDto>> CreateUnitTransactionAsync(CreateMiUnitTransactionRequest req, CancellationToken ct)
    {
        var fund = await dbContext.MiFunds.AsNoTracking().Include(f => f.Currency)
            .FirstOrDefaultAsync(f => f.Id == req.FundId, ct)
            ?? throw new NotFoundException("Fund not found.");

        if (fund.IsDormant)
            throw new ValidationException($"Fund '{fund.FundCode}' is dormant and cannot accept transactions.");

        var client = await dbContext.MiFundClients.AsNoTracking()
            .Include(c => c.EffectiveRiskTier)
            .Include(c => c.BankAccounts)
            .FirstOrDefaultAsync(c => c.Id == req.FundClientId, ct)
            ?? throw new NotFoundException("Fund client not found.");

        if (client.IsSuspended)
            throw new ConflictException($"Client '{client.ClientCode}' is currently SUSPENDED and blocked from transacting.");

        // Redemption strict payment method / recipient bank validation (resolves legacy null-crash bug #67127950)
        Guid? resolvedClientBankId = req.ClientBankAccountId;
        if (req.TransactionType == MiUnitTransactionType.Redemption)
        {
            if (string.IsNullOrWhiteSpace(req.PaymentMethod))
                throw new ValidationException("Payment Method is mandatory for Client Redemption.");
            resolvedClientBankId ??= client.BankAccounts.FirstOrDefault(b => b.IsDefaultRedemption)?.Id
                                     ?? client.BankAccounts.FirstOrDefault()?.Id;
            if (!resolvedClientBankId.HasValue)
                throw new ValidationException("Client must have a valid Redemption Bank Account.");
        }

        // Resolve NAV (10-decimal precision): Override -> Latest Position NAV -> Fallback 1000
        var navPerUnit = req.OverrideNavPerUnit is > 0
            ? req.OverrideNavPerUnit.Value
            : await ResolveLatestNavAsync(fund.Id, req.NavDate, ct);

        // Determine available units if AllUnit or Redemption/SwitchingOut
        var currentUnits = await ResolveClientUnitBalanceAsync(fund.Id, client.Id, req.NavDate, ct);
        decimal inputValue = req.InputValue;

        if (req.InputMode == MiUnitInputMode.AllUnit)
        {
            if (currentUnits <= 0)
                throw new ValidationException("Client has no available units to redeem/switch all.");
            inputValue = currentUnits;
        }
        else if (inputValue <= 0)
        {
            throw new ValidationException("Transaction amount / unit value must be greater than zero.");
        }

        // Compute Gross, Fee, Net, TotalCash, and Units cleanly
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
            units = Math.Round(netAmount / navPerUnit, 10);
        }
        else
        {
            // Unit or AllUnit mode
            units = Math.Round(inputValue, 10);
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

        // Pre-Check High Risk / Risk Profile Mismatch (flags without crashing Draft save — fixes bug #64641342)
        var breachReasons = new List<string>();
        if (client.IsWatchlistFlagged)
            breachReasons.Add($"Client Watchlist Flagged ({client.WatchlistMatchSummary})");

        var fundRiskRule = await dbContext.MiFundRiskProfileRules.AsNoTracking()
            .Include(r => r.RiskAppetiteTier)
            .FirstOrDefaultAsync(r => r.FundId == fund.Id && r.ApprovalStatus == ApprovalStatus.Approved, ct);

        if (fundRiskRule is not null && client.EffectiveRiskTier is not null &&
            client.EffectiveRiskTier.RiskLevelOrder < fundRiskRule.RiskAppetiteTier.RiskLevelOrder)
        {
            breachReasons.Add($"Risk Profile Mismatch: Investor ({client.EffectiveRiskTier.Code}) < Fund ({fundRiskRule.RiskAppetiteTier.Code})");
        }

        var isBreached = breachReasons.Count > 0;
        var breachText = isBreached ? string.Join("; ", breachReasons) : null;

        var createdEntities = new List<MiUnitTransaction>();

        if (req.TransactionType == MiUnitTransactionType.SwitchingOut)
        {
            if (!req.CounterpartFundId.HasValue || req.CounterpartFundId.Value == req.FundId)
                throw new ValidationException("Target Fund (Fund To) must be selected and different from Fund From for Switching.");

            var fundTo = await dbContext.MiFunds.AsNoTracking().FirstOrDefaultAsync(f => f.Id == req.CounterpartFundId.Value, ct)
                ?? throw new NotFoundException("Target Fund (Fund To) not found.");

            var pairId = Guid.NewGuid();
            var navTo = req.CounterpartNavPerUnit is > 0
                ? req.CounterpartNavPerUnit.Value
                : await ResolveLatestNavAsync(fundTo.Id, req.NavDate, ct);

            var swOut = new MiUnitTransaction
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_UR_SWO", "SWO", ct: ct),
                EntryDate = req.EntryDate,
                NavDate = req.NavDate,
                PaymentDate = req.PaymentDate ?? req.NavDate,
                TransactionType = MiUnitTransactionType.SwitchingOut,
                TransactionChannel = req.TransactionChannel,
                FundId = fund.Id,
                FundCashAccountId = req.FundCashAccountId,
                CounterpartFundId = fundTo.Id,
                CounterpartCashAccountId = req.CounterpartCashAccountId,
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
                IsHighRiskBreached = isBreached,
                BreachReason = breachText
            };

            var swInUnits = Math.Round(netAmount / navTo, 10);
            var swIn = new MiUnitTransaction
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_UR_SWI", "SWI", ct: ct),
                EntryDate = req.EntryDate,
                NavDate = req.NavDate,
                PaymentDate = req.PaymentDate ?? req.NavDate,
                TransactionType = MiUnitTransactionType.SwitchingIn,
                TransactionChannel = req.TransactionChannel,
                FundId = fundTo.Id,
                FundCashAccountId = req.CounterpartCashAccountId,
                CounterpartFundId = fund.Id,
                CounterpartCashAccountId = req.FundCashAccountId,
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
                IsHighRiskBreached = isBreached,
                BreachReason = breachText
            };

            dbContext.MiUnitTransactions.AddRange(swOut, swIn);
            createdEntities.Add(swOut);
            createdEntities.Add(swIn);
        }
        else
        {
            var prefix = req.TransactionType switch
            {
                MiUnitTransactionType.Subscription => "SUB",
                MiUnitTransactionType.Redemption => "RED",
                MiUnitTransactionType.UnitTransfer => "TRF",
                _ => "URT"
            };

            var trx = new MiUnitTransaction
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync($"MI_UR_{prefix}", prefix, ct: ct),
                EntryDate = req.EntryDate,
                NavDate = req.NavDate,
                PaymentDate = req.PaymentDate,
                TransactionType = req.TransactionType,
                TransactionChannel = req.TransactionChannel,
                FundId = fund.Id,
                FundCashAccountId = req.FundCashAccountId,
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
                PaymentMethod = req.PaymentMethod?.Trim(),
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

            var subUnits = relevantTrx.Where(t => t.TransactionType == MiUnitTransactionType.Subscription).Sum(t => t.SettledUnits);
            var redUnits = relevantTrx.Where(t => t.TransactionType == MiUnitTransactionType.Redemption).Sum(t => t.SettledUnits);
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
    private async Task<decimal> ResolveLatestNavAsync(Guid fundId, DateOnly asOfDate, CancellationToken ct)
    {
        var lastPos = await dbContext.MiUnitClientPositions.AsNoTracking()
            .Where(p => p.FundId == fundId && p.PositionDate <= asOfDate && p.NavPerUnit > 0)
            .OrderByDescending(p => p.PositionDate)
            .FirstOrDefaultAsync(ct);
        return lastPos?.NavPerUnit ?? 1000.0000000000m;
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
        x.FundId, x.Fund.FundCode, x.Fund.FundName, x.FundCashAccountId,
        x.CounterpartFundId, x.CounterpartFund?.FundCode, x.LinkedSwitchPairId,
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
