using System.Text.Json;
using System.Text.RegularExpressions;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.ProductMi;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Services;

public sealed partial class ProductMiFundAndKycService(
    AppDbContext dbContext,
    ProductMiReferenceService refService,
    DocumentSequenceService sequenceService,
    ICurrentUserService currentUser)
{
    public const string MenuFunds = "MI_FUNDS";
    public const string MenuClients = "MI_CLIENTS";
    public const string MenuCompliance = "MI_COMPLIANCE";

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.IgnoreCase)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^[A-Z]{2}[A-Z0-9]{9}[0-9]$", RegexOptions.IgnoreCase)]
    private static partial Regex IsinRegex();

    private static string DigitsOnly(string? s) => string.IsNullOrWhiteSpace(s) ? string.Empty : new string(s.Where(char.IsDigit).ToArray());

    // =========================================================================
    // 1. Funds, Cash Accounts, Multi-Share Class & Agents
    // =========================================================================
    public async Task<IReadOnlyList<MiFundDto>> GetFundsAsync(ApprovalStatus? status, bool? includeDormant, string? search, CancellationToken ct)
    {
        var q = dbContext.MiFunds.AsNoTracking()
            .Include(x => x.Currency)
            .Include(x => x.CustodianBank)
            .Include(x => x.CustodianBankBranch)
            .AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (includeDormant == false) q = q.Where(x => !x.IsDormant);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x =>
                x.FundCode.ToLower().Contains(s) ||
                x.FundName.ToLower().Contains(s) ||
                (x.SinvestCode != null && x.SinvestCode.ToLower().Contains(s)) ||
                (x.IsinCode != null && x.IsinCode.ToLower().Contains(s)));
        }

        return (await q.OrderBy(x => x.FundCode).ToListAsync(ct))
            .Select(x => new MiFundDto(
                x.Id, x.FundCode, x.FundName, x.FundType,
                x.FundCategory, x.FundTypeInternal,
                x.CurrencyId, x.Currency.Code,
                x.CustodianBankId, x.CustodianBank?.Name,
                x.CustodianBankBranchId, x.CustodianBankBranch?.Name,
                x.SafekeepingAccountNo, x.SinvestCode, x.FundSid,
                x.InternalCode, x.BloombergCode, x.IsinCode, x.NkpdName,
                x.Npwp, x.OjkLetterNo, x.MaxUnits,
                x.IssueDate, x.EffectiveDate, x.LaunchDate, x.MaturityDate,
                x.IsDormant, x.IsMultishareParent, x.IsSyariah,
                x.NeedRecon, x.UseSinvestFee, x.UseInternalClosePrice,
                x.IsHighRiskInvestment, x.IsNonWht, x.AllowSwitching,
                x.ManagementFeePct, x.CustodyFeePct,
                x.MaxSubscriptionFeePct, x.MaxRedemptionFeePct, x.MaxSwitchingFeePct,
                x.DefaultSubscriptionFeePct, x.DefaultRedemptionFeePct, x.DefaultSwitchingFeePct,
                x.ManagementFeeMethod, x.SharingFeeCalculation,
                x.DefaultRedemptionPaymentDays,
                x.NavRoundingMode, x.NavDecimalPrecision,
                x.UnitRoundingMode, x.UnitDecimalPlaces,
                x.MinInitialSubscription, x.MinSubsequentSubscription,
                x.MinRedemptionAmount, x.MinRemainingBalanceUnits, x.MinRemainingBalanceAmount,
                x.MaxRedemptionPerDayPct, x.MaxRedemptionPerDayAmount, x.MaxSwitchingPerDayAmount,
                x.MinSwitchOutAmount, x.MinSwitchInAmount,
                x.Description, ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiFundDto> SaveFundAsync(Guid? id, SaveMiFundRequest req, CancellationToken ct)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(req.FundCode)) errors.Add("Fund Code is required.");
        if (string.IsNullOrWhiteSpace(req.FundName)) errors.Add("Fund Name is required.");
        if (req.CurrencyId == Guid.Empty) errors.Add("Currency is required.");

        // Date consistency validations
        if (req.IssueDate.HasValue && req.EffectiveDate.HasValue && req.IssueDate > req.EffectiveDate)
            errors.Add("Issue Date cannot be after OJK Effective Date.");
        if (req.EffectiveDate.HasValue && req.EffectiveDate > req.LaunchDate)
            errors.Add("OJK Effective Date cannot be after Launch Date.");
        if (req.MaturityDate.HasValue && req.MaturityDate <= req.LaunchDate)
            errors.Add("Maturity Date must be strictly after Launch Date.");
        if (req.FundType == MiFundType.Protected && !req.MaturityDate.HasValue)
            errors.Add("Maturity Date is mandatory for Protected (Terproteksi) funds.");

        // Fee range & consistency validations
        void CheckPct(decimal val, string label) { if (val < 0m || val > 100m) errors.Add($"{label} must be between 0% and 100%."); }
        CheckPct(req.ManagementFeePct, "Management Fee %");
        CheckPct(req.CustodyFeePct, "Custody Fee %");
        CheckPct(req.MaxSubscriptionFeePct, "Max Subscription Fee %");
        CheckPct(req.MaxRedemptionFeePct, "Max Redemption Fee %");
        CheckPct(req.MaxSwitchingFeePct, "Max Switching Fee %");
        CheckPct(req.DefaultSubscriptionFeePct, "Default Subscription Fee %");
        CheckPct(req.DefaultRedemptionFeePct, "Default Redemption Fee %");
        CheckPct(req.DefaultSwitchingFeePct, "Default Switching Fee %");

        if (req.MaxSubscriptionFeePct > 0 && req.DefaultSubscriptionFeePct > req.MaxSubscriptionFeePct)
            errors.Add("Default Subscription Fee % cannot exceed Max Subscription Fee %.");
        if (req.MaxRedemptionFeePct > 0 && req.DefaultRedemptionFeePct > req.MaxRedemptionFeePct)
            errors.Add("Default Redemption Fee % cannot exceed Max Redemption Fee %.");
        if (req.MaxSwitchingFeePct > 0 && req.DefaultSwitchingFeePct > req.MaxSwitchingFeePct)
            errors.Add("Default Switching Fee % cannot exceed Max Switching Fee %.");

        // Precision, Settlement & Threshold validations
        if (req.NavDecimalPrecision is < 2 or > 10) errors.Add("NAV Decimal Precision must be between 2 and 10.");
        if (req.UnitDecimalPlaces is < 2 or > 10) errors.Add("Unit Decimal Places must be between 2 and 10.");
        if (req.DefaultRedemptionPaymentDays is < 0 or > 14) errors.Add("Default Redemption Payment Days (T+N) must be between 0 and 14.");
        if (req.MaxUnits.HasValue && req.MaxUnits.Value <= 0) errors.Add("Max Units must be greater than zero.");
        if (req.MinInitialSubscription < 0 || req.MinSubsequentSubscription < 0 || req.MinRedemptionAmount < 0 ||
            req.MinRemainingBalanceUnits < 0 || req.MinRemainingBalanceAmount < 0 ||
            req.MinSwitchOutAmount < 0 || req.MinSwitchInAmount < 0)
            errors.Add("Transaction threshold amounts/units cannot be negative.");
        if (req.MinInitialSubscription > 0 && req.MinSubsequentSubscription > req.MinInitialSubscription)
            errors.Add("Min Subsequent Subscription cannot exceed Min Initial Subscription.");
        if (req.MaxRedemptionPerDayPct.HasValue && (req.MaxRedemptionPerDayPct.Value <= 0 || req.MaxRedemptionPerDayPct.Value > 100))
            errors.Add("Max Redemption Per Day % must be between 0.01% and 100%.");
        if (req.MaxRedemptionPerDayAmount.HasValue && req.MaxRedemptionPerDayAmount.Value <= 0)
            errors.Add("Max Redemption Per Day Amount must be > 0.");
        if (req.MaxSwitchingPerDayAmount.HasValue && req.MaxSwitchingPerDayAmount.Value <= 0)
            errors.Add("Max Switching Per Day Amount must be > 0.");

        // Format validations (NPWP 15/16 digits, ISIN 12 chars)
        if (!string.IsNullOrWhiteSpace(req.Npwp))
        {
            var npwpDigits = DigitsOnly(req.Npwp);
            if (npwpDigits.Length is not (15 or 16))
                errors.Add("Fund NPWP must contain 15 or 16 digits.");
        }
        if (!string.IsNullOrWhiteSpace(req.IsinCode) && !IsinRegex().IsMatch(req.IsinCode.Trim()))
            errors.Add("ISIN Code must follow ISO 6166 format (12 alphanumeric characters, e.g. IDN000123401).");

        // Branch must match selected custodian bank
        if (req.CustodianBankBranchId.HasValue)
        {
            var branch = await dbContext.MiBankBranches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == req.CustodianBankBranchId.Value, ct);
            if (branch is null)
                errors.Add("Selected Custodian Bank Branch not found.");
            else if (req.CustodianBankId.HasValue && branch.BankId != req.CustodianBankId.Value)
                errors.Add("Custodian Bank Branch does not belong to the selected Custodian Bank.");
        }

        if (errors.Count > 0)
            throw new ValidationException(string.Join(" | ", errors));

        var code = req.FundCode.Trim().ToUpperInvariant();
        if (await dbContext.MiFunds.AnyAsync(x => x.FundCode == code && x.Id != id, ct))
            throw new ConflictException($"Fund Code '{code}' already exists.");

        if (!string.IsNullOrWhiteSpace(req.SinvestCode))
        {
            var sinv = req.SinvestCode.Trim().ToUpperInvariant();
            if (await dbContext.MiFunds.AnyAsync(x => x.SinvestCode == sinv && x.Id != id, ct))
                throw new ConflictException($"S-INVEST Code '{sinv}' is already registered on another fund.");
        }

        MiFund e;
        if (id.HasValue)
        {
            e = await dbContext.MiFunds.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Fund not found.");
            if (!e.IsEditable) throw new ConflictException("Only Draft funds can be edited.");
        }
        else
        {
            e = new MiFund { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_FUND", "FND", ct: ct) };
            dbContext.MiFunds.Add(e);
        }

        e.FundCode = code;
        e.FundName = req.FundName.Trim();
        e.FundType = req.FundType;
        e.FundCategory = req.FundCategory?.Trim();
        e.FundTypeInternal = req.FundTypeInternal?.Trim();
        e.CurrencyId = req.CurrencyId;
        e.CustodianBankId = req.CustodianBankId;
        e.CustodianBankBranchId = req.CustodianBankBranchId;
        e.SafekeepingAccountNo = req.SafekeepingAccountNo?.Trim();
        e.SinvestCode = req.SinvestCode?.Trim().ToUpperInvariant();
        e.FundSid = req.FundSid?.Trim().ToUpperInvariant();
        e.InternalCode = req.InternalCode?.Trim().ToUpperInvariant();
        e.BloombergCode = req.BloombergCode?.Trim().ToUpperInvariant();
        e.IsinCode = req.IsinCode?.Trim().ToUpperInvariant();
        e.NkpdName = req.NkpdName?.Trim();
        e.Npwp = req.Npwp?.Trim();
        e.OjkLetterNo = req.OjkLetterNo?.Trim();
        e.MaxUnits = req.MaxUnits;
        e.IssueDate = req.IssueDate;
        e.EffectiveDate = req.EffectiveDate;
        e.LaunchDate = req.LaunchDate;
        e.MaturityDate = req.MaturityDate;

        e.IsDormant = req.IsDormant;
        e.IsMultishareParent = req.IsMultishareParent;
        e.IsSyariah = req.IsSyariah;
        e.NeedRecon = req.NeedRecon;
        e.UseSinvestFee = req.UseSinvestFee;
        e.UseInternalClosePrice = req.UseInternalClosePrice;
        e.IsHighRiskInvestment = req.IsHighRiskInvestment;
        e.IsNonWht = req.IsNonWht;
        e.AllowSwitching = req.AllowSwitching;

        e.ManagementFeePct = req.ManagementFeePct;
        e.CustodyFeePct = req.CustodyFeePct;
        e.MaxSubscriptionFeePct = req.MaxSubscriptionFeePct;
        e.MaxRedemptionFeePct = req.MaxRedemptionFeePct;
        e.MaxSwitchingFeePct = req.MaxSwitchingFeePct;
        e.DefaultSubscriptionFeePct = req.DefaultSubscriptionFeePct;
        e.DefaultRedemptionFeePct = req.DefaultRedemptionFeePct;
        e.DefaultSwitchingFeePct = req.DefaultSwitchingFeePct;
        e.ManagementFeeMethod = req.ManagementFeeMethod?.Trim();
        e.SharingFeeCalculation = req.SharingFeeCalculation?.Trim();
        e.DefaultRedemptionPaymentDays = req.DefaultRedemptionPaymentDays;
        e.NavRoundingMode = req.NavRoundingMode;
        e.NavDecimalPrecision = Math.Clamp(req.NavDecimalPrecision, 2, 10);
        e.UnitRoundingMode = req.UnitRoundingMode;
        e.UnitDecimalPlaces = Math.Clamp(req.UnitDecimalPlaces, 2, 10);

        e.MinInitialSubscription = req.MinInitialSubscription;
        e.MinSubsequentSubscription = req.MinSubsequentSubscription;
        e.MinRedemptionAmount = req.MinRedemptionAmount;
        e.MinRemainingBalanceUnits = req.MinRemainingBalanceUnits;
        e.MinRemainingBalanceAmount = req.MinRemainingBalanceAmount;
        e.MaxRedemptionPerDayPct = req.MaxRedemptionPerDayPct;
        e.MaxRedemptionPerDayAmount = req.MaxRedemptionPerDayAmount;
        e.MaxSwitchingPerDayAmount = req.MaxSwitchingPerDayAmount;
        e.MinSwitchOutAmount = req.MinSwitchOutAmount;
        e.MinSwitchInAmount = req.MinSwitchInAmount;
        e.Description = req.Description?.Trim();

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuFunds, $"Fund {e.FundCode}", e.FundName, null, ct);

        return (await GetFundsAsync(null, true, null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<MiFundDto> WorkflowFundAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiFunds.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Fund not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuFunds, $"Fund {e.FundCode}", e.FundName, remarks, ct);
        return (await GetFundsAsync(null, true, null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiFundCashAccountDto>> GetFundCashAccountsAsync(Guid? fundId, CancellationToken ct)
    {
        var q = dbContext.MiFundCashAccounts.AsNoTracking()
            .Include(x => x.Fund).Include(x => x.Bank).Include(x => x.BankBranch).Include(x => x.Currency).Include(x => x.Agent).AsQueryable();
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);
        return (await q.OrderBy(x => x.Fund.FundCode).ThenBy(x => x.AccountNumber).ToListAsync(ct))
            .Select(x => new MiFundCashAccountDto(
                x.Id, x.FundId, x.Fund.FundCode, x.BankId, x.Bank.Name, x.BankBranchId, x.BankBranch?.Name,
                x.CurrencyId, x.Currency.Code, x.AgentId, x.Agent?.AgentCode, x.Agent?.Name,
                x.AccountNumber, x.AccountName, x.Purpose, x.IsPublic, x.IsDefaultInvestment,
                ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiFundCashAccountDto> SaveFundCashAccountAsync(Guid? id, SaveMiFundCashAccountRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.AccountNumber) || string.IsNullOrWhiteSpace(req.AccountName))
            throw new ValidationException("Account Number and Account Name are required.");

        var bank = await dbContext.MiBanks.AsNoTracking().FirstOrDefaultAsync(b => b.Id == req.BankId, ct)
            ?? throw new NotFoundException("Bank not found.");
        if (!bank.IsCustodian)
            throw new ValidationException($"Bank '{bank.Code} - {bank.Name}' is not marked as a Custodian Bank. Fund Cash Accounts must belong to a Custodian Bank.");

        if (req.BankBranchId.HasValue)
        {
            var branch = await dbContext.MiBankBranches.AsNoTracking().FirstOrDefaultAsync(b => b.Id == req.BankBranchId.Value, ct)
                ?? throw new NotFoundException("Bank Branch not found.");
            if (branch.BankId != req.BankId)
                throw new ValidationException("Selected Bank Branch does not belong to the selected Custodian Bank.");
        }

        if (req.AgentId.HasValue)
        {
            var agent = await dbContext.MiAgents.AsNoTracking().FirstOrDefaultAsync(a => a.Id == req.AgentId.Value, ct)
                ?? throw new NotFoundException("Selling Agent not found.");
            if (agent.ApprovalStatus != ApprovalStatus.Approved)
                throw new ValidationException($"Selling Agent '{agent.AgentCode}' must be Approved before linking to a Fund Cash Account.");
        }

        var e = id.HasValue
            ? await dbContext.MiFundCashAccounts.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Fund cash account not found.")
            : new MiFundCashAccount { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_FUNDCASH", "FCR", ct: ct) };
        if (!id.HasValue) dbContext.MiFundCashAccounts.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");

        e.FundId = req.FundId;
        e.BankId = req.BankId;
        e.BankBranchId = req.BankBranchId;
        e.CurrencyId = req.CurrencyId;
        e.AgentId = req.AgentId;
        e.AccountNumber = req.AccountNumber.Trim();
        e.AccountName = req.AccountName.Trim();
        e.Purpose = req.Purpose;
        e.IsPublic = req.IsPublic;
        e.IsDefaultInvestment = req.IsDefaultInvestment;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuFunds, $"Fund Cash Ref {e.AccountNumber}", e.AccountName, null, ct);
        return (await GetFundCashAccountsAsync(null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<MiFundCashAccountDto> WorkflowFundCashAccountAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiFundCashAccounts.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Fund cash account not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuFunds, $"Fund Cash Ref {e.AccountNumber}", e.AccountName, remarks, ct);
        return (await GetFundCashAccountsAsync(null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiFundMultiShareClassDto>> GetMultiShareClassesAsync(CancellationToken ct) =>
        (await dbContext.MiFundMultiShareClasses.AsNoTracking().Include(x => x.ParentFund).Include(x => x.ChildFund)
            .OrderByDescending(x => x.EffectiveDate).ToListAsync(ct))
            .Select(x => new MiFundMultiShareClassDto(x.Id, x.EffectiveDate, x.ParentFundId, x.ParentFund.FundCode, x.ChildFundId, x.ChildFund.FundCode, x.ShareClassCode, x.AllocationRatioPct, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiFundMultiShareClassDto> SaveMultiShareClassAsync(Guid? id, SaveMiFundMultiShareClassRequest req, CancellationToken ct)
    {
        if (req.ParentFundId == req.ChildFundId) throw new ValidationException("Parent Fund and Child Fund must be different.");
        if (string.IsNullOrWhiteSpace(req.ShareClassCode)) throw new ValidationException("Share Class Code is required.");
        var e = id.HasValue
            ? await dbContext.MiFundMultiShareClasses.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Mapping not found.")
            : new MiFundMultiShareClass { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_MULTISHARE", "MSC", ct: ct) };
        if (!id.HasValue) dbContext.MiFundMultiShareClasses.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");

        e.EffectiveDate = req.EffectiveDate;
        e.ParentFundId = req.ParentFundId;
        e.ChildFundId = req.ChildFundId;
        e.ShareClassCode = req.ShareClassCode.Trim().ToUpperInvariant();
        e.AllocationRatioPct = req.AllocationRatioPct;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuFunds, $"Multi-Share {e.ShareClassCode}", null, null, ct);
        return (await GetMultiShareClassesAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<MiFundMultiShareClassDto> WorkflowMultiShareClassAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiFundMultiShareClasses.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Mapping not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuFunds, $"Multi-Share {e.ShareClassCode}", null, remarks, ct);
        return (await GetMultiShareClassesAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiAgentDto>> GetAgentsAsync(ApprovalStatus? status, CancellationToken ct)
    {
        var q = dbContext.MiAgents.AsNoTracking().Include(x => x.Bank).Include(x => x.ParentAgent).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        return (await q.OrderBy(x => x.AgentCode).ToListAsync(ct))
            .Select(x => new MiAgentDto(
                x.Id, x.AgentCode, x.Name, x.AgentType, x.Email, x.Phone, x.Fax, x.Address,
                x.Npwp, x.BankId, x.Bank?.Name, x.BankAccountNo, x.IsActive,
                x.ManagementFeeCalculation, x.SharingFeeCalculation,
                x.UsePph23, x.UsePph21, x.UsePpn,
                x.ActiveDate, x.AgentLevel, x.AgentGroup,
                x.ParentAgentId, x.ParentAgent?.AgentCode, x.ParentAgent?.Name,
                x.ParentEffectiveDate, x.Depth, x.AllowedFifo, x.Description,
                ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiAgentDto> SaveAgentAsync(Guid? id, SaveMiAgentRequest req, CancellationToken ct)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(req.AgentCode) || string.IsNullOrWhiteSpace(req.Name))
            errors.Add("Agent Code and Name are required.");
        if (!string.IsNullOrWhiteSpace(req.Email) && !EmailRegex().IsMatch(req.Email.Trim()))
            errors.Add("Agent Email format is invalid.");
        if (!string.IsNullOrWhiteSpace(req.Npwp))
        {
            var npwpDigits = DigitsOnly(req.Npwp);
            if (npwpDigits.Length is not (15 or 16))
                errors.Add("Agent NPWP must contain 15 or 16 digits.");
        }
        if (req.Depth < 0)
            errors.Add("Agent hierarchy Depth cannot be negative.");

        int computedDepth = req.Depth;
        if (req.ParentAgentId.HasValue)
        {
            if (id.HasValue && req.ParentAgentId.Value == id.Value)
                errors.Add("Agent cannot reference itself as Parent Agent.");
            else
            {
                var parent = await dbContext.MiAgents.AsNoTracking().FirstOrDefaultAsync(a => a.Id == req.ParentAgentId.Value, ct);
                if (parent is null)
                    errors.Add("Selected Parent Agent not found.");
                else
                {
                    if (id.HasValue)
                    {
                        var cursor = parent.ParentAgentId;
                        var guard = 0;
                        while (cursor.HasValue && guard++ < 20)
                        {
                            if (cursor.Value == id.Value)
                            {
                                errors.Add("Circular Parent Agent hierarchy detected.");
                                break;
                            }
                            cursor = await dbContext.MiAgents.AsNoTracking()
                                .Where(a => a.Id == cursor.Value)
                                .Select(a => a.ParentAgentId)
                                .FirstOrDefaultAsync(ct);
                        }
                    }
                    if (computedDepth == 0) computedDepth = parent.Depth + 1;
                }
            }
        }

        if (errors.Count > 0)
            throw new ValidationException(string.Join(" | ", errors));

        var code = req.AgentCode.Trim().ToUpperInvariant();
        if (await dbContext.MiAgents.AnyAsync(x => x.AgentCode == code && x.Id != id, ct))
            throw new ConflictException($"Agent Code '{code}' already exists.");

        var e = id.HasValue
            ? await dbContext.MiAgents.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Agent not found.")
            : new MiAgent { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_AGENT", "AGN", ct: ct) };
        if (!id.HasValue) dbContext.MiAgents.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");

        e.AgentCode = code;
        e.Name = req.Name.Trim();
        e.AgentType = req.AgentType;
        e.Email = req.Email?.Trim();
        e.Phone = req.Phone?.Trim();
        e.Fax = req.Fax?.Trim();
        e.Address = req.Address?.Trim();
        e.Npwp = req.Npwp?.Trim();
        e.BankId = req.BankId;
        e.BankAccountNo = req.BankAccountNo?.Trim();
        e.IsActive = req.IsActive;
        e.ManagementFeeCalculation = req.ManagementFeeCalculation?.Trim();
        e.SharingFeeCalculation = req.SharingFeeCalculation?.Trim();
        e.UsePph23 = req.UsePph23;
        e.UsePph21 = req.UsePph21;
        e.UsePpn = req.UsePpn;
        e.ActiveDate = req.ActiveDate;
        e.AgentLevel = req.AgentLevel?.Trim();
        e.AgentGroup = req.AgentGroup?.Trim();
        e.ParentAgentId = req.ParentAgentId;
        e.ParentEffectiveDate = req.ParentAgentId.HasValue ? req.ParentEffectiveDate : null;
        e.Depth = computedDepth;
        e.AllowedFifo = req.AllowedFifo;
        e.Description = req.Description?.Trim();

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuFunds, $"Agent {e.AgentCode}", e.Name, null, ct);
        return (await GetAgentsAsync(null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<MiAgentDto> WorkflowAgentAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiAgents.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Agent not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuFunds, $"Agent {e.AgentCode}", e.Name, remarks, ct);
        return (await GetAgentsAsync(null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiAgentFeeRuleDto>> GetAgentFeeRulesAsync(Guid? agentId, CancellationToken ct)
    {
        var q = dbContext.MiAgentFeeRules.AsNoTracking().Include(x => x.Agent).Include(x => x.Fund).AsQueryable();
        if (agentId.HasValue) q = q.Where(x => x.AgentId == agentId.Value);
        return (await q.OrderByDescending(x => x.EffectiveFrom).ToListAsync(ct))
            .Select(x => new MiAgentFeeRuleDto(x.Id, x.AgentId, x.Agent.AgentCode, x.Agent.Name, x.FundId, x.Fund?.FundCode, x.EffectiveFrom, x.SharingFeeType, x.SharePct, x.IsDirect, ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiAgentFeeRuleDto> SaveAgentFeeRuleAsync(Guid? id, SaveMiAgentFeeRuleRequest req, CancellationToken ct)
    {
        var e = id.HasValue
            ? await dbContext.MiAgentFeeRules.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Agent fee rule not found.")
            : new MiAgentFeeRule { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_AGENTFEE", "AFR", ct: ct) };
        if (!id.HasValue) dbContext.MiAgentFeeRules.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");

        e.AgentId = req.AgentId;
        e.FundId = req.FundId;
        e.EffectiveFrom = req.EffectiveFrom;
        e.SharingFeeType = req.SharingFeeType;
        e.SharePct = req.SharePct;
        e.IsDirect = req.IsDirect;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuFunds, $"Agent Fee {e.DocumentNumber}", $"{e.SharingFeeType} {e.SharePct}%", null, ct);
        return (await GetAgentFeeRulesAsync(null, ct)).First(x => x.Id == e.Id);
    }

    // =========================================================================
    // 2. Compliance: Blacklist, Watchlist Screening & Risk Matrix
    // =========================================================================
    public async Task<IReadOnlyList<MiBlacklistEntryDto>> GetBlacklistAsync(ApprovalStatus? status, MiWatchlistSource? source, string? search, CancellationToken ct)
    {
        var q = dbContext.MiBlacklistEntries.AsNoTracking().AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (source.HasValue) q = q.Where(x => x.WatchlistSource == source.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x =>
                x.FullName.ToLower().Contains(s) ||
                x.ExternalCode.ToLower().Contains(s) ||
                (x.AliasName != null && x.AliasName.ToLower().Contains(s)) ||
                (x.KtpNumber != null && x.KtpNumber.ToLower().Contains(s)) ||
                (x.AccountNumber != null && x.AccountNumber.ToLower().Contains(s)));
        }
        return (await q.OrderByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(x => new MiBlacklistEntryDto(x.Id, x.WatchlistSource, x.ExternalCode, x.FullName, x.AliasName, x.KtpNumber, x.PassportNumber, x.Occupation, x.AccountNumber, x.BankName, x.Description, ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiBlacklistEntryDto> SaveBlacklistEntryAsync(Guid? id, SaveMiBlacklistEntryRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.ExternalCode) || string.IsNullOrWhiteSpace(req.FullName))
            throw new ValidationException("External Code and Full Name are required.");
        var e = id.HasValue
            ? await dbContext.MiBlacklistEntries.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Blacklist entry not found.")
            : new MiBlacklistEntry { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_BLACKLIST", "BLK", ct: ct) };
        if (!id.HasValue) dbContext.MiBlacklistEntries.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft entries can be edited.");

        e.WatchlistSource = req.WatchlistSource;
        e.ExternalCode = req.ExternalCode.Trim();
        e.FullName = req.FullName.Trim();
        e.AliasName = req.AliasName?.Trim();
        e.KtpNumber = req.KtpNumber?.Trim();
        e.PassportNumber = req.PassportNumber?.Trim();
        e.Occupation = req.Occupation?.Trim();
        e.AccountNumber = req.AccountNumber?.Trim();
        e.BankName = req.BankName?.Trim();
        e.Description = req.Description?.Trim();

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuCompliance, $"Blacklist {e.WatchlistSource}: {e.FullName}", e.ExternalCode, null, ct);

        return new MiBlacklistEntryDto(e.Id, e.WatchlistSource, e.ExternalCode, e.FullName, e.AliasName, e.KtpNumber, e.PassportNumber, e.Occupation, e.AccountNumber, e.BankName, e.Description, ProductMiReferenceService.MapMeta(e));
    }

    public async Task<MiBlacklistEntryDto> WorkflowBlacklistEntryAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiBlacklistEntries.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Blacklist entry not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuCompliance, $"Blacklist {e.WatchlistSource}: {e.FullName}", e.ExternalCode, remarks, ct);
        return new MiBlacklistEntryDto(e.Id, e.WatchlistSource, e.ExternalCode, e.FullName, e.AliasName, e.KtpNumber, e.PassportNumber, e.Occupation, e.AccountNumber, e.BankName, e.Description, ProductMiReferenceService.MapMeta(e));
    }

    public async Task<MiWatchlistScreenResultDto> ScreenWatchlistAsync(MiWatchlistScreenRequest req, CancellationToken ct)
    {
        var entries = await dbContext.MiBlacklistEntries.AsNoTracking()
            .Where(x => x.ApprovalStatus == ApprovalStatus.Approved)
            .ToListAsync(ct);

        var name = req.Name?.Trim().ToLowerInvariant();
        var idNo = req.IdentityNumber?.Trim().ToLowerInvariant();
        var acctNo = req.AccountNumber?.Trim().ToLowerInvariant();

        var matches = new List<MiWatchlistMatchDto>();
        foreach (var e in entries)
        {
            var fields = new List<string>();
            if (!string.IsNullOrWhiteSpace(name) && name.Length >= 3)
            {
                if (e.FullName.ToLowerInvariant().Contains(name) || name.Contains(e.FullName.ToLowerInvariant()))
                    fields.Add("FullName");
                else if (!string.IsNullOrWhiteSpace(e.AliasName) && (e.AliasName.ToLowerInvariant().Contains(name) || name.Contains(e.AliasName.ToLowerInvariant())))
                    fields.Add("AliasName");
            }
            if (!string.IsNullOrWhiteSpace(idNo))
            {
                if (!string.IsNullOrWhiteSpace(e.KtpNumber) && e.KtpNumber.Trim().Equals(idNo, StringComparison.OrdinalIgnoreCase))
                    fields.Add("KTP/NIK");
                if (!string.IsNullOrWhiteSpace(e.PassportNumber) && e.PassportNumber.Trim().Equals(idNo, StringComparison.OrdinalIgnoreCase))
                    fields.Add("Passport");
            }
            if (!string.IsNullOrWhiteSpace(acctNo) && !string.IsNullOrWhiteSpace(e.AccountNumber) &&
                e.AccountNumber.Trim().Equals(acctNo, StringComparison.OrdinalIgnoreCase))
            {
                fields.Add("AccountNumber");
            }

            if (fields.Count > 0)
            {
                matches.Add(new MiWatchlistMatchDto(e.Id, e.WatchlistSource, e.ExternalCode, e.FullName, e.KtpNumber, e.AccountNumber, string.Join(", ", fields)));
            }
        }

        return new MiWatchlistScreenResultDto(matches.Count > 0, matches);
    }

    public async Task<IReadOnlyList<MiRiskAppetiteTierDto>> GetRiskTiersAsync(CancellationToken ct) =>
        (await dbContext.MiRiskAppetiteTiers.AsNoTracking().OrderBy(x => x.RiskLevelOrder).ToListAsync(ct))
            .Select(x => new MiRiskAppetiteTierDto(x.Id, x.Code, x.Name, x.MinScore, x.MaxScore, x.RiskLevelOrder, x.Description, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiRiskAppetiteTierDto> SaveRiskTierAsync(Guid? id, SaveMiRiskAppetiteTierRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Code and Name are required.");
        if (req.MaxScore < req.MinScore) throw new ValidationException("Max Score cannot be less than Min Score.");
        var e = id.HasValue
            ? await dbContext.MiRiskAppetiteTiers.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Risk tier not found.")
            : new MiRiskAppetiteTier { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_RISKTIER", "RT", ct: ct) };
        if (!id.HasValue) dbContext.MiRiskAppetiteTiers.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");

        e.Code = req.Code.Trim().ToUpperInvariant();
        e.Name = req.Name.Trim();
        e.MinScore = req.MinScore;
        e.MaxScore = req.MaxScore;
        e.RiskLevelOrder = req.RiskLevelOrder;
        e.Description = req.Description?.Trim();

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuCompliance, $"Risk Tier {e.Code}", e.Name, null, ct);
        return new MiRiskAppetiteTierDto(e.Id, e.Code, e.Name, e.MinScore, e.MaxScore, e.RiskLevelOrder, e.Description, ProductMiReferenceService.MapMeta(e));
    }

    public async Task<IReadOnlyList<MiRiskQuestionnaireDto>> GetRiskQuestionnairesAsync(CancellationToken ct) =>
        (await dbContext.MiRiskQuestionnaires.AsNoTracking().Include(x => x.Options).OrderBy(x => x.SortOrder).ToListAsync(ct))
            .Select(x => new MiRiskQuestionnaireDto(
                x.Id, x.QuestionCode, x.SortOrder, x.TargetInvestorType, x.QuestionText, x.IsActive,
                x.Options.OrderBy(o => o.SortOrder).Select(o => new MiRiskQuestionOptionDto(o.Id, o.OptionCode, o.OptionText, o.ScoreWeight, o.SortOrder)).ToList(),
                ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiRiskQuestionnaireDto> SaveRiskQuestionnaireAsync(Guid? id, SaveMiRiskQuestionnaireRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.QuestionCode) || string.IsNullOrWhiteSpace(req.QuestionText))
            throw new ValidationException("Question Code and Question Text are required.");
        if (req.Options.Count == 0)
            throw new ValidationException("At least one answer option with score weight is required.");

        MiRiskQuestionnaire e;
        if (id.HasValue)
        {
            e = await dbContext.MiRiskQuestionnaires.Include(x => x.Options).FirstOrDefaultAsync(x => x.Id == id.Value, ct)
                ?? throw new NotFoundException("Questionnaire not found.");
            if (!e.IsEditable) throw new ConflictException("Only Draft questionnaires can be edited.");
            foreach (var oldOpt in e.Options.ToList())
                dbContext.MiRiskQuestionOptions.Remove(oldOpt);
        }
        else
        {
            e = new MiRiskQuestionnaire { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_RISKQUEST", "RQ", ct: ct) };
            dbContext.MiRiskQuestionnaires.Add(e);
        }

        e.QuestionCode = req.QuestionCode.Trim().ToUpperInvariant();
        e.SortOrder = req.SortOrder;
        e.TargetInvestorType = req.TargetInvestorType;
        e.QuestionText = req.QuestionText.Trim();
        e.IsActive = req.IsActive;

        foreach (var opt in req.Options)
        {
            dbContext.MiRiskQuestionOptions.Add(new MiRiskQuestionOption
            {
                Id = Guid.NewGuid(),
                QuestionnaireId = e.Id,
                OptionCode = opt.OptionCode.Trim().ToUpperInvariant(),
                OptionText = opt.OptionText.Trim(),
                ScoreWeight = opt.ScoreWeight,
                SortOrder = opt.SortOrder
            });
        }

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuCompliance, $"Questionnaire {e.QuestionCode}", e.QuestionText, null, ct);
        return (await GetRiskQuestionnairesAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiFundRiskProfileRuleDto>> GetFundRiskProfileRulesAsync(CancellationToken ct) =>
        (await dbContext.MiFundRiskProfileRules.AsNoTracking().Include(x => x.Fund).Include(x => x.RiskAppetiteTier)
            .OrderBy(x => x.Fund.FundCode).ToListAsync(ct))
            .Select(x => new MiFundRiskProfileRuleDto(x.Id, x.FundId, x.Fund.FundCode, x.Fund.FundName, x.RiskAppetiteTierId, x.RiskAppetiteTier.Code, x.RiskAppetiteTier.Name, x.Notes, ProductMiReferenceService.MapMeta(x)))
            .ToList();

    public async Task<MiFundRiskProfileRuleDto> SaveFundRiskProfileRuleAsync(Guid? id, SaveMiFundRiskProfileRuleRequest req, CancellationToken ct)
    {
        var e = id.HasValue
            ? await dbContext.MiFundRiskProfileRules.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Fund risk profile rule not found.")
            : new MiFundRiskProfileRule { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_FUNDRISK", "FRP", ct: ct) };
        if (!id.HasValue) dbContext.MiFundRiskProfileRules.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");

        e.FundId = req.FundId;
        e.RiskAppetiteTierId = req.RiskAppetiteTierId;
        e.Notes = req.Notes?.Trim();

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(e, "SUBMIT", MenuCompliance, $"Fund Risk Rule {e.DocumentNumber}", e.Notes, null, ct);
        return (await GetFundRiskProfileRulesAsync(ct)).First(x => x.Id == e.Id);
    }

    // =========================================================================
    // 3. Unified Fund Client (Individual & Institution, Direct & APERD) + KYC
    // =========================================================================
    public async Task<IReadOnlyList<MiFundClientListItemDto>> GetClientsAsync(
        ApprovalStatus? status,
        MiInvestorType? investorType,
        MiSalesChannel? salesChannel,
        MiIfuaStatus? ifuaStatus,
        string? search,
        CancellationToken ct,
        string? viewMode = null)
    {
        var q = dbContext.MiFundClients.AsNoTracking().Include(x => x.Agent).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (investorType.HasValue) q = q.Where(x => x.InvestorType == investorType.Value);
        if (salesChannel.HasValue) q = q.Where(x => x.SalesChannel == salesChannel.Value);
        if (ifuaStatus.HasValue) q = q.Where(x => x.IfuaStatus == ifuaStatus.Value);

        // Freedcamp #63208216 View Grouping: ALL | SID | IFUA | PENDING_IFUA
        if (!string.IsNullOrWhiteSpace(viewMode))
        {
            switch (viewMode.Trim().ToUpperInvariant())
            {
                case "SID":
                    q = q.Where(x => x.SidNumber != null && x.SidNumber != "");
                    break;
                case "IFUA":
                    q = q.Where(x => x.IfuaNumber != null && x.IfuaNumber != "");
                    break;
                case "PENDING_IFUA":
                    q = q.Where(x => x.IfuaNumber == null || x.IfuaNumber == "");
                    break;
            }
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x =>
                x.ClientCode.ToLower().Contains(s) ||
                x.DisplayName.ToLower().Contains(s) ||
                (x.SidNumber != null && x.SidNumber.ToLower().Contains(s)) ||
                (x.IfuaNumber != null && x.IfuaNumber.ToLower().Contains(s)) ||
                (x.CifNumber != null && x.CifNumber.ToLower().Contains(s)));
        }

        return (await q.OrderByDescending(x => x.CreatedAt).ToListAsync(ct))
            .Select(x => new MiFundClientListItemDto(
                x.Id, x.ClientCode, x.CifNumber, x.InvestorType, x.SalesChannel,
                x.AgentId, x.Agent?.Name, x.DisplayName, x.SidNumber, x.IfuaNumber, x.IfuaStatus,
                x.IsActive, x.IsSuspended, x.CantSubscribe, x.CantRedeem, x.CantSwitch, x.IsAffiliated,
                x.OnlineFlag, x.EffectiveRiskAppetiteCode, x.WeightedRiskScore,
                x.IsWatchlistFlagged, x.WatchlistMatchSummary, x.LastAmendmentAt,
                ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiFundClientDetailDto> GetClientDetailAsync(Guid id, CancellationToken ct)
    {
        var c = await dbContext.MiFundClients.AsNoTracking()
            .Include(x => x.Agent)
            .Include(x => x.IndividualProfile)
            .Include(x => x.InstitutionProfile)
            .Include(x => x.BankAccounts).ThenInclude(b => b.Bank)
            .Include(x => x.BankAccounts).ThenInclude(b => b.BankBranch)
            .Include(x => x.BankAccounts).ThenInclude(b => b.Currency)
            .Include(x => x.BeneficialOwners)
            .Include(x => x.FamilyMembers)
            .Include(x => x.Heirs)
            .Include(x => x.Shareholders)
            .Include(x => x.KeyPersons)
            .Include(x => x.AgentAssignments).ThenInclude(a => a.Agent)
            .Include(x => x.Documents)
            .Include(x => x.RiskAssessments).ThenInclude(r => r.ComputedRiskTier)
            .Include(x => x.AmendmentSnapshots)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fund client not found.");

        return new MiFundClientDetailDto(
            c.Id, c.ClientCode, c.CifNumber, c.InvestorType, c.SalesChannel,
            c.AgentId, c.Agent?.Name, c.DisplayName, c.SidNumber, c.IfuaNumber, c.IfuaStatus,
            c.IsActive, c.IsSuspended, c.SuspensionReason,
            c.CantSubscribe, c.CantRedeem, c.CantSwitch, c.IsAffiliated,
            c.OpeningDateSinvest, c.DeactivationDate, c.ActiveStatusMaster, c.ActiveStatusSubRek,
            c.OnlineFlag, c.AssetOwner,
            c.IsSellingAgent, c.SellingAgentCode, c.KycStatementType, c.Description,
            c.LastAmendmentAt, c.ActiveRiskAssessmentId, c.EffectiveRiskTierId, c.EffectiveRiskAppetiteCode, c.WeightedRiskScore,
            c.IsWatchlistFlagged, c.WatchlistMatchSummary,
            c.IndividualProfile is null ? null : new MiClientIndividualProfileDto(
                c.IndividualProfile.FullName, c.IndividualProfile.NikNumber, c.IndividualProfile.PassportNumber,
                c.IndividualProfile.NpwpNumber, c.IndividualProfile.BirthPlace, c.IndividualProfile.BirthDate,
                c.IndividualProfile.Gender, c.IndividualProfile.Nationality, c.IndividualProfile.IdentityCity,
                c.IndividualProfile.IdentityAddress, c.IndividualProfile.CorrespondenceAddress,
                c.IndividualProfile.Email, c.IndividualProfile.PhoneNumber, c.IndividualProfile.Occupation,
                c.IndividualProfile.EmployerName, c.IndividualProfile.IncomeBracket, c.IndividualProfile.SourceOfFund,
                c.IndividualProfile.IsPep, c.IndividualProfile.FamilyRelationshipSummary,
                c.IndividualProfile.FirstName, c.IndividualProfile.MiddleName, c.IndividualProfile.LastName,
                c.IndividualProfile.IdentityType, c.IndividualProfile.IdentityRegDate, c.IndividualProfile.IdentityExpDate, c.IndividualProfile.IdentityLifetime,
                c.IndividualProfile.NpwpRegDate, c.IndividualProfile.BirthCountry, c.IndividualProfile.Religion, c.IndividualProfile.MaritalStatus,
                c.IndividualProfile.Education, c.IndividualProfile.MothersMaidenName, c.IndividualProfile.MobilePhone, c.IndividualProfile.FaxNumber,
                c.IndividualProfile.IdentityCountry, c.IndividualProfile.IdentityProvince, c.IndividualProfile.IdentityDistrict, c.IndividualProfile.IdentitySubDistrict,
                c.IndividualProfile.IdentityRt, c.IndividualProfile.IdentityRw, c.IndividualProfile.IdentityZipCode,
                c.IndividualProfile.CorrespondenceSameAsIdentity, c.IndividualProfile.CorrespondenceCountry, c.IndividualProfile.CorrespondenceProvince,
                c.IndividualProfile.CorrespondenceCity, c.IndividualProfile.CorrespondenceDistrict, c.IndividualProfile.CorrespondenceSubDistrict,
                c.IndividualProfile.CorrespondenceRt, c.IndividualProfile.CorrespondenceRw, c.IndividualProfile.CorrespondenceZipCode,
                c.IndividualProfile.DomicileSameAsIdentity, c.IndividualProfile.DomicileCountry, c.IndividualProfile.DomicileProvince,
                c.IndividualProfile.DomicileCity, c.IndividualProfile.DomicileDistrict, c.IndividualProfile.DomicileSubDistrict,
                c.IndividualProfile.DomicileRt, c.IndividualProfile.DomicileRw, c.IndividualProfile.DomicileZipCode, c.IndividualProfile.DomicileAddress,
                c.IndividualProfile.JobPosition, c.IndividualProfile.LengthOfEmploymentMonths, c.IndividualProfile.AdditionalIncomeBracket,
                c.IndividualProfile.SourceOfFundOther, c.IndividualProfile.InvestmentObjective, c.IndividualProfile.InvestmentObjectiveOther,
                c.IndividualProfile.OfficeCountry, c.IndividualProfile.OfficeProvince, c.IndividualProfile.OfficeCity,
                c.IndividualProfile.OfficeDistrict, c.IndividualProfile.OfficeSubDistrict, c.IndividualProfile.OfficeZipCode,
                c.IndividualProfile.OfficeAddress, c.IndividualProfile.OfficePhone,
                c.IndividualProfile.IsUsPerson, c.IndividualProfile.FatcaStatus, c.IndividualProfile.TinNumber, c.IndividualProfile.ForeignTinNumber, c.IndividualProfile.TinIssuanceCountry,
                c.IndividualProfile.SpouseName),
            c.InstitutionProfile is null ? null : new MiClientInstitutionProfileDto(
                c.InstitutionProfile.CompanyName, c.InstitutionProfile.DeedNumber, c.InstitutionProfile.DeedDate,
                c.InstitutionProfile.NpwpNumber, c.InstitutionProfile.NibNumber, c.InstitutionProfile.DomicileCountry,
                c.InstitutionProfile.LegalForm, c.InstitutionProfile.IndustrySector, c.InstitutionProfile.AssetSizeBracket,
                c.InstitutionProfile.IncomeBracket, c.InstitutionProfile.AnnualRevenue, c.InstitutionProfile.OfficeAddress,
                c.InstitutionProfile.ContactPersonName, c.InstitutionProfile.ContactEmail, c.InstitutionProfile.ContactPhone,
                c.InstitutionProfile.AuthorizedSignatoryName,
                c.InstitutionProfile.CompanyType, c.InstitutionProfile.Characteristic, c.InstitutionProfile.LineOfBusiness, c.InstitutionProfile.LineOfBusinessOther,
                c.InstitutionProfile.EstablishmentPlace, c.InstitutionProfile.EstablishmentDate, c.InstitutionProfile.EstablishmentCountry,
                c.InstitutionProfile.NpwpRegDate, c.InstitutionProfile.SiupNumber, c.InstitutionProfile.SiupExpDate, c.InstitutionProfile.SkdNumber, c.InstitutionProfile.SkdExpDate,
                c.InstitutionProfile.AssetLast1Year, c.InstitutionProfile.AssetLast2Year, c.InstitutionProfile.AssetLast3Year,
                c.InstitutionProfile.OperatingProfitLast1Year, c.InstitutionProfile.OperatingProfitLast2Year, c.InstitutionProfile.OperatingProfitLast3Year,
                c.InstitutionProfile.SourceOfFund, c.InstitutionProfile.SourceOfFundOther, c.InstitutionProfile.InvestmentObjective, c.InstitutionProfile.InvestmentObjectiveOther,
                c.InstitutionProfile.CompanyCountry, c.InstitutionProfile.CompanyProvince, c.InstitutionProfile.CompanyCity,
                c.InstitutionProfile.CompanyDistrict, c.InstitutionProfile.CompanySubDistrict, c.InstitutionProfile.CompanyZipCode,
                c.InstitutionProfile.DomicileSameAsCompany, c.InstitutionProfile.DomicileProvince, c.InstitutionProfile.DomicileCity,
                c.InstitutionProfile.DomicileDistrict, c.InstitutionProfile.DomicileSubDistrict, c.InstitutionProfile.DomicileZipCode, c.InstitutionProfile.DomicileAddress,
                c.InstitutionProfile.FaxNumber, c.InstitutionProfile.Website,
                c.InstitutionProfile.FatcaStatus, c.InstitutionProfile.GiinNumber,
                c.InstitutionProfile.SubstantialUsOwnerName, c.InstitutionProfile.SubstantialUsOwnerAddress, c.InstitutionProfile.SubstantialUsOwnerTin),
            c.BankAccounts.OrderBy(b => b.NoBank).Select(b => new MiClientBankAccountDto(
                b.Id, b.BankId, b.Bank.Name, b.BankBranchId, b.BankBranch?.Name, b.CurrencyId, b.Currency.Code,
                b.AccountNumber, b.AccountHolderName, b.BicCode, b.BiMemberCode, b.IsDefaultRedemption,
                b.ActiveStatus, b.NoBank)).ToList(),
            c.BeneficialOwners.Select(bo => new MiClientBeneficialOwnerDto(
                bo.Id, bo.BoKind, bo.FullName, bo.Relationship, bo.IdentityType, bo.IdentityNumber, bo.IdentityExpDate,
                bo.Nationality, bo.BirthPlace, bo.BirthDate, bo.Email, bo.PhoneNumber,
                bo.Occupation, bo.IncomeBracket, bo.SourceOfFund, bo.Address,
                bo.CompanyType, bo.Characteristic, bo.LineOfBusiness, bo.NibNumber, bo.NpwpNumber,
                bo.OwnershipPct, bo.IsPep)).ToList(),
            c.FamilyMembers.Select(f => new MiClientFamilyMemberDto(
                f.Id, f.Relationship, f.FullName, f.MobilePhone, f.BirthPlace, f.BirthDate,
                f.IdentityType, f.IdentityNumber, f.Occupation, f.IncomeBracket,
                f.SourceOfFund, f.OfficeName, f.JobPosition, f.Address)).ToList(),
            c.Heirs.Select(h => new MiClientHeirDto(
                h.Id, h.FullName, h.Relationship, h.IdentityType, h.IdentityNumber, h.PhoneNumber, h.AllocationPct, h.Address,
                h.RelationshipOther, h.Email)).ToList(),
            c.Shareholders.Select(s => new MiClientShareholderDto(
                s.Id, s.ShareholderType, s.FullName, s.Nationality, s.IdentityOrNibNumber,
                s.RegistrationDate, s.OwnershipPct, s.IsPep, s.RegisteredAddress)).ToList(),
            c.KeyPersons.Select(k => new MiClientKeyPersonDto(
                k.Id, k.RoleType, k.FullName, k.PositionTitle, k.Email, k.PhoneNumber,
                k.BirthPlace, k.BirthDate, k.Nationality, k.IdentityType, k.IdentityNumber,
                k.IdentityExpDate, k.NpwpNumber, k.IsPep, k.Address)).ToList(),
            c.AgentAssignments.OrderByDescending(a => a.EffectiveDate).Select(a => new MiClientAgentAssignmentDto(
                a.Id, a.AgentId, a.Agent.AgentCode, a.Agent.Name, a.EffectiveDate, a.IsPrimary, a.Remarks)).ToList(),
            c.Documents.Select(d => new MiClientDocumentDto(
                d.Id, d.DocumentType, d.DocumentNumber, d.FileName, d.StoragePath, d.ExpiryDate, d.IsVerified)).ToList(),
            c.RiskAssessments.OrderByDescending(r => r.AssessmentDate).Select(r => new MiClientRiskAssessmentDto(
                r.Id, r.AssessmentDate, r.TotalScore, r.ComputedRiskTierId, r.ComputedRiskTierCode, r.ComputedRiskTier.Name,
                r.PortfolioOverrideTierCode, r.AnswersJson, r.IsActive, r.Notes)).ToList(),
            c.AmendmentSnapshots.OrderByDescending(a => a.VersionNumber).Select(a => new MiClientAmendmentSnapshotDto(
                a.Id, a.VersionNumber, a.ChangeType, a.SnapshotJson, a.Remarks, a.RecordedBy, a.RecordedAt)).ToList(),
            ProductMiReferenceService.MapMeta(c));
    }

    public async Task<MiFundClientDetailDto> SaveClientAsync(Guid? id, SaveMiFundClientRequest req, CancellationToken ct)
    {
        var validationErrors = ValidateClientRequest(req, isSubmitting: req.SubmitImmediately);
        if (validationErrors.Count > 0)
            throw new ValidationException(string.Join(" | ", validationErrors));

        var code = req.ClientCode.Trim().ToUpperInvariant();
        if (await dbContext.MiFundClients.AnyAsync(x => x.ClientCode == code && x.Id != id, ct))
            throw new ConflictException($"Client Code '{code}' already exists.");

        if (!string.IsNullOrWhiteSpace(req.SidNumber))
        {
            var sid = req.SidNumber.Trim().ToUpperInvariant();
            if (await dbContext.MiFundClients.AnyAsync(x => x.SidNumber == sid && x.Id != id, ct))
                throw new ConflictException($"SID '{sid}' is already assigned to another client.");
        }

        MiFundClient entity;
        bool isCreate = !id.HasValue;

        if (id.HasValue)
        {
            entity = await dbContext.MiFundClients
                .Include(x => x.IndividualProfile)
                .Include(x => x.InstitutionProfile)
                .Include(x => x.BankAccounts)
                .Include(x => x.BeneficialOwners)
                .Include(x => x.FamilyMembers)
                .Include(x => x.Heirs)
                .Include(x => x.Shareholders)
                .Include(x => x.KeyPersons)
                .Include(x => x.AgentAssignments)
                .Include(x => x.Documents)
                .FirstOrDefaultAsync(x => x.Id == id.Value, ct)
                ?? throw new NotFoundException("Fund client not found.");
            if (!entity.IsEditable)
                throw new ConflictException("Only Draft client records can be edited directly.");
        }
        else
        {
            entity = new MiFundClient
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_CLIENT", "CLT", ct: ct)
            };
            dbContext.MiFundClients.Add(entity);
        }

        entity.ClientCode = code;
        entity.CifNumber = req.CifNumber?.Trim();
        entity.InvestorType = req.InvestorType;
        entity.SalesChannel = req.SalesChannel;
        entity.AgentId = req.AgentId;
        entity.DisplayName = req.DisplayName.Trim();
        entity.SidNumber = req.SidNumber?.Trim().ToUpperInvariant();
        entity.IfuaNumber = req.IfuaNumber?.Trim().ToUpperInvariant();
        entity.IfuaStatus = !string.IsNullOrWhiteSpace(entity.IfuaNumber) ? MiIfuaStatus.Active : MiIfuaStatus.Pending;
        entity.CantSubscribe = req.CantSubscribe;
        entity.CantRedeem = req.CantRedeem;
        entity.CantSwitch = req.CantSwitch;
        entity.IsAffiliated = req.IsAffiliated;
        entity.OpeningDateSinvest = req.OpeningDateSinvest;
        entity.DeactivationDate = req.DeactivationDate;
        entity.ActiveStatusMaster = string.IsNullOrWhiteSpace(req.ActiveStatusMaster) ? "Active" : req.ActiveStatusMaster.Trim();
        entity.ActiveStatusSubRek = string.IsNullOrWhiteSpace(req.ActiveStatusSubRek) ? "Active" : req.ActiveStatusSubRek.Trim();
        entity.OnlineFlag = req.OnlineFlag;
        entity.AssetOwner = req.AssetOwner?.Trim();
        entity.IsSellingAgent = req.IsSellingAgent;
        entity.SellingAgentCode = req.SellingAgentCode?.Trim();
        entity.KycStatementType = req.KycStatementType?.Trim();
        entity.Description = req.Description?.Trim();
        entity.LastAmendmentAt = DateTime.UtcNow;

        // 1-to-1 Investor Type Profile
        if (req.InvestorType == MiInvestorType.Individual && req.IndividualProfile is not null)
        {
            var src = req.IndividualProfile;
            var p = entity.IndividualProfile ?? new MiFundClientIndividualProfile { Id = Guid.NewGuid(), FundClientId = entity.Id };
            if (entity.IndividualProfile is null) dbContext.MiFundClientIndividualProfiles.Add(p);

            p.FullName = string.IsNullOrWhiteSpace(src.FullName) ? entity.DisplayName : src.FullName.Trim();
            p.FirstName = src.FirstName?.Trim();
            p.MiddleName = src.MiddleName?.Trim();
            p.LastName = src.LastName?.Trim();
            p.IdentityType = string.IsNullOrWhiteSpace(src.IdentityType) ? "KTP" : src.IdentityType.Trim();
            p.NikNumber = src.NikNumber?.Trim();
            p.PassportNumber = src.PassportNumber?.Trim();
            p.IdentityRegDate = src.IdentityRegDate;
            p.IdentityExpDate = src.IdentityLifetime ? null : src.IdentityExpDate;
            p.IdentityLifetime = src.IdentityLifetime;
            p.NpwpNumber = src.NpwpNumber?.Trim();
            p.NpwpRegDate = src.NpwpRegDate;
            p.BirthPlace = src.BirthPlace?.Trim();
            p.BirthDate = src.BirthDate;
            p.BirthCountry = string.IsNullOrWhiteSpace(src.BirthCountry) ? "ID" : src.BirthCountry.Trim().ToUpperInvariant();
            p.Gender = src.Gender?.Trim();
            p.Religion = src.Religion?.Trim();
            p.MaritalStatus = src.MaritalStatus?.Trim();
            p.Education = src.Education?.Trim();
            p.MothersMaidenName = src.MothersMaidenName?.Trim();
            p.SpouseName = src.SpouseName?.Trim();
            p.Nationality = string.IsNullOrWhiteSpace(src.Nationality) ? "ID" : src.Nationality.Trim().ToUpperInvariant();
            p.Email = src.Email?.Trim();
            p.PhoneNumber = src.PhoneNumber?.Trim();
            p.MobilePhone = src.MobilePhone?.Trim();
            p.FaxNumber = src.FaxNumber?.Trim();

            // Address 1: Identity
            p.IdentityCountry = string.IsNullOrWhiteSpace(src.IdentityCountry) ? "ID" : src.IdentityCountry.Trim().ToUpperInvariant();
            p.IdentityProvince = src.IdentityProvince?.Trim();
            p.IdentityCity = src.IdentityCity?.Trim();
            p.IdentityDistrict = src.IdentityDistrict?.Trim();
            p.IdentitySubDistrict = src.IdentitySubDistrict?.Trim();
            p.IdentityRt = src.IdentityRt?.Trim();
            p.IdentityRw = src.IdentityRw?.Trim();
            p.IdentityZipCode = src.IdentityZipCode?.Trim();
            p.IdentityAddress = src.IdentityAddress?.Trim();

            // Address 2: Correspondence
            p.CorrespondenceSameAsIdentity = src.CorrespondenceSameAsIdentity;
            p.CorrespondenceCountry = src.CorrespondenceSameAsIdentity ? p.IdentityCountry : (src.CorrespondenceCountry?.Trim().ToUpperInvariant() ?? "ID");
            p.CorrespondenceProvince = src.CorrespondenceSameAsIdentity ? p.IdentityProvince : src.CorrespondenceProvince?.Trim();
            p.CorrespondenceCity = src.CorrespondenceSameAsIdentity ? p.IdentityCity : src.CorrespondenceCity?.Trim();
            p.CorrespondenceDistrict = src.CorrespondenceSameAsIdentity ? p.IdentityDistrict : src.CorrespondenceDistrict?.Trim();
            p.CorrespondenceSubDistrict = src.CorrespondenceSameAsIdentity ? p.IdentitySubDistrict : src.CorrespondenceSubDistrict?.Trim();
            p.CorrespondenceRt = src.CorrespondenceSameAsIdentity ? p.IdentityRt : src.CorrespondenceRt?.Trim();
            p.CorrespondenceRw = src.CorrespondenceSameAsIdentity ? p.IdentityRw : src.CorrespondenceRw?.Trim();
            p.CorrespondenceZipCode = src.CorrespondenceSameAsIdentity ? p.IdentityZipCode : src.CorrespondenceZipCode?.Trim();
            p.CorrespondenceAddress = src.CorrespondenceSameAsIdentity ? p.IdentityAddress : src.CorrespondenceAddress?.Trim();

            // Address 3: Domicile
            p.DomicileSameAsIdentity = src.DomicileSameAsIdentity;
            p.DomicileCountry = src.DomicileSameAsIdentity ? p.IdentityCountry : (src.DomicileCountry?.Trim().ToUpperInvariant() ?? "ID");
            p.DomicileProvince = src.DomicileSameAsIdentity ? p.IdentityProvince : src.DomicileProvince?.Trim();
            p.DomicileCity = src.DomicileSameAsIdentity ? p.IdentityCity : src.DomicileCity?.Trim();
            p.DomicileDistrict = src.DomicileSameAsIdentity ? p.IdentityDistrict : src.DomicileDistrict?.Trim();
            p.DomicileSubDistrict = src.DomicileSameAsIdentity ? p.IdentitySubDistrict : src.DomicileSubDistrict?.Trim();
            p.DomicileRt = src.DomicileSameAsIdentity ? p.IdentityRt : src.DomicileRt?.Trim();
            p.DomicileRw = src.DomicileSameAsIdentity ? p.IdentityRw : src.DomicileRw?.Trim();
            p.DomicileZipCode = src.DomicileSameAsIdentity ? p.IdentityZipCode : src.DomicileZipCode?.Trim();
            p.DomicileAddress = src.DomicileSameAsIdentity ? p.IdentityAddress : src.DomicileAddress?.Trim();

            // Employment & Financial
            p.Occupation = src.Occupation?.Trim();
            p.EmployerName = src.EmployerName?.Trim();
            p.JobPosition = src.JobPosition?.Trim();
            p.LengthOfEmploymentMonths = src.LengthOfEmploymentMonths;
            p.IncomeBracket = src.IncomeBracket?.Trim();
            p.AdditionalIncomeBracket = src.AdditionalIncomeBracket?.Trim();
            p.SourceOfFund = src.SourceOfFund?.Trim();
            p.SourceOfFundOther = src.SourceOfFundOther?.Trim();
            p.InvestmentObjective = src.InvestmentObjective?.Trim();
            p.InvestmentObjectiveOther = src.InvestmentObjectiveOther?.Trim();
            p.OfficeCountry = string.IsNullOrWhiteSpace(src.OfficeCountry) ? "ID" : src.OfficeCountry.Trim().ToUpperInvariant();
            p.OfficeProvince = src.OfficeProvince?.Trim();
            p.OfficeCity = src.OfficeCity?.Trim();
            p.OfficeDistrict = src.OfficeDistrict?.Trim();
            p.OfficeSubDistrict = src.OfficeSubDistrict?.Trim();
            p.OfficeZipCode = src.OfficeZipCode?.Trim();
            p.OfficeAddress = src.OfficeAddress?.Trim();
            p.OfficePhone = src.OfficePhone?.Trim();

            // FATCA/CRS & Compliance
            p.IsPep = src.IsPep;
            p.IsUsPerson = src.IsUsPerson;
            p.FatcaStatus = src.FatcaStatus?.Trim();
            p.TinNumber = src.TinNumber?.Trim();
            p.ForeignTinNumber = src.ForeignTinNumber?.Trim();
            p.TinIssuanceCountry = src.TinIssuanceCountry?.Trim().ToUpperInvariant();
            p.FamilyRelationshipSummary = src.FamilyRelationshipSummary?.Trim();
        }
        else if (req.InvestorType == MiInvestorType.Institution && req.InstitutionProfile is not null)
        {
            var src = req.InstitutionProfile;
            var p = entity.InstitutionProfile ?? new MiFundClientInstitutionProfile { Id = Guid.NewGuid(), FundClientId = entity.Id };
            if (entity.InstitutionProfile is null) dbContext.MiFundClientInstitutionProfiles.Add(p);

            p.CompanyName = string.IsNullOrWhiteSpace(src.CompanyName) ? entity.DisplayName : src.CompanyName.Trim();
            p.CompanyType = src.CompanyType?.Trim();
            p.Characteristic = src.Characteristic?.Trim();
            p.LineOfBusiness = src.LineOfBusiness?.Trim();
            p.LineOfBusinessOther = src.LineOfBusinessOther?.Trim();
            p.DeedNumber = src.DeedNumber?.Trim();
            p.DeedDate = src.DeedDate;
            p.EstablishmentPlace = src.EstablishmentPlace?.Trim();
            p.EstablishmentDate = src.EstablishmentDate;
            p.EstablishmentCountry = string.IsNullOrWhiteSpace(src.EstablishmentCountry) ? "ID" : src.EstablishmentCountry.Trim().ToUpperInvariant();
            p.NpwpNumber = src.NpwpNumber?.Trim();
            p.NpwpRegDate = src.NpwpRegDate;
            p.NibNumber = src.NibNumber?.Trim();
            p.SiupNumber = src.SiupNumber?.Trim();
            p.SiupExpDate = src.SiupExpDate;
            p.SkdNumber = src.SkdNumber?.Trim();
            p.SkdExpDate = src.SkdExpDate;
            p.DomicileCountry = string.IsNullOrWhiteSpace(src.DomicileCountry) ? "ID" : src.DomicileCountry.Trim().ToUpperInvariant();
            p.LegalForm = src.LegalForm?.Trim();
            p.IndustrySector = src.IndustrySector?.Trim();

            p.AssetSizeBracket = src.AssetSizeBracket?.Trim();
            p.IncomeBracket = src.IncomeBracket?.Trim();
            p.AnnualRevenue = src.AnnualRevenue;
            p.AssetLast1Year = src.AssetLast1Year;
            p.AssetLast2Year = src.AssetLast2Year;
            p.AssetLast3Year = src.AssetLast3Year;
            p.OperatingProfitLast1Year = src.OperatingProfitLast1Year;
            p.OperatingProfitLast2Year = src.OperatingProfitLast2Year;
            p.OperatingProfitLast3Year = src.OperatingProfitLast3Year;
            p.SourceOfFund = src.SourceOfFund?.Trim();
            p.SourceOfFundOther = src.SourceOfFundOther?.Trim();
            p.InvestmentObjective = src.InvestmentObjective?.Trim();
            p.InvestmentObjectiveOther = src.InvestmentObjectiveOther?.Trim();

            p.CompanyCountry = string.IsNullOrWhiteSpace(src.CompanyCountry) ? "ID" : src.CompanyCountry.Trim().ToUpperInvariant();
            p.CompanyProvince = src.CompanyProvince?.Trim();
            p.CompanyCity = src.CompanyCity?.Trim();
            p.CompanyDistrict = src.CompanyDistrict?.Trim();
            p.CompanySubDistrict = src.CompanySubDistrict?.Trim();
            p.CompanyZipCode = src.CompanyZipCode?.Trim();
            p.OfficeAddress = src.OfficeAddress?.Trim();

            p.DomicileSameAsCompany = src.DomicileSameAsCompany;
            p.DomicileProvince = src.DomicileSameAsCompany ? p.CompanyProvince : src.DomicileProvince?.Trim();
            p.DomicileCity = src.DomicileSameAsCompany ? p.CompanyCity : src.DomicileCity?.Trim();
            p.DomicileDistrict = src.DomicileSameAsCompany ? p.CompanyDistrict : src.DomicileDistrict?.Trim();
            p.DomicileSubDistrict = src.DomicileSameAsCompany ? p.CompanySubDistrict : src.DomicileSubDistrict?.Trim();
            p.DomicileZipCode = src.DomicileSameAsCompany ? p.CompanyZipCode : src.DomicileZipCode?.Trim();
            p.DomicileAddress = src.DomicileSameAsCompany ? p.OfficeAddress : src.DomicileAddress?.Trim();

            p.ContactPersonName = src.ContactPersonName?.Trim();
            p.ContactEmail = src.ContactEmail?.Trim();
            p.ContactPhone = src.ContactPhone?.Trim();
            p.FaxNumber = src.FaxNumber?.Trim();
            p.Website = src.Website?.Trim();
            p.AuthorizedSignatoryName = src.AuthorizedSignatoryName?.Trim();

            p.FatcaStatus = src.FatcaStatus?.Trim();
            p.GiinNumber = src.GiinNumber?.Trim();
            p.SubstantialUsOwnerName = src.SubstantialUsOwnerName?.Trim();
            p.SubstantialUsOwnerAddress = src.SubstantialUsOwnerAddress?.Trim();
            p.SubstantialUsOwnerTin = src.SubstantialUsOwnerTin?.Trim();
        }

        // Replace child collections atomically inside the same unit of work
        if (!isCreate)
        {
            foreach (var x in entity.BankAccounts.ToList()) dbContext.MiFundClientBankAccounts.Remove(x);
            foreach (var x in entity.BeneficialOwners.ToList()) dbContext.MiFundClientBeneficialOwners.Remove(x);
            foreach (var x in entity.FamilyMembers.ToList()) dbContext.MiFundClientFamilyMembers.Remove(x);
            foreach (var x in entity.Heirs.ToList()) dbContext.MiFundClientHeirs.Remove(x);
            foreach (var x in entity.Shareholders.ToList()) dbContext.MiFundClientShareholders.Remove(x);
            foreach (var x in entity.KeyPersons.ToList()) dbContext.MiFundClientKeyPersons.Remove(x);
            foreach (var x in entity.AgentAssignments.ToList()) dbContext.MiFundClientAgentAssignments.Remove(x);
            foreach (var x in entity.Documents.ToList()) dbContext.MiFundClientDocuments.Remove(x);
        }

        bool hasDefaultBank = req.BankAccounts.Any(b => b.IsDefaultRedemption);
        for (int i = 0; i < req.BankAccounts.Count; i++)
        {
            var b = req.BankAccounts[i];
            dbContext.MiFundClientBankAccounts.Add(new MiFundClientBankAccount
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                BankId = b.BankId,
                BankBranchId = b.BankBranchId,
                CurrencyId = b.CurrencyId,
                AccountNumber = b.AccountNumber.Trim(),
                AccountHolderName = b.AccountHolderName.Trim(),
                BicCode = b.BicCode?.Trim().ToUpperInvariant(),
                BiMemberCode = b.BiMemberCode?.Trim().ToUpperInvariant(),
                ActiveStatus = b.ActiveStatus,
                NoBank = i + 1,
                IsDefaultRedemption = hasDefaultBank ? b.IsDefaultRedemption : i == 0
            });
        }

        foreach (var bo in req.BeneficialOwners)
        {
            dbContext.MiFundClientBeneficialOwners.Add(new MiFundClientBeneficialOwner
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                BoKind = string.IsNullOrWhiteSpace(bo.BoKind) ? "Individual" : bo.BoKind.Trim(),
                FullName = bo.FullName.Trim(),
                Relationship = bo.Relationship?.Trim(),
                IdentityType = bo.IdentityType?.Trim(),
                IdentityNumber = bo.IdentityNumber?.Trim(),
                IdentityExpDate = bo.IdentityExpDate,
                Nationality = bo.Nationality?.Trim(),
                BirthPlace = bo.BirthPlace?.Trim(),
                BirthDate = bo.BirthDate,
                Email = bo.Email?.Trim(),
                PhoneNumber = bo.PhoneNumber?.Trim(),
                Occupation = bo.Occupation?.Trim(),
                IncomeBracket = bo.IncomeBracket?.Trim(),
                SourceOfFund = bo.SourceOfFund?.Trim(),
                Address = bo.Address?.Trim(),
                CompanyType = bo.CompanyType?.Trim(),
                Characteristic = bo.Characteristic?.Trim(),
                LineOfBusiness = bo.LineOfBusiness?.Trim(),
                NibNumber = bo.NibNumber?.Trim(),
                NpwpNumber = bo.NpwpNumber?.Trim(),
                OwnershipPct = bo.OwnershipPct,
                IsPep = bo.IsPep
            });
        }

        foreach (var f in req.FamilyMembers ?? [])
        {
            dbContext.MiFundClientFamilyMembers.Add(new MiFundClientFamilyMember
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                Relationship = f.Relationship.Trim(),
                FullName = f.FullName.Trim(),
                MobilePhone = f.MobilePhone?.Trim(),
                BirthPlace = f.BirthPlace?.Trim(),
                BirthDate = f.BirthDate,
                IdentityType = f.IdentityType?.Trim(),
                IdentityNumber = f.IdentityNumber?.Trim(),
                Occupation = f.Occupation?.Trim(),
                IncomeBracket = f.IncomeBracket?.Trim(),
                SourceOfFund = f.SourceOfFund?.Trim(),
                OfficeName = f.OfficeName?.Trim(),
                JobPosition = f.JobPosition?.Trim(),
                Address = f.Address?.Trim()
            });
        }

        foreach (var h in req.Heirs ?? [])
        {
            dbContext.MiFundClientHeirs.Add(new MiFundClientHeir
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                FullName = h.FullName.Trim(),
                Relationship = h.Relationship.Trim(),
                RelationshipOther = h.RelationshipOther?.Trim(),
                Email = h.Email?.Trim(),
                IdentityType = h.IdentityType?.Trim(),
                IdentityNumber = h.IdentityNumber?.Trim(),
                PhoneNumber = h.PhoneNumber?.Trim(),
                AllocationPct = h.AllocationPct,
                Address = h.Address?.Trim()
            });
        }

        foreach (var s in req.Shareholders ?? [])
        {
            dbContext.MiFundClientShareholders.Add(new MiFundClientShareholder
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                ShareholderType = string.IsNullOrWhiteSpace(s.ShareholderType) ? "Individual" : s.ShareholderType.Trim(),
                FullName = s.FullName.Trim(),
                Nationality = s.Nationality?.Trim().ToUpperInvariant(),
                IdentityOrNibNumber = s.IdentityOrNibNumber?.Trim(),
                RegistrationDate = s.RegistrationDate,
                OwnershipPct = s.OwnershipPct,
                IsPep = s.IsPep,
                RegisteredAddress = s.RegisteredAddress?.Trim()
            });
        }

        foreach (var k in req.KeyPersons ?? [])
        {
            dbContext.MiFundClientKeyPersons.Add(new MiFundClientKeyPerson
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                RoleType = string.IsNullOrWhiteSpace(k.RoleType) ? "BoD" : k.RoleType.Trim(),
                FullName = k.FullName.Trim(),
                PositionTitle = k.PositionTitle?.Trim(),
                Email = k.Email?.Trim(),
                PhoneNumber = k.PhoneNumber?.Trim(),
                BirthPlace = k.BirthPlace?.Trim(),
                BirthDate = k.BirthDate,
                Nationality = k.Nationality?.Trim().ToUpperInvariant(),
                IdentityType = k.IdentityType?.Trim(),
                IdentityNumber = k.IdentityNumber?.Trim(),
                IdentityExpDate = k.IdentityExpDate,
                NpwpNumber = k.NpwpNumber?.Trim(),
                IsPep = k.IsPep,
                Address = k.Address?.Trim()
            });
        }

        foreach (var ag in req.AgentAssignments ?? [])
        {
            dbContext.MiFundClientAgentAssignments.Add(new MiFundClientAgentAssignment
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                AgentId = ag.AgentId,
                EffectiveDate = ag.EffectiveDate,
                IsPrimary = ag.IsPrimary,
                Remarks = ag.Remarks?.Trim()
            });
        }

        foreach (var doc in req.Documents ?? [])
        {
            dbContext.MiFundClientDocuments.Add(new MiFundClientDocument
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                DocumentType = doc.DocumentType.Trim().ToUpperInvariant(),
                DocumentNumber = doc.DocumentNumber.Trim(),
                FileName = doc.FileName?.Trim(),
                StoragePath = doc.StoragePath?.Trim(),
                ExpiryDate = doc.ExpiryDate,
                IsVerified = doc.IsVerified
            });
        }

        // Automatic Watchlist Screening across Client, Bank Account, Beneficial Owners & Key Persons
        var allMatches = new List<string>();
        var mainScreen = await ScreenWatchlistAsync(new MiWatchlistScreenRequest(
            entity.DisplayName,
            req.IndividualProfile?.NikNumber ?? req.IndividualProfile?.PassportNumber ?? req.InstitutionProfile?.NpwpNumber,
            req.BankAccounts.FirstOrDefault()?.AccountNumber), ct);
        allMatches.AddRange(mainScreen.Matches.Select(m => $"[{m.WatchlistSource}:{m.ExternalCode}] {m.FullName} ({m.MatchedField})"));

        foreach (var bo in req.BeneficialOwners)
        {
            var boScreen = await ScreenWatchlistAsync(new MiWatchlistScreenRequest(bo.FullName, bo.IdentityNumber, null), ct);
            allMatches.AddRange(boScreen.Matches.Select(m => $"[BO:{m.WatchlistSource}:{m.ExternalCode}] {m.FullName} ({m.MatchedField})"));
        }
        foreach (var kp in req.KeyPersons ?? [])
        {
            var kpScreen = await ScreenWatchlistAsync(new MiWatchlistScreenRequest(kp.FullName, kp.IdentityNumber, null), ct);
            allMatches.AddRange(kpScreen.Matches.Select(m => $"[{kp.RoleType}:{m.WatchlistSource}:{m.ExternalCode}] {m.FullName} ({m.MatchedField})"));
        }

        var distinctMatches = allMatches.Distinct().ToList();
        entity.IsWatchlistFlagged = distinctMatches.Count > 0;
        entity.WatchlistMatchSummary = distinctMatches.Count > 0 ? string.Join("; ", distinctMatches) : null;

        await dbContext.SaveChangesAsync(ct);

        await AppendAmendmentSnapshotAsync(entity.Id, isCreate ? "CREATE" : "UPDATE", new
        {
            entity.ClientCode,
            entity.DisplayName,
            entity.InvestorType,
            entity.SalesChannel,
            entity.SidNumber,
            entity.IfuaNumber,
            entity.CantSubscribe,
            entity.CantRedeem,
            entity.CantSwitch,
            entity.IsWatchlistFlagged,
            BankCount = req.BankAccounts.Count,
            BoCount = req.BeneficialOwners.Count,
            FamilyCount = req.FamilyMembers?.Count ?? 0,
            HeirCount = req.Heirs?.Count ?? 0,
            ShareholderCount = req.Shareholders?.Count ?? 0,
            KeyPersonCount = req.KeyPersons?.Count ?? 0,
            DocumentCount = req.Documents?.Count ?? 0
        }, isCreate ? "Initial investor KYC registration" : "Updated draft KYC profile", ct);

        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(entity, "SUBMIT", MenuClients, $"Client KYC {entity.ClientCode} - {entity.DisplayName}",
                $"{entity.InvestorType} | {entity.SalesChannel}" + (entity.IsWatchlistFlagged ? " | WATCHLIST HIT!" : ""), null, ct);

        return await GetClientDetailAsync(entity.Id, ct);
    }

    public async Task<MiFundClientDetailDto> WorkflowClientAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiFundClients
            .Include(x => x.IndividualProfile)
            .Include(x => x.InstitutionProfile)
            .Include(x => x.BankAccounts)
            .Include(x => x.BeneficialOwners)
            .Include(x => x.Shareholders)
            .Include(x => x.KeyPersons)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fund client not found.");

        if (string.Equals(action, "SUBMIT", StringComparison.OrdinalIgnoreCase))
        {
            var submitErrors = ValidateClientBeforeSubmit(e);
            if (submitErrors.Count > 0)
                throw new ValidationException("Cannot submit KYC before completing mandatory data: " + string.Join(" | ", submitErrors));
        }

        await refService.ApplyWorkflowActionAsync(e, action, MenuClients, $"Client KYC {e.ClientCode} - {e.DisplayName}", $"{e.InvestorType} | {e.SalesChannel}", remarks, ct);
        return await GetClientDetailAsync(id, ct);
    }

    /// <summary>
    /// Implements Freedcamp Weighted Risk Profile Generator (#66053137 Individual 25% x 4 factors, #66056220 Institution 20% x 5 factors).
    /// </summary>
    public async Task<MiFundClientDetailDto> GenerateWeightedRiskProfileAsync(Guid id, GenerateWeightedRiskProfileRequest req, CancellationToken ct)
    {
        var client = await dbContext.MiFundClients.Include(c => c.RiskAssessments).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fund client not found.");

        void ValidateFactor(decimal score, string label)
        {
            if (score < 1m || score > 5m)
                throw new ValidationException($"{label} score must be between 1 and 5.");
        }

        ValidateFactor(req.Factor1Score, "Factor 1");
        ValidateFactor(req.Factor2Score, "Factor 2");
        ValidateFactor(req.Factor3Score, "Factor 3");
        ValidateFactor(req.Factor4Score, "Factor 4");

        decimal weightedScore;
        object formulaBreakdown;
        if (client.InvestorType == MiInvestorType.Individual)
        {
            weightedScore = Math.Round(0.25m * (req.Factor1Score + req.Factor2Score + req.Factor3Score + req.Factor4Score), 4);
            formulaBreakdown = new
            {
                formula = "25% * (Occupation + FundType + Domicile + Channel)",
                occupation = req.Factor1Score,
                fundType = req.Factor2Score,
                domicile = req.Factor3Score,
                channel = req.Factor4Score,
                weightedScore
            };
        }
        else
        {
            if (!req.Factor5Score.HasValue)
                throw new ValidationException("Institution Weighted Risk Profile requires Factor 5 (Channel Score, 1-5).");
            ValidateFactor(req.Factor5Score.Value, "Factor 5 (Channel)");
            weightedScore = Math.Round(0.20m * (req.Factor1Score + req.Factor2Score + req.Factor3Score + req.Factor4Score + req.Factor5Score.Value), 4);
            formulaBreakdown = new
            {
                formula = "20% * (Characteristic + LineOfBusiness + FundType + Domicile + Channel)",
                characteristic = req.Factor1Score,
                lineOfBusiness = req.Factor2Score,
                fundType = req.Factor3Score,
                domicile = req.Factor4Score,
                channel = req.Factor5Score.Value,
                weightedScore
            };
        }

        // Convert 1..5 weighted score to equivalent 4..20 scale (x4) to align cleanly with configured MiRiskAppetiteTier ranges
        var normalizedIntScore = (int)Math.Round(weightedScore * 4m, MidpointRounding.AwayFromZero);
        var tiers = await dbContext.MiRiskAppetiteTiers.AsNoTracking()
            .Where(t => t.ApprovalStatus == ApprovalStatus.Approved)
            .OrderBy(t => t.MinScore)
            .ToListAsync(ct);

        if (tiers.Count == 0)
            throw new ConflictException("No approved Risk Appetite Tiers configured.");

        var matchedTier = tiers.FirstOrDefault(t => normalizedIntScore >= t.MinScore && normalizedIntScore <= t.MaxScore)
            ?? (normalizedIntScore < tiers.First().MinScore ? tiers.First() : tiers.Last());

        foreach (var prev in client.RiskAssessments.Where(r => r.IsActive))
            prev.IsActive = false;

        var assessment = new MiClientRiskAssessment
        {
            Id = Guid.NewGuid(),
            FundClientId = client.Id,
            AssessmentDate = DateTime.UtcNow,
            TotalScore = normalizedIntScore,
            ComputedRiskTierId = matchedTier.Id,
            ComputedRiskTierCode = matchedTier.Code,
            AnswersJson = JsonSerializer.Serialize(formulaBreakdown),
            IsActive = true,
            Notes = req.Notes?.Trim() ?? $"Weighted KYC Risk Profile ({weightedScore:N2}/5.00)"
        };

        dbContext.MiClientRiskAssessments.Add(assessment);
        client.ActiveRiskAssessmentId = assessment.Id;
        client.EffectiveRiskTierId = matchedTier.Id;
        client.EffectiveRiskAppetiteCode = matchedTier.Code;
        client.WeightedRiskScore = weightedScore;
        client.LastAmendmentAt = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);

        await AppendAmendmentSnapshotAsync(client.Id, "WEIGHTED_RISK_PROFILE", new
        {
            weightedScore,
            normalizedIntScore,
            riskAppetiteCode = matchedTier.Code,
            formulaBreakdown
        }, req.Notes ?? $"Weighted Risk Score {weightedScore:N2} -> {matchedTier.Code}", ct);

        return await GetClientDetailAsync(id, ct);
    }

    private static List<string> ValidateClientRequest(SaveMiFundClientRequest req, bool isSubmitting)
    {
        var errors = new List<string>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        if (string.IsNullOrWhiteSpace(req.ClientCode)) errors.Add("Client Code is required.");
        if (string.IsNullOrWhiteSpace(req.DisplayName)) errors.Add("Display / Full Legal Name is required.");
        if (req.IsSellingAgent && string.IsNullOrWhiteSpace(req.SellingAgentCode))
            errors.Add("Selling Agent Code is required when 'Is Selling Agent' is enabled.");

        if (req.InvestorType == MiInvestorType.Individual && req.IndividualProfile is not null)
        {
            var p = req.IndividualProfile;
            if (!string.IsNullOrWhiteSpace(p.NikNumber))
            {
                var nik = DigitsOnly(p.NikNumber);
                if (nik.Length != 16) errors.Add("Individual NIK / KTP must be exactly 16 digits.");
            }
            if (!string.IsNullOrWhiteSpace(p.NpwpNumber))
            {
                var npwp = DigitsOnly(p.NpwpNumber);
                if (npwp.Length is not (15 or 16)) errors.Add("Individual NPWP must be 15 or 16 digits.");
            }
            if (!string.IsNullOrWhiteSpace(p.Email) && !EmailRegex().IsMatch(p.Email.Trim()))
                errors.Add("Individual Email format is invalid.");
            if (p.BirthDate.HasValue)
            {
                if (p.BirthDate.Value > today) errors.Add("Birth Date cannot be in the future.");
                else if (p.BirthDate.Value > today.AddYears(-17)) errors.Add("Individual investor must be at least 17 years old.");
            }
            if (!p.IdentityLifetime && p.IdentityExpDate.HasValue && p.IdentityExpDate.Value < today)
                errors.Add("Identity Expiration Date is already expired.");
            if (string.Equals(p.SourceOfFund, "OTHERS", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(p.SourceOfFundOther))
                errors.Add("Please specify 'Other Source of Fund' when Source of Fund is OTHERS.");
            if (string.Equals(p.InvestmentObjective, "OTHERS", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(p.InvestmentObjectiveOther))
                errors.Add("Please specify 'Other Investment Objective' when Investment Objective is OTHERS.");
            if (p.LengthOfEmploymentMonths.HasValue && p.LengthOfEmploymentMonths.Value < 0)
                errors.Add("Length of employment cannot be negative.");
            if (p.IsUsPerson && string.IsNullOrWhiteSpace(p.TinNumber) && string.IsNullOrWhiteSpace(p.ForeignTinNumber))
                errors.Add("US Person (FATCA) requires a TIN / Foreign TIN number.");

            if (isSubmitting)
            {
                if (string.IsNullOrWhiteSpace(p.NikNumber) && string.IsNullOrWhiteSpace(p.PassportNumber))
                    errors.Add("NIK/KTP or Passport Number is mandatory before KYC submission.");
                if (!p.BirthDate.HasValue) errors.Add("Birth Date is mandatory before KYC submission.");
                if (string.IsNullOrWhiteSpace(p.IdentityAddress)) errors.Add("Identity Street Address is mandatory before KYC submission.");
                if (string.IsNullOrWhiteSpace(p.Email) && string.IsNullOrWhiteSpace(p.MobilePhone) && string.IsNullOrWhiteSpace(p.PhoneNumber))
                    errors.Add("At least one contact channel (Email or Mobile/Phone) is mandatory.");
                if (string.IsNullOrWhiteSpace(p.Occupation)) errors.Add("Occupation is mandatory before KYC submission.");
                if (string.IsNullOrWhiteSpace(p.SourceOfFund)) errors.Add("Source of Fund is mandatory before KYC submission.");
            }
        }
        else if (req.InvestorType == MiInvestorType.Institution && req.InstitutionProfile is not null)
        {
            var p = req.InstitutionProfile;
            if (!string.IsNullOrWhiteSpace(p.NpwpNumber))
            {
                var npwp = DigitsOnly(p.NpwpNumber);
                if (npwp.Length is not (15 or 16)) errors.Add("Company NPWP must be 15 or 16 digits.");
            }
            if (!string.IsNullOrWhiteSpace(p.NibNumber))
            {
                var nib = DigitsOnly(p.NibNumber);
                if (nib.Length != 13) errors.Add("Company NIB must be exactly 13 digits.");
            }
            if (!string.IsNullOrWhiteSpace(p.ContactEmail) && !EmailRegex().IsMatch(p.ContactEmail.Trim()))
                errors.Add("Institution Contact Email format is invalid.");
            if (p.DeedDate.HasValue && p.DeedDate.Value > today)
                errors.Add("Deed Date cannot be in the future.");
            if (p.EstablishmentDate.HasValue && p.EstablishmentDate.Value > today)
                errors.Add("Establishment Date cannot be in the future.");
            if (p.AnnualRevenue < 0 || p.AssetLast1Year < 0 || p.AssetLast2Year < 0 || p.AssetLast3Year < 0)
                errors.Add("Annual Revenue and 3-Year Asset figures cannot be negative.");
            if (string.Equals(p.LineOfBusiness, "OTHERS", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(p.LineOfBusinessOther))
                errors.Add("Please specify 'Other Line of Business' when OTHERS is selected.");
            if (string.Equals(p.SourceOfFund, "OTHERS", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(p.SourceOfFundOther))
                errors.Add("Please specify 'Other Source of Fund' when OTHERS is selected.");
            if (string.Equals(p.InvestmentObjective, "OTHERS", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(p.InvestmentObjectiveOther))
                errors.Add("Please specify 'Other Investment Objective' when OTHERS is selected.");

            if (isSubmitting)
            {
                if (string.IsNullOrWhiteSpace(p.DeedNumber)) errors.Add("Deed Number (Akta) is mandatory before KYC submission.");
                if (string.IsNullOrWhiteSpace(p.NpwpNumber)) errors.Add("Company NPWP is mandatory before KYC submission.");
                if (string.IsNullOrWhiteSpace(p.OfficeAddress)) errors.Add("Company Office Address is mandatory before KYC submission.");
                if (string.IsNullOrWhiteSpace(p.AuthorizedSignatoryName) && (req.KeyPersons is null || req.KeyPersons.Count == 0))
                    errors.Add("At least one Board of Director / Authorized Officer is required for Institution KYC submission.");
            }
        }

        // Bank accounts validation
        if (isSubmitting && req.BankAccounts.Count == 0)
            errors.Add("At least one Redemption Bank Account is mandatory before KYC submission.");

        var bankKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var ba in req.BankAccounts)
        {
            if (ba.BankId == Guid.Empty || ba.CurrencyId == Guid.Empty)
                errors.Add("Bank and Currency must be selected for every bank account.");
            if (string.IsNullOrWhiteSpace(ba.AccountNumber) || string.IsNullOrWhiteSpace(ba.AccountHolderName))
                errors.Add("Account Number and Account Holder Name are required for every bank account.");
            var key = $"{ba.BankId}:{ba.AccountNumber?.Trim()}";
            if (!bankKeys.Add(key))
                errors.Add($"Duplicate bank account number '{ba.AccountNumber}' on the same bank.");
        }

        // Shareholders ownership total <= 100%
        if (req.Shareholders is { Count: > 0 })
        {
            decimal totalSharePct = 0m;
            foreach (var s in req.Shareholders)
            {
                if (string.IsNullOrWhiteSpace(s.FullName)) errors.Add("Shareholder Name is required.");
                if (s.OwnershipPct <= 0m || s.OwnershipPct > 100m) errors.Add($"Shareholder '{s.FullName}' ownership % must be between 0.01% and 100%.");
                totalSharePct += s.OwnershipPct;
            }
            if (totalSharePct > 100.0001m)
                errors.Add($"Total Shareholder ownership ({totalSharePct:N2}%) cannot exceed 100%.");
        }

        // Heirs allocation total <= 100%
        if (req.Heirs is { Count: > 0 })
        {
            decimal totalHeirPct = 0m;
            foreach (var h in req.Heirs)
            {
                if (string.IsNullOrWhiteSpace(h.FullName) || string.IsNullOrWhiteSpace(h.Relationship))
                    errors.Add("Heir Name and Relationship are required.");
                if (h.AllocationPct.HasValue)
                {
                    if (h.AllocationPct.Value <= 0m || h.AllocationPct.Value > 100m)
                        errors.Add($"Heir '{h.FullName}' allocation % must be between 0.01% and 100%.");
                    totalHeirPct += h.AllocationPct.Value;
                }
            }
            if (totalHeirPct > 100.0001m)
                errors.Add($"Total Heir allocation ({totalHeirPct:N2}%) cannot exceed 100%.");
        }

        // Beneficial Owners ownership total <= 100%
        if (req.BeneficialOwners.Count > 0)
        {
            decimal totalBoPct = 0m;
            foreach (var bo in req.BeneficialOwners)
            {
                if (string.IsNullOrWhiteSpace(bo.FullName)) errors.Add("Beneficial Owner Name is required.");
                if (bo.OwnershipPct.HasValue)
                {
                    if (bo.OwnershipPct.Value <= 0m || bo.OwnershipPct.Value > 100m)
                        errors.Add($"Beneficial Owner '{bo.FullName}' ownership % must be between 0.01% and 100%.");
                    totalBoPct += bo.OwnershipPct.Value;
                }
            }
            if (totalBoPct > 100.0001m)
                errors.Add($"Total Beneficial Owner ownership ({totalBoPct:N2}%) cannot exceed 100%.");
        }

        // Key Persons email format
        foreach (var kp in req.KeyPersons ?? [])
        {
            if (string.IsNullOrWhiteSpace(kp.FullName)) errors.Add("BoD / Authorized Officer Name is required.");
            if (!string.IsNullOrWhiteSpace(kp.Email) && !EmailRegex().IsMatch(kp.Email.Trim()))
                errors.Add($"Invalid email format for {kp.RoleType} '{kp.FullName}'.");
        }

        // Documents validation
        foreach (var doc in req.Documents ?? [])
        {
            if (string.IsNullOrWhiteSpace(doc.DocumentType) || string.IsNullOrWhiteSpace(doc.DocumentNumber))
                errors.Add("Document Type and Document Number are required for every KYC document.");
        }

        return errors;
    }

    private static List<string> ValidateClientBeforeSubmit(MiFundClient e)
    {
        var errors = new List<string>();
        if (e.BankAccounts.Count == 0)
            errors.Add("At least 1 Bank Account is required.");
        if (e.InvestorType == MiInvestorType.Individual)
        {
            var p = e.IndividualProfile;
            if (p is null) errors.Add("Individual KYC Profile is missing.");
            else
            {
                if (string.IsNullOrWhiteSpace(p.NikNumber) && string.IsNullOrWhiteSpace(p.PassportNumber))
                    errors.Add("NIK/KTP or Passport Number is missing.");
                if (string.IsNullOrWhiteSpace(p.IdentityAddress))
                    errors.Add("Identity Address is missing.");
            }
        }
        else
        {
            var p = e.InstitutionProfile;
            if (p is null) errors.Add("Institution Legal Profile is missing.");
            else
            {
                if (string.IsNullOrWhiteSpace(p.DeedNumber)) errors.Add("Company Deed Number is missing.");
                if (string.IsNullOrWhiteSpace(p.NpwpNumber)) errors.Add("Company NPWP is missing.");
                if (string.IsNullOrWhiteSpace(p.OfficeAddress)) errors.Add("Company Office Address is missing.");
            }
        }
        return errors;
    }

    public async Task<MiFundClientDetailDto> UpdateClientSidIfuaAsync(Guid id, UpdateClientSidIfuaRequest req, CancellationToken ct)
    {
        var e = await dbContext.MiFundClients.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Fund client not found.");
        e.SidNumber = req.SidNumber?.Trim().ToUpperInvariant();
        e.IfuaNumber = req.IfuaNumber?.Trim().ToUpperInvariant();
        e.IfuaStatus = req.IfuaStatus;
        e.LastAmendmentAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(ct);

        await AppendAmendmentSnapshotAsync(e.Id, "SID_IFUA", new { e.SidNumber, e.IfuaNumber, e.IfuaStatus }, req.Remarks ?? "SID/IFUA updated", ct);
        return await GetClientDetailAsync(id, ct);
    }

    public async Task<MiFundClientDetailDto> ToggleClientSuspendAsync(Guid id, ToggleClientSuspendRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Reason)) throw new ValidationException("Suspension / activation reason is mandatory.");
        var e = await dbContext.MiFundClients.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Fund client not found.");
        e.IsSuspended = req.IsSuspended;
        e.SuspensionReason = req.IsSuspended ? req.Reason.Trim() : null;
        e.IfuaStatus = req.IsSuspended ? MiIfuaStatus.Suspended : (string.IsNullOrWhiteSpace(e.IfuaNumber) ? MiIfuaStatus.Pending : MiIfuaStatus.Active);
        e.LastAmendmentAt = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(ct);

        await AppendAmendmentSnapshotAsync(e.Id, req.IsSuspended ? "SUSPEND" : "UNSUSPEND", new { e.IsSuspended, e.SuspensionReason, e.IfuaStatus }, req.Reason.Trim(), ct);
        return await GetClientDetailAsync(id, ct);
    }

    public async Task<MiFundClientDetailDto> SubmitClientRiskAssessmentAsync(Guid id, SubmitClientRiskAssessmentRequest req, CancellationToken ct)
    {
        if (req.SelectedOptionIds.Count == 0)
            throw new ValidationException("Please select at least one answer option to compute Risk Appetite.");

        var client = await dbContext.MiFundClients.Include(c => c.RiskAssessments).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fund client not found.");

        var selectedOptions = await dbContext.MiRiskQuestionOptions
            .AsNoTracking()
            .Include(o => o.Questionnaire)
            .Where(o => req.SelectedOptionIds.Contains(o.Id))
            .ToListAsync(ct);

        if (selectedOptions.Count == 0)
            throw new ValidationException("No valid risk questionnaire options found.");

        var totalScore = selectedOptions.Sum(o => o.ScoreWeight);

        var tiers = await dbContext.MiRiskAppetiteTiers.AsNoTracking()
            .Where(t => t.ApprovalStatus == ApprovalStatus.Approved)
            .OrderBy(t => t.MinScore)
            .ToListAsync(ct);

        if (tiers.Count == 0)
            throw new ConflictException("No approved Risk Appetite Tiers configured.");

        var matchedTier = tiers.FirstOrDefault(t => totalScore >= t.MinScore && totalScore <= t.MaxScore)
            ?? (totalScore < tiers.First().MinScore ? tiers.First() : tiers.Last());

        // Deactivate prior active assessments
        foreach (var prev in client.RiskAssessments.Where(r => r.IsActive))
            prev.IsActive = false;

        var answersPayload = selectedOptions.OrderBy(o => o.Questionnaire.SortOrder).Select(o => new
        {
            questionCode = o.Questionnaire.QuestionCode,
            questionText = o.Questionnaire.QuestionText,
            optionCode = o.OptionCode,
            optionText = o.OptionText,
            score = o.ScoreWeight
        });

        var assessment = new MiClientRiskAssessment
        {
            Id = Guid.NewGuid(),
            FundClientId = client.Id,
            AssessmentDate = DateTime.UtcNow,
            TotalScore = totalScore,
            ComputedRiskTierId = matchedTier.Id,
            ComputedRiskTierCode = matchedTier.Code,
            AnswersJson = JsonSerializer.Serialize(answersPayload),
            IsActive = true,
            Notes = req.Notes?.Trim()
        };

        dbContext.MiClientRiskAssessments.Add(assessment);

        // Immediately sync KYC Risk Appetite on FundClient (fixes legacy desync bug #67444125)
        client.ActiveRiskAssessmentId = assessment.Id;
        client.EffectiveRiskTierId = matchedTier.Id;
        client.EffectiveRiskAppetiteCode = matchedTier.Code;
        client.LastAmendmentAt = DateTime.UtcNow;

        await dbContext.SaveChangesAsync(ct);

        await AppendAmendmentSnapshotAsync(client.Id, "RISK_ASSESSMENT", new
        {
            totalScore,
            riskAppetiteCode = matchedTier.Code,
            riskAppetiteName = matchedTier.Name
        }, req.Notes ?? $"Computed score {totalScore} -> {matchedTier.Code}", ct);

        return await GetClientDetailAsync(id, ct);
    }

    /// <summary>
    /// S-INVEST PTP Export for New SID, New IFUA, and Amendment (Freedcamp #63460371).
    /// </summary>
    public async Task<MiTextExportFileDto> ExportSinvestClientsAsync(
        string exportType, MiInvestorType investorType, DateOnly dateFrom, DateOnly dateTo, CancellationToken ct)
    {
        var typeNorm = (exportType ?? "NEW_SID").Trim().ToUpperInvariant();
        var fromDt = dateFrom.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var toDt = dateTo.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);

        var q = dbContext.MiFundClients.AsNoTracking()
            .Include(x => x.IndividualProfile)
            .Include(x => x.InstitutionProfile)
            .Include(x => x.BankAccounts).ThenInclude(b => b.Bank)
            .Include(x => x.BankAccounts).ThenInclude(b => b.Currency)
            .Where(x => x.InvestorType == investorType && x.CreatedAt >= fromDt && x.CreatedAt <= toDt);

        if (typeNorm == "NEW_IFUA")
            q = q.Where(x => x.IfuaNumber == null || x.IfuaNumber == "");
        else if (typeNorm == "AMENDMENT")
            q = q.Where(x => x.SidNumber != null && x.SidNumber != "");

        var clients = await q.OrderBy(x => x.ClientCode).ToListAsync(ct);
        var sb = new System.Text.StringBuilder();

        if (typeNorm == "NEW_IFUA")
        {
            sb.AppendLine("TYPE|INVESTOR_TYPE|CLIENT_CODE|SID|IFUA|DISPLAY_NAME|ASSET_OWNER|DEFAULT_BANK_BIC|DEFAULT_BANK_ACC|CURRENCY|OPENING_DATE");
            foreach (var c in clients)
            {
                var defBank = c.BankAccounts.FirstOrDefault(b => b.IsDefaultRedemption) ?? c.BankAccounts.FirstOrDefault();
                sb.AppendLine(string.Join('|',
                    "NEW_IFUA", c.InvestorType, c.ClientCode, c.SidNumber ?? "", c.IfuaNumber ?? "",
                    c.DisplayName, c.AssetOwner ?? "1", defBank?.BicCode ?? "", defBank?.AccountNumber ?? "",
                    defBank?.Currency.Code ?? "IDR", c.OpeningDateSinvest?.ToString("yyyyMMdd") ?? ""));
            }
        }
        else if (investorType == MiInvestorType.Individual)
        {
            sb.AppendLine("TYPE|CLIENT_CODE|SID|IFUA|FIRST_NAME|MIDDLE_NAME|LAST_NAME|NATIONALITY|ID_TYPE|NIK_OR_PASSPORT|ID_EXP|NPWP|BIRTH_PLACE|BIRTH_DATE|GENDER|MARITAL|RELIGION|EDUCATION|MOTHER_MAIDEN|SPOUSE_NAME|EMAIL|MOBILE|ID_ADDR|OCCUPATION|INCOME|SOURCE_OF_FUND|INV_OBJ|BANK_BIC|BANK_ACC|AMENDMENT_BLANK_48_71");
            foreach (var c in clients)
            {
                var p = c.IndividualProfile;
                var defBank = c.BankAccounts.FirstOrDefault(b => b.IsDefaultRedemption) ?? c.BankAccounts.FirstOrDefault();
                var isAmend = typeNorm == "AMENDMENT";
                sb.AppendLine(string.Join('|',
                    typeNorm, c.ClientCode, c.SidNumber ?? "", c.IfuaNumber ?? "",
                    p?.FirstName ?? c.DisplayName, p?.MiddleName ?? "", p?.LastName ?? "",
                    p?.Nationality ?? "ID", p?.IdentityType ?? "KTP",
                    !string.IsNullOrWhiteSpace(p?.NikNumber) ? p!.NikNumber : (p?.PassportNumber ?? ""),
                    p?.IdentityExpDate?.ToString("yyyyMMdd") ?? "", p?.NpwpNumber ?? "",
                    p?.BirthPlace ?? "", p?.BirthDate?.ToString("yyyyMMdd") ?? "",
                    p?.Gender ?? "", p?.MaritalStatus ?? "", p?.Religion ?? "", p?.Education ?? "",
                    p?.MothersMaidenName ?? "", p?.SpouseName ?? "", p?.Email ?? "", p?.MobilePhone ?? p?.PhoneNumber ?? "",
                    p?.IdentityAddress ?? "", p?.Occupation ?? "", p?.IncomeBracket ?? "",
                    p?.SourceOfFund ?? "", p?.InvestmentObjective ?? "",
                    isAmend ? "" : (defBank?.BicCode ?? ""),
                    isAmend ? "" : (defBank?.AccountNumber ?? ""),
                    isAmend ? "" : "N"));
            }
        }
        else
        {
            sb.AppendLine("TYPE|CLIENT_CODE|SID|IFUA|COMPANY_NAME|COMPANY_TYPE|CHARACTERISTIC|LOB|DOMICILE|NPWP|NIB|DEED_NO|DEED_DATE|EST_PLACE|EST_DATE|EMAIL|PHONE|ADDR|ASSET_Y1|PROFIT_Y1|SOURCE_OF_FUND|INV_OBJ|BANK_BIC|BANK_ACC|AMENDMENT_BLANK_67_90");
            foreach (var c in clients)
            {
                var p = c.InstitutionProfile;
                var defBank = c.BankAccounts.FirstOrDefault(b => b.IsDefaultRedemption) ?? c.BankAccounts.FirstOrDefault();
                var isAmend = typeNorm == "AMENDMENT";
                sb.AppendLine(string.Join('|',
                    typeNorm, c.ClientCode, c.SidNumber ?? "", c.IfuaNumber ?? "",
                    p?.CompanyName ?? c.DisplayName, p?.CompanyType ?? "", p?.Characteristic ?? "",
                    p?.LineOfBusiness ?? "", p?.DomicileCountry ?? "ID", p?.NpwpNumber ?? "", p?.NibNumber ?? "",
                    p?.DeedNumber ?? "", p?.DeedDate?.ToString("yyyyMMdd") ?? "",
                    p?.EstablishmentPlace ?? "", p?.EstablishmentDate?.ToString("yyyyMMdd") ?? "",
                    p?.ContactEmail ?? "", p?.ContactPhone ?? "", p?.OfficeAddress ?? "",
                    p?.AssetLast1Year?.ToString("F0") ?? "", p?.OperatingProfitLast1Year?.ToString("F0") ?? "",
                    p?.SourceOfFund ?? "", p?.InvestmentObjective ?? "",
                    isAmend ? "" : (defBank?.BicCode ?? ""),
                    isAmend ? "" : (defBank?.AccountNumber ?? ""),
                    isAmend ? "" : "N"));
            }
        }

        var fileName = $"SINVEST_{investorType}_{typeNorm}_{dateFrom:yyyyMMdd}_{dateTo:yyyyMMdd}.txt";
        return new MiTextExportFileDto(fileName, "text/plain", sb.ToString(), clients.Count);
    }

    /// <summary>
    /// Bulk Upload SID / IFUA return file from S-INVEST (.txt pipe or comma separated, Freedcamp #63459719).
    /// Supports both simplified format (ClientCode|SID|IFUA|OpeningDate) and full S-INVEST column indices (Col 3=SID, Col 4=IFUA, Col 6=ClientCode, Col 54/72=OpeningDate).
    /// </summary>
    public async Task<BulkSidIfuaImportResultDto> ImportSidIfuaTextAsync(BulkSidIfuaImportRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.RawText))
            throw new ValidationException("Upload content cannot be empty.");

        var lines = req.RawText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
        var clients = await dbContext.MiFundClients.Where(x => x.InvestorType == req.InvestorType).ToListAsync(ct);
        var byCode = clients.ToDictionary(c => c.ClientCode, StringComparer.OrdinalIgnoreCase);

        int updated = 0, skipped = 0;
        var messages = new List<string>();
        int openColIdx = req.InvestorType == MiInvestorType.Individual ? 53 : 71; // 0-based col 54 / 72

        foreach (var rawLine in lines)
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith("CLIENT_CODE", StringComparison.OrdinalIgnoreCase) || line.StartsWith("TYPE|", StringComparison.OrdinalIgnoreCase))
                continue;

            var sep = line.Contains('|') ? '|' : (line.Contains('\t') ? '\t' : ',');
            var cols = line.Split(sep).Select(c => c.Trim()).ToArray();

            string clientCode, sid, ifua, openDateRaw = "";
            if (cols.Length >= 6 && !byCode.ContainsKey(cols[0]) && byCode.ContainsKey(cols[5]))
            {
                // Full S-INVEST PTP return layout (Col 3=SID, Col 4=IFUA, Col 6=ClientCode, Col 54/72=OpeningDate)
                sid = cols[2];
                ifua = cols[3];
                clientCode = cols[5];
                if (cols.Length > openColIdx) openDateRaw = cols[openColIdx];
            }
            else if (cols.Length >= 3)
            {
                // Compact layout: ClientCode|SID|IFUA[|OpeningDate]
                clientCode = cols[0];
                sid = cols[1];
                ifua = cols[2];
                if (cols.Length >= 4) openDateRaw = cols[3];
            }
            else
            {
                skipped++;
                messages.Add($"Skipped invalid row: '{line}'");
                continue;
            }

            if (!byCode.TryGetValue(clientCode, out var client))
            {
                skipped++;
                messages.Add($"Client Code '{clientCode}' not found for {req.InvestorType}.");
                continue;
            }

            if (!string.IsNullOrWhiteSpace(sid)) client.SidNumber = sid.ToUpperInvariant();
            if (!string.IsNullOrWhiteSpace(ifua))
            {
                client.IfuaNumber = ifua.ToUpperInvariant();
                client.IfuaStatus = MiIfuaStatus.Active;
            }
            if (DateOnly.TryParse(openDateRaw, out var parsedOpen) ||
                DateOnly.TryParseExact(openDateRaw, "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out parsedOpen))
            {
                client.OpeningDateSinvest = parsedOpen;
            }
            client.LastAmendmentAt = DateTime.UtcNow;
            updated++;

            await AppendAmendmentSnapshotAsync(client.Id, "BULK_SID_IFUA_IMPORT",
                new { client.SidNumber, client.IfuaNumber, client.OpeningDateSinvest },
                "Updated via S-INVEST SID/IFUA return file upload", ct);
        }

        await dbContext.SaveChangesAsync(ct);
        return new BulkSidIfuaImportResultDto(updated, skipped, messages);
    }

    /// <summary>
    /// Batch Generate Weighted KYC Risk Profile from FCP positions & MasterValue Scores (Freedcamp #66053137 / #66056220).
    /// </summary>
    public async Task<IReadOnlyList<BatchRiskProfileRowDto>> BatchGenerateRiskProfileFromFcpAsync(BatchRiskProfileRequest req, CancellationToken ct)
    {
        var posQuery = dbContext.MiUnitClientPositions.AsNoTracking()
            .Include(p => p.Fund)
            .Include(p => p.FundClient).ThenInclude(c => c.IndividualProfile)
            .Include(p => p.FundClient).ThenInclude(c => c.InstitutionProfile)
            .Where(p => p.PositionDate == req.PositionDate && p.ClosingUnits > 0 &&
                        p.FundClient.ApprovalStatus == ApprovalStatus.Approved &&
                        p.FundClient.InvestorType == req.InvestorType &&
                        p.FundClient.SidNumber != null && p.FundClient.SidNumber != "" &&
                        p.FundClient.IfuaNumber != null && p.FundClient.IfuaNumber != "");

        if (req.ClientIds is { Count: > 0 })
            posQuery = posQuery.Where(p => req.ClientIds.Contains(p.FundClientId));

        var positions = await posQuery.ToListAsync(ct);
        if (positions.Count == 0)
            throw new ValidationException("Create Report Failed Or No Data (no approved SID/IFUA investors with positive FCP units on selected date).");

        var masterValues = await dbContext.MiMasterValues.AsNoTracking().Where(m => m.IsActive).ToListAsync(ct);
        decimal LookupScore(string typeCode, string? code, decimal fallback)
        {
            if (string.IsNullOrWhiteSpace(code)) return fallback;
            var mv = masterValues.FirstOrDefault(m => m.TypeCode.Equals(typeCode, StringComparison.OrdinalIgnoreCase) &&
                                                      (m.Code.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase) ||
                                                       m.DescOne.Equals(code.Trim(), StringComparison.OrdinalIgnoreCase)));
            return mv?.Score ?? fallback;
        }

        var results = new List<BatchRiskProfileRowDto>();
        foreach (var grp in positions.GroupBy(p => p.FundClientId))
        {
            var client = grp.First().FundClient;
            var fundTypeScore = grp.Max(p => p.Fund.FundType switch
            {
                MiFundType.MoneyMarket => 1.0m,
                MiFundType.FixedIncome or MiFundType.Protected => 2.5m,
                MiFundType.Balanced => 3.5m,
                _ => 4.5m
            });
            var channelScore = client.SalesChannel == MiSalesChannel.APERD ? 2.5m : 1.5m;

            decimal f1, f2, f3, f4;
            decimal? f5 = null;
            string? detailLabel;

            if (req.InvestorType == MiInvestorType.Individual)
            {
                f1 = LookupScore("OCCUPATION", client.IndividualProfile?.Occupation, client.IndividualProfile?.IsPep == true ? 5.0m : 2.0m);
                f2 = fundTypeScore;
                f3 = LookupScore("COUNTRY", client.IndividualProfile?.DomicileCountry ?? client.IndividualProfile?.IdentityCountry, 1.5m);
                f4 = channelScore;
                detailLabel = client.IndividualProfile?.Occupation;
            }
            else
            {
                f1 = LookupScore("CHARACTERISTIC", client.InstitutionProfile?.Characteristic, 2.0m);
                f2 = LookupScore("LINE_OF_BUSINESS", client.InstitutionProfile?.LineOfBusiness, 2.0m);
                f3 = fundTypeScore;
                f4 = LookupScore("COUNTRY", client.InstitutionProfile?.DomicileCountry, 1.5m);
                f5 = channelScore;
                detailLabel = client.InstitutionProfile?.CompanyType;
            }

            var updated = await GenerateWeightedRiskProfileAsync(client.Id, new GenerateWeightedRiskProfileRequest(
                f1, f2, f3, f4, f5, $"Batch FCP Risk Profile as of {req.PositionDate:yyyy-MM-dd}"), ct);

            results.Add(new BatchRiskProfileRowDto(
                req.PositionDate, client.Id, client.ClientCode, client.SidNumber, client.IfuaNumber, client.DisplayName,
                detailLabel, updated.WeightedRiskScore ?? 0m, updated.EffectiveRiskAppetiteCode ?? "N/A",
                updated.RiskAssessments.FirstOrDefault(r => r.IsActive)?.ComputedRiskTierName ?? ""));
        }

        return results;
    }

    private async Task AppendAmendmentSnapshotAsync(Guid clientId, string changeType, object payload, string? remarks, CancellationToken ct)
    {
        var maxVersion = await dbContext.MiClientAmendmentSnapshots
            .Where(x => x.FundClientId == clientId)
            .Select(x => (int?)x.VersionNumber)
            .MaxAsync(ct) ?? 0;

        dbContext.MiClientAmendmentSnapshots.Add(new MiClientAmendmentSnapshot
        {
            Id = Guid.NewGuid(),
            FundClientId = clientId,
            VersionNumber = maxVersion + 1,
            ChangeType = changeType,
            SnapshotJson = JsonSerializer.Serialize(payload),
            Remarks = remarks,
            RecordedBy = currentUser.Username ?? "SYSTEM",
            RecordedAt = DateTime.UtcNow
        });
        await dbContext.SaveChangesAsync(ct);
    }
}
