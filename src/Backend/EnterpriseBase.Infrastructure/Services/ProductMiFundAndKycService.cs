using System.Text.Json;
using EnterpriseBase.Application.Common.Interfaces;
using EnterpriseBase.Application.Features.ProductMi;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Services;

public sealed class ProductMiFundAndKycService(
    AppDbContext dbContext,
    ProductMiReferenceService refService,
    DocumentSequenceService sequenceService,
    ICurrentUserService currentUser)
{
    public const string MenuFunds = "MI_FUNDS";
    public const string MenuClients = "MI_CLIENTS";
    public const string MenuCompliance = "MI_COMPLIANCE";

    // =========================================================================
    // 1. Funds, Cash Accounts, Multi-Share Class & Agents
    // =========================================================================
    public async Task<IReadOnlyList<MiFundDto>> GetFundsAsync(ApprovalStatus? status, bool? includeDormant, string? search, CancellationToken ct)
    {
        var q = dbContext.MiFunds.AsNoTracking().Include(x => x.Currency).Include(x => x.CustodianBank).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (includeDormant == false) q = q.Where(x => !x.IsDormant);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x => x.FundCode.ToLower().Contains(s) || x.FundName.ToLower().Contains(s));
        }

        return (await q.OrderBy(x => x.FundCode).ToListAsync(ct))
            .Select(x => new MiFundDto(
                x.Id, x.FundCode, x.FundName, x.FundType,
                x.CurrencyId, x.Currency.Code, x.CustodianBankId, x.CustodianBank?.Name,
                x.SafekeepingAccountNo, x.SinvestCode, x.LaunchDate,
                x.IsDormant, x.IsMultishareParent, x.IsSyariah,
                x.ManagementFeePct, x.CustodyFeePct, x.MaxSubscriptionFeePct, x.MaxRedemptionFeePct, x.MaxSwitchingFeePct,
                x.NavDecimalPrecision, x.Description, ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiFundDto> SaveFundAsync(Guid? id, SaveMiFundRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.FundCode) || string.IsNullOrWhiteSpace(req.FundName))
            throw new ValidationException("Fund Code and Fund Name are required.");

        var code = req.FundCode.Trim().ToUpperInvariant();
        if (await dbContext.MiFunds.AnyAsync(x => x.FundCode == code && x.Id != id, ct))
            throw new ConflictException($"Fund Code '{code}' already exists.");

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
        e.CurrencyId = req.CurrencyId;
        e.CustodianBankId = req.CustodianBankId;
        e.SafekeepingAccountNo = req.SafekeepingAccountNo?.Trim();
        e.SinvestCode = req.SinvestCode?.Trim().ToUpperInvariant();
        e.LaunchDate = req.LaunchDate;
        e.IsDormant = req.IsDormant;
        e.IsMultishareParent = req.IsMultishareParent;
        e.IsSyariah = req.IsSyariah;
        e.ManagementFeePct = req.ManagementFeePct;
        e.CustodyFeePct = req.CustodyFeePct;
        e.MaxSubscriptionFeePct = req.MaxSubscriptionFeePct;
        e.MaxRedemptionFeePct = req.MaxRedemptionFeePct;
        e.MaxSwitchingFeePct = req.MaxSwitchingFeePct;
        e.NavDecimalPrecision = Math.Clamp(req.NavDecimalPrecision, 2, 10);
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
            .Include(x => x.Fund).Include(x => x.Bank).Include(x => x.BankBranch).Include(x => x.Currency).AsQueryable();
        if (fundId.HasValue) q = q.Where(x => x.FundId == fundId.Value);
        return (await q.OrderBy(x => x.Fund.FundCode).ThenBy(x => x.AccountNumber).ToListAsync(ct))
            .Select(x => new MiFundCashAccountDto(
                x.Id, x.FundId, x.Fund.FundCode, x.BankId, x.Bank.Name, x.BankBranchId, x.BankBranch?.Name,
                x.CurrencyId, x.Currency.Code, x.AccountNumber, x.AccountName, x.Purpose, x.IsPublic, x.IsDefaultInvestment,
                ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiFundCashAccountDto> SaveFundCashAccountAsync(Guid? id, SaveMiFundCashAccountRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.AccountNumber) || string.IsNullOrWhiteSpace(req.AccountName))
            throw new ValidationException("Account Number and Account Name are required.");
        var e = id.HasValue
            ? await dbContext.MiFundCashAccounts.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Fund cash account not found.")
            : new MiFundCashAccount { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_FUNDCASH", "FCR", ct: ct) };
        if (!id.HasValue) dbContext.MiFundCashAccounts.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");

        e.FundId = req.FundId;
        e.BankId = req.BankId;
        e.BankBranchId = req.BankBranchId;
        e.CurrencyId = req.CurrencyId;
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
        var q = dbContext.MiAgents.AsNoTracking().Include(x => x.Bank).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        return (await q.OrderBy(x => x.AgentCode).ToListAsync(ct))
            .Select(x => new MiAgentDto(x.Id, x.AgentCode, x.Name, x.AgentType, x.Email, x.Phone, x.Fax, x.Address, x.Npwp, x.BankId, x.Bank?.Name, x.BankAccountNo, x.IsActive, ProductMiReferenceService.MapMeta(x)))
            .ToList();
    }

    public async Task<MiAgentDto> SaveAgentAsync(Guid? id, SaveMiAgentRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.AgentCode) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Agent Code and Name are required.");
        var e = id.HasValue
            ? await dbContext.MiAgents.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Agent not found.")
            : new MiAgent { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_AGENT", "AGN", ct: ct) };
        if (!id.HasValue) dbContext.MiAgents.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");

        e.AgentCode = req.AgentCode.Trim().ToUpperInvariant();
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
        CancellationToken ct)
    {
        var q = dbContext.MiFundClients.AsNoTracking().Include(x => x.Agent).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (investorType.HasValue) q = q.Where(x => x.InvestorType == investorType.Value);
        if (salesChannel.HasValue) q = q.Where(x => x.SalesChannel == salesChannel.Value);
        if (ifuaStatus.HasValue) q = q.Where(x => x.IfuaStatus == ifuaStatus.Value);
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
                x.IsActive, x.IsSuspended, x.OnlineFlag, x.EffectiveRiskAppetiteCode,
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
            .Include(x => x.RiskAssessments).ThenInclude(r => r.ComputedRiskTier)
            .Include(x => x.AmendmentSnapshots)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Fund client not found.");

        return new MiFundClientDetailDto(
            c.Id, c.ClientCode, c.CifNumber, c.InvestorType, c.SalesChannel,
            c.AgentId, c.Agent?.Name, c.DisplayName, c.SidNumber, c.IfuaNumber, c.IfuaStatus,
            c.IsActive, c.IsSuspended, c.SuspensionReason, c.OnlineFlag, c.AssetOwner,
            c.IsSellingAgent, c.SellingAgentCode, c.KycStatementType, c.Description,
            c.LastAmendmentAt, c.ActiveRiskAssessmentId, c.EffectiveRiskTierId, c.EffectiveRiskAppetiteCode,
            c.IsWatchlistFlagged, c.WatchlistMatchSummary,
            c.IndividualProfile is null ? null : new MiClientIndividualProfileDto(
                c.IndividualProfile.FullName, c.IndividualProfile.NikNumber, c.IndividualProfile.PassportNumber,
                c.IndividualProfile.NpwpNumber, c.IndividualProfile.BirthPlace, c.IndividualProfile.BirthDate,
                c.IndividualProfile.Gender, c.IndividualProfile.Nationality, c.IndividualProfile.IdentityCity,
                c.IndividualProfile.IdentityAddress, c.IndividualProfile.CorrespondenceAddress,
                c.IndividualProfile.Email, c.IndividualProfile.PhoneNumber, c.IndividualProfile.Occupation,
                c.IndividualProfile.EmployerName, c.IndividualProfile.IncomeBracket, c.IndividualProfile.SourceOfFund,
                c.IndividualProfile.IsPep, c.IndividualProfile.FamilyRelationshipSummary),
            c.InstitutionProfile is null ? null : new MiClientInstitutionProfileDto(
                c.InstitutionProfile.CompanyName, c.InstitutionProfile.DeedNumber, c.InstitutionProfile.DeedDate,
                c.InstitutionProfile.NpwpNumber, c.InstitutionProfile.NibNumber, c.InstitutionProfile.DomicileCountry,
                c.InstitutionProfile.LegalForm, c.InstitutionProfile.IndustrySector, c.InstitutionProfile.AssetSizeBracket,
                c.InstitutionProfile.IncomeBracket, c.InstitutionProfile.AnnualRevenue, c.InstitutionProfile.OfficeAddress,
                c.InstitutionProfile.ContactPersonName, c.InstitutionProfile.ContactEmail, c.InstitutionProfile.ContactPhone,
                c.InstitutionProfile.AuthorizedSignatoryName),
            c.BankAccounts.Select(b => new MiClientBankAccountDto(
                b.Id, b.BankId, b.Bank.Name, b.BankBranchId, b.BankBranch?.Name, b.CurrencyId, b.Currency.Code,
                b.AccountNumber, b.AccountHolderName, b.IsDefaultRedemption)).ToList(),
            c.BeneficialOwners.Select(bo => new MiClientBeneficialOwnerDto(
                bo.Id, bo.FullName, bo.Relationship, bo.IdentityType, bo.IdentityNumber, bo.Nationality, bo.OwnershipPct, bo.IsPep)).ToList(),
            c.RiskAssessments.OrderByDescending(r => r.AssessmentDate).Select(r => new MiClientRiskAssessmentDto(
                r.Id, r.AssessmentDate, r.TotalScore, r.ComputedRiskTierId, r.ComputedRiskTierCode, r.ComputedRiskTier.Name,
                r.PortfolioOverrideTierCode, r.AnswersJson, r.IsActive, r.Notes)).ToList(),
            c.AmendmentSnapshots.OrderByDescending(a => a.VersionNumber).Select(a => new MiClientAmendmentSnapshotDto(
                a.Id, a.VersionNumber, a.ChangeType, a.SnapshotJson, a.Remarks, a.RecordedBy, a.RecordedAt)).ToList(),
            ProductMiReferenceService.MapMeta(c));
    }

    public async Task<MiFundClientDetailDto> SaveClientAsync(Guid? id, SaveMiFundClientRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.ClientCode) || string.IsNullOrWhiteSpace(req.DisplayName))
            throw new ValidationException("Client Code and Display Name are required.");

        var code = req.ClientCode.Trim().ToUpperInvariant();
        if (await dbContext.MiFundClients.AnyAsync(x => x.ClientCode == code && x.Id != id, ct))
            throw new ConflictException($"Client Code '{code}' already exists.");

        MiFundClient entity;
        bool isCreate = !id.HasValue;

        if (id.HasValue)
        {
            entity = await dbContext.MiFundClients
                .Include(x => x.IndividualProfile)
                .Include(x => x.InstitutionProfile)
                .Include(x => x.BankAccounts)
                .Include(x => x.BeneficialOwners)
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
            var p = entity.IndividualProfile ?? new MiFundClientIndividualProfile { Id = Guid.NewGuid(), FundClientId = entity.Id };
            if (entity.IndividualProfile is null) dbContext.MiFundClientIndividualProfiles.Add(p);
            p.FullName = string.IsNullOrWhiteSpace(req.IndividualProfile.FullName) ? entity.DisplayName : req.IndividualProfile.FullName.Trim();
            p.NikNumber = req.IndividualProfile.NikNumber?.Trim();
            p.PassportNumber = req.IndividualProfile.PassportNumber?.Trim();
            p.NpwpNumber = req.IndividualProfile.NpwpNumber?.Trim();
            p.BirthPlace = req.IndividualProfile.BirthPlace?.Trim();
            p.BirthDate = req.IndividualProfile.BirthDate;
            p.Gender = req.IndividualProfile.Gender?.Trim();
            p.Nationality = string.IsNullOrWhiteSpace(req.IndividualProfile.Nationality) ? "ID" : req.IndividualProfile.Nationality.Trim().ToUpperInvariant();
            p.IdentityCity = req.IndividualProfile.IdentityCity?.Trim();
            p.IdentityAddress = req.IndividualProfile.IdentityAddress?.Trim();
            p.CorrespondenceAddress = req.IndividualProfile.CorrespondenceAddress?.Trim();
            p.Email = req.IndividualProfile.Email?.Trim();
            p.PhoneNumber = req.IndividualProfile.PhoneNumber?.Trim();
            p.Occupation = req.IndividualProfile.Occupation?.Trim();
            p.EmployerName = req.IndividualProfile.EmployerName?.Trim();
            p.IncomeBracket = req.IndividualProfile.IncomeBracket?.Trim();
            p.SourceOfFund = req.IndividualProfile.SourceOfFund?.Trim();
            p.IsPep = req.IndividualProfile.IsPep;
            p.FamilyRelationshipSummary = req.IndividualProfile.FamilyRelationshipSummary?.Trim();
        }
        else if (req.InvestorType == MiInvestorType.Institution && req.InstitutionProfile is not null)
        {
            var p = entity.InstitutionProfile ?? new MiFundClientInstitutionProfile { Id = Guid.NewGuid(), FundClientId = entity.Id };
            if (entity.InstitutionProfile is null) dbContext.MiFundClientInstitutionProfiles.Add(p);
            p.CompanyName = string.IsNullOrWhiteSpace(req.InstitutionProfile.CompanyName) ? entity.DisplayName : req.InstitutionProfile.CompanyName.Trim();
            p.DeedNumber = req.InstitutionProfile.DeedNumber?.Trim();
            p.DeedDate = req.InstitutionProfile.DeedDate;
            p.NpwpNumber = req.InstitutionProfile.NpwpNumber?.Trim();
            p.NibNumber = req.InstitutionProfile.NibNumber?.Trim();
            p.DomicileCountry = string.IsNullOrWhiteSpace(req.InstitutionProfile.DomicileCountry) ? "ID" : req.InstitutionProfile.DomicileCountry.Trim().ToUpperInvariant();
            p.LegalForm = req.InstitutionProfile.LegalForm?.Trim();
            p.IndustrySector = req.InstitutionProfile.IndustrySector?.Trim();
            p.AssetSizeBracket = req.InstitutionProfile.AssetSizeBracket?.Trim();
            p.IncomeBracket = req.InstitutionProfile.IncomeBracket?.Trim();
            p.AnnualRevenue = req.InstitutionProfile.AnnualRevenue;
            p.OfficeAddress = req.InstitutionProfile.OfficeAddress?.Trim();
            p.ContactPersonName = req.InstitutionProfile.ContactPersonName?.Trim();
            p.ContactEmail = req.InstitutionProfile.ContactEmail?.Trim();
            p.ContactPhone = req.InstitutionProfile.ContactPhone?.Trim();
            p.AuthorizedSignatoryName = req.InstitutionProfile.AuthorizedSignatoryName?.Trim();
        }

        // Replace Bank Accounts & Beneficial Owners atomically inside the same unit of work
        if (!isCreate)
        {
            foreach (var oldBank in entity.BankAccounts.ToList()) dbContext.MiFundClientBankAccounts.Remove(oldBank);
            foreach (var oldBo in entity.BeneficialOwners.ToList()) dbContext.MiFundClientBeneficialOwners.Remove(oldBo);
        }

        foreach (var b in req.BankAccounts)
        {
            dbContext.MiFundClientBankAccounts.Add(new MiFundClientBankAccount
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                BankId = b.BankId,
                BankBranchId = b.BankBranchId,
                CurrencyId = b.CurrencyId,
                AccountNumber = b.AccountNumber.Trim(),
                AccountHolderName = b.AccountHolderName.Trim(),
                IsDefaultRedemption = b.IsDefaultRedemption
            });
        }

        foreach (var bo in req.BeneficialOwners)
        {
            dbContext.MiFundClientBeneficialOwners.Add(new MiFundClientBeneficialOwner
            {
                Id = Guid.NewGuid(),
                FundClientId = entity.Id,
                FullName = bo.FullName.Trim(),
                Relationship = bo.Relationship?.Trim(),
                IdentityType = bo.IdentityType?.Trim(),
                IdentityNumber = bo.IdentityNumber?.Trim(),
                Nationality = bo.Nationality?.Trim(),
                OwnershipPct = bo.OwnershipPct,
                IsPep = bo.IsPep
            });
        }

        // Automatic Watchlist Screening (Name + NIK/Passport + First Bank Account)
        var screenRes = await ScreenWatchlistAsync(new MiWatchlistScreenRequest(
            entity.DisplayName,
            req.IndividualProfile?.NikNumber ?? req.IndividualProfile?.PassportNumber,
            req.BankAccounts.FirstOrDefault()?.AccountNumber), ct);

        entity.IsWatchlistFlagged = screenRes.IsHit;
        entity.WatchlistMatchSummary = screenRes.IsHit
            ? string.Join("; ", screenRes.Matches.Select(m => $"[{m.WatchlistSource}:{m.ExternalCode}] {m.FullName} ({m.MatchedField})"))
            : null;

        await dbContext.SaveChangesAsync(ct);

        await AppendAmendmentSnapshotAsync(entity.Id, isCreate ? "CREATE" : "UPDATE", new
        {
            entity.ClientCode,
            entity.DisplayName,
            entity.InvestorType,
            entity.SalesChannel,
            entity.SidNumber,
            entity.IfuaNumber,
            entity.IsWatchlistFlagged,
            BankCount = req.BankAccounts.Count,
            BoCount = req.BeneficialOwners.Count
        }, isCreate ? "Initial investor KYC registration" : "Updated draft KYC profile", ct);

        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await refService.ApplyWorkflowActionAsync(entity, "SUBMIT", MenuClients, $"Client KYC {entity.ClientCode} - {entity.DisplayName}",
                $"{entity.InvestorType} | {entity.SalesChannel}" + (entity.IsWatchlistFlagged ? " | WATCHLIST HIT!" : ""), null, ct);

        return await GetClientDetailAsync(entity.Id, ct);
    }

    public async Task<MiFundClientDetailDto> WorkflowClientAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiFundClients.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Fund client not found.");
        await refService.ApplyWorkflowActionAsync(e, action, MenuClients, $"Client KYC {e.ClientCode} - {e.DisplayName}", $"{e.InvestorType} | {e.SalesChannel}", remarks, ct);
        return await GetClientDetailAsync(id, ct);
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
