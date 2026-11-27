using EnterpriseBase.Application.Features.ProductMi;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.ProductMi;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseBase.Infrastructure.Services;

public sealed class ProductMiReferenceService(
    AppDbContext dbContext,
    ApprovalWorkflowService workflowService,
    DocumentSequenceService sequenceService)
{
    public const string MenuMasterValue = "MI_MASTER_VALUE";
    public const string MenuReference = "MI_REFERENCE";
    public const string MenuInstruments = "MI_INSTRUMENTS";

    public static MiApprovableMeta MapMeta(ApprovableEntity<Guid> e) => new(
        e.DocumentNumber, e.ApprovalStatus, e.CurrentStepOrder, e.TotalSteps, e.ApprovalInstanceId,
        e.CreatedAt, e.CreatedBy, e.UpdatedAt, e.UpdatedBy,
        e.SubmittedAt, e.SubmittedBy, e.FinalizedAt, e.FinalizedBy, e.StatusRemarks, e.IsEditable);

    public async Task ApplyWorkflowActionAsync<TEntity>(
        TEntity entity,
        string action,
        string menuCode,
        string documentTitle,
        string? documentSummary,
        string? remarks,
        CancellationToken ct) where TEntity : ApprovableEntity<Guid>
    {
        var act = action.Trim().ToUpperInvariant();
        switch (act)
        {
            case "SUBMIT":
                await workflowService.SubmitAsync(entity, menuCode, documentTitle, documentSummary, remarks, ct);
                break;
            case "APPROVE":
            {
                if (!entity.ApprovalInstanceId.HasValue)
                    throw new ConflictException("Approval workflow instance is missing for this record.");
                var instance = await dbContext.ApprovalInstances
                    .Include(i => i.Steps)
                    .Include(i => i.ActionLogs)
                    .FirstOrDefaultAsync(i => i.Id == entity.ApprovalInstanceId.Value, ct)
                    ?? throw new NotFoundException("Approval instance not found.");
                await workflowService.ApproveAsync(instance, entity, remarks, ct);
                break;
            }
            case "REJECT":
            {
                if (!entity.ApprovalInstanceId.HasValue)
                    throw new ConflictException("Approval workflow instance is missing for this record.");
                var instance = await dbContext.ApprovalInstances
                    .Include(i => i.Steps)
                    .Include(i => i.ActionLogs)
                    .FirstOrDefaultAsync(i => i.Id == entity.ApprovalInstanceId.Value, ct)
                    ?? throw new NotFoundException("Approval instance not found.");
                await workflowService.RejectAsync(instance, entity, remarks ?? string.Empty, ct);
                break;
            }
            case "VOID":
                await workflowService.VoidAsync(entity, remarks ?? string.Empty, ct);
                break;
            default:
                throw new ValidationException("Action must be SUBMIT, APPROVE, REJECT, or VOID.");
        }

        await dbContext.SaveChangesAsync(ct);
    }

    // =========================================================================
    // 1. Currencies & FX Rates
    // =========================================================================
    public async Task<IReadOnlyList<MiCurrencyDto>> GetCurrenciesAsync(ApprovalStatus? status, string? search, CancellationToken ct)
    {
        var q = dbContext.MiCurrencies.AsNoTracking().AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x => x.Code.ToLower().Contains(s) || x.Name.ToLower().Contains(s));
        }
        return (await q.OrderBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiCurrencyDto(x.Id, x.Code, x.Name, x.Symbol, x.DecimalPrecision, x.IsBaseCurrency, MapMeta(x)))
            .ToList();
    }

    public async Task<MiCurrencyDto> SaveCurrencyAsync(Guid? id, SaveMiCurrencyRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Currency Code and Name are required.");

        var code = req.Code.Trim().ToUpperInvariant();
        if (await dbContext.MiCurrencies.AnyAsync(x => x.Code == code && x.Id != id, ct))
            throw new ConflictException($"Currency code '{code}' already exists.");

        MiCurrency entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiCurrencies.FirstOrDefaultAsync(x => x.Id == id.Value, ct)
                ?? throw new NotFoundException("Currency not found.");
            if (!entity.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        }
        else
        {
            entity = new MiCurrency
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_CURRENCY", "CUR", ct: ct)
            };
            dbContext.MiCurrencies.Add(entity);
        }

        entity.Code = code;
        entity.Name = req.Name.Trim();
        entity.Symbol = req.Symbol?.Trim();
        entity.DecimalPrecision = Math.Clamp(req.DecimalPrecision, 0, 8);
        entity.IsBaseCurrency = req.IsBaseCurrency;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(entity, "SUBMIT", MenuReference, $"Currency {entity.Code}", entity.Name, null, ct);

        return new MiCurrencyDto(entity.Id, entity.Code, entity.Name, entity.Symbol, entity.DecimalPrecision, entity.IsBaseCurrency, MapMeta(entity));
    }

    public async Task<MiCurrencyDto> WorkflowCurrencyAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiCurrencies.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Currency not found.");
        await ApplyWorkflowActionAsync(e, action, MenuReference, $"Currency {e.Code}", e.Name, remarks, ct);
        return new MiCurrencyDto(e.Id, e.Code, e.Name, e.Symbol, e.DecimalPrecision, e.IsBaseCurrency, MapMeta(e));
    }

    public async Task<IReadOnlyList<MiCurrencyRateDto>> GetCurrencyRatesAsync(ApprovalStatus? status, DateOnly? date, CancellationToken ct)
    {
        var q = dbContext.MiCurrencyRates.AsNoTracking().Include(x => x.FromCurrency).Include(x => x.ToCurrency).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (date.HasValue) q = q.Where(x => x.RateDate == date.Value);
        return (await q.OrderByDescending(x => x.RateDate).ThenBy(x => x.FromCurrency.Code).ToListAsync(ct))
            .Select(x => new MiCurrencyRateDto(x.Id, x.RateDate, x.FromCurrencyId, x.FromCurrency.Code, x.ToCurrencyId, x.ToCurrency.Code, x.RateType, x.Rate, x.SourceTemplate, MapMeta(x)))
            .ToList();
    }

    public async Task<MiCurrencyRateDto> SaveCurrencyRateAsync(Guid? id, SaveMiCurrencyRateRequest req, CancellationToken ct)
    {
        if (req.FromCurrencyId == req.ToCurrencyId) throw new ValidationException("From Currency and To Currency must be different.");
        if (req.Rate <= 0) throw new ValidationException("Exchange rate must be greater than zero.");

        MiCurrencyRate entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiCurrencyRates.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Currency rate not found.");
            if (!entity.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        }
        else
        {
            entity = new MiCurrencyRate { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_FXRATE", "FXR", ct: ct) };
            dbContext.MiCurrencyRates.Add(entity);
        }

        entity.RateDate = req.RateDate;
        entity.FromCurrencyId = req.FromCurrencyId;
        entity.ToCurrencyId = req.ToCurrencyId;
        entity.RateType = req.RateType;
        entity.Rate = req.Rate;
        entity.SourceTemplate = req.SourceTemplate?.Trim();

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(entity, "SUBMIT", MenuReference, $"FX Rate {entity.RateDate:yyyy-MM-dd}", $"Rate: {entity.Rate}", null, ct);

        return (await GetCurrencyRatesAsync(null, null, ct)).First(x => x.Id == entity.Id);
    }

    public async Task<MiCurrencyRateDto> WorkflowCurrencyRateAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiCurrencyRates.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Currency rate not found.");
        await ApplyWorkflowActionAsync(e, action, MenuReference, $"FX Rate {e.RateDate:yyyy-MM-dd}", $"Rate: {e.Rate}", remarks, ct);
        return (await GetCurrencyRatesAsync(null, null, ct)).First(x => x.Id == e.Id);
    }

    // =========================================================================
    // 2. Market Holidays, Companies & Departments
    // =========================================================================
    public async Task<IReadOnlyList<MiMarketHolidayDto>> GetMarketHolidaysAsync(ApprovalStatus? status, CancellationToken ct)
    {
        var q = dbContext.MiMarketHolidays.AsNoTracking().AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        return (await q.OrderByDescending(x => x.HolidayDate).ToListAsync(ct))
            .Select(x => new MiMarketHolidayDto(x.Id, x.HolidayDate, x.MarketCode, x.Description, x.IsSettlementHoliday, x.IsTradingHoliday, MapMeta(x)))
            .ToList();
    }

    public async Task<MiMarketHolidayDto> SaveMarketHolidayAsync(Guid? id, SaveMiMarketHolidayRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.MarketCode) || string.IsNullOrWhiteSpace(req.Description))
            throw new ValidationException("Market Code and Description are required.");

        MiMarketHoliday entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiMarketHolidays.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Holiday not found.");
            if (!entity.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        }
        else
        {
            entity = new MiMarketHoliday { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_HOLIDAY", "HOL", ct: ct) };
            dbContext.MiMarketHolidays.Add(entity);
        }

        entity.HolidayDate = req.HolidayDate;
        entity.MarketCode = req.MarketCode.Trim().ToUpperInvariant();
        entity.Description = req.Description.Trim();
        entity.IsSettlementHoliday = req.IsSettlementHoliday;
        entity.IsTradingHoliday = req.IsTradingHoliday;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(entity, "SUBMIT", MenuReference, $"Holiday {entity.HolidayDate:yyyy-MM-dd}", entity.Description, null, ct);

        return new MiMarketHolidayDto(entity.Id, entity.HolidayDate, entity.MarketCode, entity.Description, entity.IsSettlementHoliday, entity.IsTradingHoliday, MapMeta(entity));
    }

    public async Task<MiMarketHolidayDto> WorkflowMarketHolidayAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiMarketHolidays.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Holiday not found.");
        await ApplyWorkflowActionAsync(e, action, MenuReference, $"Holiday {e.HolidayDate:yyyy-MM-dd}", e.Description, remarks, ct);
        return new MiMarketHolidayDto(e.Id, e.HolidayDate, e.MarketCode, e.Description, e.IsSettlementHoliday, e.IsTradingHoliday, MapMeta(e));
    }

    public async Task<IReadOnlyList<MiCompanyDto>> GetCompaniesAsync(CancellationToken ct) =>
        await dbContext.MiCompanies.AsNoTracking().OrderBy(x => x.Code)
            .Select(x => new MiCompanyDto(x.Id, x.Code, x.Name, x.Npwp, x.Email, x.Phone, x.Fax, x.Address))
            .ToListAsync(ct);

    public async Task<MiCompanyDto> SaveCompanyAsync(Guid? id, SaveMiCompanyRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Company Code and Name are required.");
        MiCompany entity = id.HasValue
            ? await dbContext.MiCompanies.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Company not found.")
            : new MiCompany { Id = Guid.NewGuid() };
        if (!id.HasValue) dbContext.MiCompanies.Add(entity);
        entity.Code = req.Code.Trim().ToUpperInvariant();
        entity.Name = req.Name.Trim();
        entity.Npwp = req.Npwp?.Trim();
        entity.Email = req.Email?.Trim();
        entity.Phone = req.Phone?.Trim();
        entity.Fax = req.Fax?.Trim();
        entity.Address = req.Address?.Trim();
        await dbContext.SaveChangesAsync(ct);
        return new MiCompanyDto(entity.Id, entity.Code, entity.Name, entity.Npwp, entity.Email, entity.Phone, entity.Fax, entity.Address);
    }

    public async Task<IReadOnlyList<MiDepartmentDto>> GetDepartmentsAsync(CancellationToken ct) =>
        await dbContext.MiDepartments.AsNoTracking().Include(x => x.Company).OrderBy(x => x.Code)
            .Select(x => new MiDepartmentDto(x.Id, x.CompanyId, x.Company != null ? x.Company.Name : null, x.Code, x.Name, x.Description))
            .ToListAsync(ct);

    public async Task<MiDepartmentDto> SaveDepartmentAsync(Guid? id, SaveMiDepartmentRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Department Code and Name are required.");
        MiDepartment entity = id.HasValue
            ? await dbContext.MiDepartments.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Department not found.")
            : new MiDepartment { Id = Guid.NewGuid() };
        if (!id.HasValue) dbContext.MiDepartments.Add(entity);
        entity.CompanyId = req.CompanyId;
        entity.Code = req.Code.Trim().ToUpperInvariant();
        entity.Name = req.Name.Trim();
        entity.Description = req.Description?.Trim();
        await dbContext.SaveChangesAsync(ct);
        var companyName = entity.CompanyId.HasValue ? (await dbContext.MiCompanies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == entity.CompanyId.Value, ct))?.Name : null;
        return new MiDepartmentDto(entity.Id, entity.CompanyId, companyName, entity.Code, entity.Name, entity.Description);
    }

    // =========================================================================
    // 0. Master Value Dynamic Lookup Catalog (Freedcamp #65520382)
    // =========================================================================
    public async Task<IReadOnlyList<MiMasterValueDto>> GetMasterValuesAsync(
        string? typeCode, ApprovalStatus? status, string? search, bool? onlyActive, CancellationToken ct)
    {
        var q = dbContext.MiMasterValues.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(typeCode))
        {
            var t = typeCode.Trim().ToUpperInvariant();
            q = q.Where(x => x.TypeCode == t);
        }
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (onlyActive == true) q = q.Where(x => x.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x =>
                x.TypeCode.ToLower().Contains(s) ||
                x.Code.ToLower().Contains(s) ||
                x.DescOne.ToLower().Contains(s) ||
                (x.DescTwo != null && x.DescTwo.ToLower().Contains(s)));
        }

        return (await q.OrderBy(x => x.TypeCode).ThenBy(x => x.Priority).ThenBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiMasterValueDto(
                x.Id, x.TypeCode, x.Code, x.DescOne, x.DescTwo, x.Priority, x.Score, x.IsHighRisk, x.IsActive, MapMeta(x)))
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetMasterValueTypesAsync(CancellationToken ct) =>
        await dbContext.MiMasterValues.AsNoTracking()
            .Select(x => x.TypeCode)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(ct);

    public async Task<MiMasterValueDto> SaveMasterValueAsync(Guid? id, SaveMiMasterValueRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.TypeCode)) throw new ValidationException("Master Value Type is required.");
        if (string.IsNullOrWhiteSpace(req.Code)) throw new ValidationException("Master Value Code is required.");
        if (string.IsNullOrWhiteSpace(req.DescOne)) throw new ValidationException("Master Value DescOne is required.");
        if (req.Priority < 0) throw new ValidationException("Priority cannot be negative.");
        if (req.Score.HasValue && req.Score.Value < 0) throw new ValidationException("Score cannot be negative.");

        var typeCode = req.TypeCode.Trim().ToUpperInvariant();
        var code = req.Code.Trim().ToUpperInvariant();
        if (await dbContext.MiMasterValues.AnyAsync(x => x.TypeCode == typeCode && x.Code == code && x.Id != id, ct))
            throw new ConflictException($"Master Value '{typeCode} / {code}' already exists.");

        MiMasterValue entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiMasterValues.FirstOrDefaultAsync(x => x.Id == id.Value, ct)
                ?? throw new NotFoundException("Master value not found.");
            if (!entity.IsEditable) throw new ConflictException("Only Draft master values can be edited.");
        }
        else
        {
            entity = new MiMasterValue
            {
                Id = Guid.NewGuid(),
                DocumentNumber = await sequenceService.NextAsync("MI_MASTERVAL", "MVL", ct: ct)
            };
            dbContext.MiMasterValues.Add(entity);
        }

        entity.TypeCode = typeCode;
        entity.Code = code;
        entity.DescOne = req.DescOne.Trim();
        entity.DescTwo = req.DescTwo?.Trim();
        entity.Priority = req.Priority;
        entity.Score = req.Score;
        entity.IsHighRisk = req.IsHighRisk;
        entity.IsActive = req.IsActive;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(entity, "SUBMIT", MenuMasterValue, $"Master Value {entity.TypeCode}:{entity.Code}", entity.DescOne, null, ct);

        return new MiMasterValueDto(
            entity.Id, entity.TypeCode, entity.Code, entity.DescOne, entity.DescTwo,
            entity.Priority, entity.Score, entity.IsHighRisk, entity.IsActive, MapMeta(entity));
    }

    public async Task<MiMasterValueDto> WorkflowMasterValueAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiMasterValues.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new NotFoundException("Master value not found.");
        await ApplyWorkflowActionAsync(e, action, MenuMasterValue, $"Master Value {e.TypeCode}:{e.Code}", e.DescOne, remarks, ct);
        return new MiMasterValueDto(
            e.Id, e.TypeCode, e.Code, e.DescOne, e.DescTwo,
            e.Priority, e.Score, e.IsHighRisk, e.IsActive, MapMeta(e));
    }

    // =========================================================================
    // 3. Banks, Branches, Counterparts & Commissions
    // =========================================================================
    public async Task<IReadOnlyList<MiBankDto>> GetBanksAsync(ApprovalStatus? status, string? search, CancellationToken ct)
    {
        var q = dbContext.MiBanks.AsNoTracking().AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x => x.Code.ToLower().Contains(s) || x.Name.ToLower().Contains(s) || (x.SapCustId != null && x.SapCustId.ToLower().Contains(s)));
        }
        return (await q.OrderBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiBankDto(
                x.Id, x.Code, x.Name, x.SwiftCode, x.BiCode, x.CountryCode, x.SapCustId,
                x.InterestDaysBasis, x.InterestPaymentType, x.SpecificPaymentDay, x.IsCustodian, x.IsTimeDepositEligible, MapMeta(x)))
            .ToList();
    }

    public async Task<MiBankDto> SaveBankAsync(Guid? id, SaveMiBankRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Bank Code and Name are required.");
        if (req.InterestPaymentType == MiInterestPaymentType.SpecificDate && (!req.SpecificPaymentDay.HasValue || req.SpecificPaymentDay is < 1 or > 31))
            throw new ValidationException("Specific Payment Day (1-31) is required when Interest Payment Type is SpecificDate.");

        var code = req.Code.Trim().ToUpperInvariant();
        if (await dbContext.MiBanks.AnyAsync(x => x.Code == code && x.Id != id, ct))
            throw new ConflictException($"Bank Code '{code}' already exists.");

        MiBank entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiBanks.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Bank not found.");
            if (!entity.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        }
        else
        {
            entity = new MiBank { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_BANK", "BNK", ct: ct) };
            dbContext.MiBanks.Add(entity);
        }

        entity.Code = code;
        entity.Name = req.Name.Trim();
        entity.SwiftCode = req.SwiftCode?.Trim().ToUpperInvariant();
        entity.BiCode = req.BiCode?.Trim();
        entity.CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant();
        entity.SapCustId = req.SapCustId?.Trim();
        entity.InterestDaysBasis = req.InterestDaysBasis;
        entity.InterestPaymentType = req.InterestPaymentType;
        entity.SpecificPaymentDay = req.InterestPaymentType == MiInterestPaymentType.SpecificDate ? req.SpecificPaymentDay : null;
        entity.IsCustodian = req.IsCustodian;
        entity.IsTimeDepositEligible = req.IsTimeDepositEligible;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(entity, "SUBMIT", MenuReference, $"Bank {entity.Code}", entity.Name, null, ct);

        return new MiBankDto(
            entity.Id, entity.Code, entity.Name, entity.SwiftCode, entity.BiCode, entity.CountryCode, entity.SapCustId,
            entity.InterestDaysBasis, entity.InterestPaymentType, entity.SpecificPaymentDay, entity.IsCustodian, entity.IsTimeDepositEligible, MapMeta(entity));
    }

    public async Task<MiBankDto> WorkflowBankAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiBanks.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Bank not found.");
        await ApplyWorkflowActionAsync(e, action, MenuReference, $"Bank {e.Code}", e.Name, remarks, ct);
        return new MiBankDto(
            e.Id, e.Code, e.Name, e.SwiftCode, e.BiCode, e.CountryCode, e.SapCustId,
            e.InterestDaysBasis, e.InterestPaymentType, e.SpecificPaymentDay, e.IsCustodian, e.IsTimeDepositEligible, MapMeta(e));
    }

    public async Task<IReadOnlyList<MiBankBranchDto>> GetBankBranchesAsync(Guid? bankId, ApprovalStatus? status, CancellationToken ct)
    {
        var q = dbContext.MiBankBranches.AsNoTracking().Include(x => x.Bank).AsQueryable();
        if (bankId.HasValue) q = q.Where(x => x.BankId == bankId.Value);
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        return (await q.OrderBy(x => x.Bank.Code).ThenBy(x => x.BranchCode).ToListAsync(ct))
            .Select(x => new MiBankBranchDto(
                x.Id, x.BankId, x.Bank.Code, x.Bank.Name, x.Bank.IsCustodian,
                x.BranchCode, x.Name, x.City, x.Address, x.IsDefaultBankBranch, MapMeta(x)))
            .ToList();
    }

    public async Task<MiBankBranchDto> SaveBankBranchAsync(Guid? id, SaveMiBankBranchRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.BranchCode) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Branch Code and Name are required.");
        var bank = await dbContext.MiBanks.AsNoTracking().FirstOrDefaultAsync(b => b.Id == req.BankId, ct)
            ?? throw new NotFoundException("Selected Bank not found.");

        MiBankBranch entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiBankBranches.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Bank branch not found.");
            if (!entity.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        }
        else
        {
            entity = new MiBankBranch { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_BRANCH", "BRN", ct: ct) };
            dbContext.MiBankBranches.Add(entity);
        }
        entity.BankId = req.BankId;
        entity.BranchCode = req.BranchCode.Trim().ToUpperInvariant();
        entity.Name = req.Name.Trim();
        entity.City = req.City?.Trim();
        entity.Address = req.Address?.Trim();
        // Freedcamp #67349816: IsDefaultBankBranch is only applicable for non-custodian banks
        entity.IsDefaultBankBranch = !bank.IsCustodian && req.IsDefaultBankBranch;

        if (entity.IsDefaultBankBranch)
        {
            var others = await dbContext.MiBankBranches
                .Where(b => b.BankId == req.BankId && b.Id != entity.Id && b.IsDefaultBankBranch)
                .ToListAsync(ct);
            foreach (var other in others) other.IsDefaultBankBranch = false;
        }

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(entity, "SUBMIT", MenuReference, $"Bank Branch {entity.BranchCode}", entity.Name, null, ct);
        return (await GetBankBranchesAsync(null, null, ct)).First(x => x.Id == entity.Id);
    }

    public async Task<MiBankBranchDto> WorkflowBankBranchAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiBankBranches.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Bank branch not found.");
        await ApplyWorkflowActionAsync(e, action, MenuReference, $"Bank Branch {e.BranchCode}", e.Name, remarks, ct);
        return (await GetBankBranchesAsync(null, null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiCounterpartDto>> GetCounterpartsAsync(ApprovalStatus? status, CancellationToken ct)
    {
        var q = dbContext.MiCounterparts.AsNoTracking().Include(x => x.Currency).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        return (await q.OrderBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiCounterpartDto(
                x.Id, x.Code, x.Name, x.CounterpartType,
                x.OffshoreName, x.SinvestCode, x.MarketCode,
                x.DecimalPlaces, x.RoundingMode, x.StampDutyFee, x.LimitTransactionStampDuty,
                x.ContactPerson, x.Fax, x.Description, x.CountryCode, x.CurrencyId, x.Currency?.Code,
                x.SafekeepingAccountNo, x.PlaceOfSettlement,
                x.Npwp, x.BicCode, x.Email, x.Phone, x.Address, MapMeta(x)))
            .ToList();
    }

    public async Task<MiCounterpartDto> SaveCounterpartAsync(Guid? id, SaveMiCounterpartRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Counterpart Code and Name are required.");
        if (req.DecimalPlaces is < 0 or > 10)
            throw new ValidationException("Decimal Places must be between 0 and 10.");
        if (req.StampDutyFee.HasValue && req.StampDutyFee.Value < 0)
            throw new ValidationException("Stamp Duty Fee cannot be negative.");
        if (req.LimitTransactionStampDuty.HasValue && req.LimitTransactionStampDuty.Value < 0)
            throw new ValidationException("Limit Transaction Stamp Duty cannot be negative.");

        var code = req.Code.Trim().ToUpperInvariant();
        if (await dbContext.MiCounterparts.AnyAsync(x => x.Code == code && x.Id != id, ct))
            throw new ConflictException($"Counterpart Code '{code}' already exists.");

        MiCounterpart entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiCounterparts.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Counterpart not found.");
            if (!entity.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        }
        else
        {
            entity = new MiCounterpart { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_COUNTERPART", "CTP", ct: ct) };
            dbContext.MiCounterparts.Add(entity);
        }
        entity.Code = code;
        entity.Name = req.Name.Trim();
        entity.CounterpartType = req.CounterpartType;
        entity.OffshoreName = req.OffshoreName?.Trim();
        entity.SinvestCode = req.SinvestCode?.Trim().ToUpperInvariant();
        entity.MarketCode = req.MarketCode?.Trim().ToUpperInvariant();
        entity.DecimalPlaces = req.DecimalPlaces;
        entity.RoundingMode = req.RoundingMode;
        entity.StampDutyFee = req.StampDutyFee;
        entity.LimitTransactionStampDuty = req.LimitTransactionStampDuty;
        entity.ContactPerson = req.ContactPerson?.Trim();
        entity.Fax = req.Fax?.Trim();
        entity.Description = req.Description?.Trim();
        entity.CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant();
        entity.CurrencyId = req.CurrencyId;
        entity.SafekeepingAccountNo = req.SafekeepingAccountNo?.Trim();
        entity.PlaceOfSettlement = req.PlaceOfSettlement?.Trim();
        entity.Npwp = req.Npwp?.Trim();
        entity.BicCode = req.BicCode?.Trim().ToUpperInvariant();
        entity.Email = req.Email?.Trim();
        entity.Phone = req.Phone?.Trim();
        entity.Address = req.Address?.Trim();
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(entity, "SUBMIT", MenuReference, $"Counterpart {entity.Code}", entity.Name, null, ct);
        return (await GetCounterpartsAsync(null, ct)).First(x => x.Id == entity.Id);
    }

    public async Task<MiCounterpartDto> WorkflowCounterpartAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiCounterparts.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Counterpart not found.");
        await ApplyWorkflowActionAsync(e, action, MenuReference, $"Counterpart {e.Code}", e.Name, remarks, ct);
        return (await GetCounterpartsAsync(null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiCounterpartCommissionDto>> GetCounterpartCommissionsAsync(ApprovalStatus? status, CancellationToken ct)
    {
        var q = dbContext.MiCounterpartCommissions.AsNoTracking()
            .Include(x => x.Counterpart).Include(x => x.Fund).Include(x => x.Currency).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        return (await q.OrderByDescending(x => x.EffectiveDate).ToListAsync(ct))
            .Select(x => new MiCounterpartCommissionDto(
                x.Id, x.CommissionCode, x.EffectiveDate, x.CounterpartId, $"{x.Counterpart.Code} - {x.Counterpart.Name}",
                x.FundId, x.Fund?.FundCode, x.CurrencyId, x.Currency.Code, x.BoardType, x.DefaultTax,
                x.BrokerageFeePct, x.CommissionPct, x.LevyPct, x.KpeiPct, x.VatPct, x.WhtPct,
                x.IncomeTaxSellPct, x.OtcType, x.OtcValue,
                x.RoundingCommission, x.DecimalCommission,
                x.RoundingLevy, x.DecimalLevy,
                x.RoundingKpei, x.DecimalKpei,
                x.RoundingVat, x.DecimalVat,
                x.RoundingWht, x.DecimalWht,
                x.RoundingIncomeTaxSell, x.DecimalIncomeTaxSell,
                MapMeta(x)))
            .ToList();
    }

    public async Task<MiCounterpartCommissionDto> SaveCounterpartCommissionAsync(Guid? id, SaveMiCounterpartCommissionRequest req, CancellationToken ct)
    {
        if (req.BrokerageFeePct < 0 || req.CommissionPct < 0 || req.LevyPct < 0 || req.KpeiPct < 0 || req.VatPct < 0 || req.WhtPct < 0 || req.IncomeTaxSellPct < 0)
            throw new ValidationException("Commission and tax fee percentages cannot be negative.");
        if (!string.IsNullOrWhiteSpace(req.OtcType) && req.OtcType is not ("Percent" or "Amount"))
            throw new ValidationException("OTC Type must be either 'Percent' or 'Amount'.");
        if (req.OtcValue.HasValue && req.OtcValue.Value < 0)
            throw new ValidationException("OTC Value cannot be negative.");
        if (req.DecimalCommission is < 0 or > 10 || req.DecimalLevy is < 0 or > 10 || req.DecimalKpei is < 0 or > 10 ||
            req.DecimalVat is < 0 or > 10 || req.DecimalWht is < 0 or > 10 || req.DecimalIncomeTaxSell is < 0 or > 10)
            throw new ValidationException("Decimal precision values must be between 0 and 10.");

        MiCounterpartCommission entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiCounterpartCommissions.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Commission not found.");
            if (!entity.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        }
        else
        {
            entity = new MiCounterpartCommission { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_COMM", "CCM", ct: ct) };
            dbContext.MiCounterpartCommissions.Add(entity);
        }

        entity.CommissionCode = string.IsNullOrWhiteSpace(req.CommissionCode) ? entity.DocumentNumber : req.CommissionCode.Trim().ToUpperInvariant();
        entity.EffectiveDate = req.EffectiveDate;
        entity.CounterpartId = req.CounterpartId;
        entity.FundId = req.FundId;
        entity.CurrencyId = req.CurrencyId;
        entity.BoardType = req.BoardType;
        entity.DefaultTax = req.DefaultTax;

        // Freedcamp #64271636: DefaultTax = true auto-derives IDX standard tax/levy/KPEI breakdown from BrokerageFeePct;
        // DefaultTax = false uses manual components and computes BrokerageFeePct = Commission + Levy + KPEI.
        if (req.DefaultTax)
        {
            const decimal defaultLevy = 0.0300m;
            const decimal defaultKpei = 0.0130m;
            entity.BrokerageFeePct = req.BrokerageFeePct;
            entity.LevyPct = defaultLevy;
            entity.KpeiPct = defaultKpei;
            entity.CommissionPct = Math.Round(Math.Max(0m, req.BrokerageFeePct - defaultLevy - defaultKpei), 4, MidpointRounding.AwayFromZero);
            entity.VatPct = 11.0000m;
            entity.WhtPct = 2.0000m;
            entity.IncomeTaxSellPct = 0.1000m;
        }
        else
        {
            entity.CommissionPct = req.CommissionPct;
            entity.LevyPct = req.LevyPct;
            entity.KpeiPct = req.KpeiPct;
            entity.VatPct = req.VatPct;
            entity.WhtPct = req.WhtPct;
            entity.IncomeTaxSellPct = req.IncomeTaxSellPct;
            entity.BrokerageFeePct = Math.Round(req.CommissionPct + req.LevyPct + req.KpeiPct, 4, MidpointRounding.AwayFromZero);
        }

        entity.OtcType = string.IsNullOrWhiteSpace(req.OtcType) ? null : req.OtcType.Trim();
        entity.OtcValue = string.IsNullOrWhiteSpace(req.OtcType) ? null : req.OtcValue;
        entity.RoundingCommission = req.RoundingCommission;
        entity.DecimalCommission = req.DecimalCommission;
        entity.RoundingLevy = req.RoundingLevy;
        entity.DecimalLevy = req.DecimalLevy;
        entity.RoundingKpei = req.RoundingKpei;
        entity.DecimalKpei = req.DecimalKpei;
        entity.RoundingVat = req.RoundingVat;
        entity.DecimalVat = req.DecimalVat;
        entity.RoundingWht = req.RoundingWht;
        entity.DecimalWht = req.DecimalWht;
        entity.RoundingIncomeTaxSell = req.RoundingIncomeTaxSell;
        entity.DecimalIncomeTaxSell = req.DecimalIncomeTaxSell;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(entity, "SUBMIT", MenuReference, $"Commission {entity.CommissionCode}", $"Board {entity.BoardType}", null, ct);
        return (await GetCounterpartCommissionsAsync(null, ct)).First(x => x.Id == entity.Id);
    }

    public async Task<MiCounterpartCommissionDto> WorkflowCounterpartCommissionAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiCounterpartCommissions.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Commission not found.");
        await ApplyWorkflowActionAsync(e, action, MenuReference, $"Commission {e.DocumentNumber}", $"Board {e.BoardType}", remarks, ct);
        return (await GetCounterpartCommissionsAsync(null, ct)).First(x => x.Id == e.Id);
    }

    // =========================================================================
    // 4. Instruments & Market Data
    // =========================================================================
    public async Task<IReadOnlyList<MiHoldingDto>> GetHoldingsAsync(CancellationToken ct) =>
        (await dbContext.MiHoldings.AsNoTracking().OrderBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiHoldingDto(x.Id, x.Code, x.Name, MapMeta(x))).ToList();

    public async Task<MiHoldingDto> SaveHoldingAsync(Guid? id, SaveMiCodeNameRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Code and Name are required.");
        var e = id.HasValue
            ? await dbContext.MiHoldings.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Holding not found.")
            : new MiHolding { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_HOLDING", "HLD", ct: ct) };
        if (!id.HasValue) dbContext.MiHoldings.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.Code = req.Code.Trim().ToUpperInvariant();
        e.Name = req.Name.Trim();
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"Holding {e.Code}", e.Name, null, ct);
        return new MiHoldingDto(e.Id, e.Code, e.Name, MapMeta(e));
    }

    public async Task<IReadOnlyList<MiIssuerDto>> GetIssuersAsync(CancellationToken ct) =>
        (await dbContext.MiIssuers.AsNoTracking().Include(x => x.Holding).OrderBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiIssuerDto(x.Id, x.HoldingId, x.Holding?.Name, x.Code, x.Name, x.Rating, x.CountryCode, MapMeta(x))).ToList();

    public async Task<MiIssuerDto> SaveIssuerAsync(Guid? id, SaveMiIssuerRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Issuer Code and Name are required.");
        var e = id.HasValue
            ? await dbContext.MiIssuers.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Issuer not found.")
            : new MiIssuer { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_ISSUER", "ISS", ct: ct) };
        if (!id.HasValue) dbContext.MiIssuers.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.HoldingId = req.HoldingId;
        e.Code = req.Code.Trim().ToUpperInvariant();
        e.Name = req.Name.Trim();
        e.Rating = req.Rating?.Trim();
        e.CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant();
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"Issuer {e.Code}", e.Name, null, ct);
        return (await GetIssuersAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiSectorDto>> GetSectorsAsync(CancellationToken ct) =>
        (await dbContext.MiSectors.AsNoTracking().OrderBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiSectorDto(x.Id, x.Code, x.Name, MapMeta(x))).ToList();

    public async Task<MiSectorDto> SaveSectorAsync(Guid? id, SaveMiCodeNameRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Code and Name are required.");
        var e = id.HasValue
            ? await dbContext.MiSectors.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Sector not found.")
            : new MiSector { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_SECTOR", "SEC", ct: ct) };
        if (!id.HasValue) dbContext.MiSectors.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.Code = req.Code.Trim().ToUpperInvariant();
        e.Name = req.Name.Trim();
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"Sector {e.Code}", e.Name, null, ct);
        return new MiSectorDto(e.Id, e.Code, e.Name, MapMeta(e));
    }

    public async Task<IReadOnlyList<MiSubSectorDto>> GetSubSectorsAsync(CancellationToken ct) =>
        (await dbContext.MiSubSectors.AsNoTracking().Include(x => x.Sector).OrderBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiSubSectorDto(x.Id, x.SectorId, x.Sector.Name, x.Code, x.Name, MapMeta(x))).ToList();

    public async Task<MiSubSectorDto> SaveSubSectorAsync(Guid? id, SaveMiSubSectorRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Code and Name are required.");
        var e = id.HasValue
            ? await dbContext.MiSubSectors.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("SubSector not found.")
            : new MiSubSector { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_SUBSECTOR", "SSC", ct: ct) };
        if (!id.HasValue) dbContext.MiSubSectors.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.SectorId = req.SectorId;
        e.Code = req.Code.Trim().ToUpperInvariant();
        e.Name = req.Name.Trim();
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"SubSector {e.Code}", e.Name, null, ct);
        return (await GetSubSectorsAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiInstrumentUniverseDto>> GetInstrumentUniversesAsync(CancellationToken ct) =>
        (await dbContext.MiInstrumentUniverses.AsNoTracking().OrderBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiInstrumentUniverseDto(x.Id, x.Code, x.Name, x.Description, MapMeta(x))).ToList();

    public async Task<MiInstrumentUniverseDto> SaveInstrumentUniverseAsync(Guid? id, SaveMiInstrumentUniverseRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name)) throw new ValidationException("Code and Name are required.");
        var e = id.HasValue
            ? await dbContext.MiInstrumentUniverses.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Universe not found.")
            : new MiInstrumentUniverse { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_UNIVERSE", "UNV", ct: ct) };
        if (!id.HasValue) dbContext.MiInstrumentUniverses.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.Code = req.Code.Trim().ToUpperInvariant();
        e.Name = req.Name.Trim();
        e.Description = req.Description?.Trim();
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"Universe {e.Code}", e.Name, null, ct);
        return new MiInstrumentUniverseDto(e.Id, e.Code, e.Name, e.Description, MapMeta(e));
    }

    public async Task<IReadOnlyList<MiInstrumentDto>> GetInstrumentsAsync(
        ApprovalStatus? status, MiInstrumentGroup? group, MiInstrumentSubType? subType, string? search, CancellationToken ct)
    {
        var q = dbContext.MiInstruments.AsNoTracking()
            .Include(x => x.Issuer).Include(x => x.SubSector).Include(x => x.InstrumentUniverse).Include(x => x.Currency)
            .AsQueryable();

        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (group.HasValue) q = q.Where(x => x.InstrumentGroup == group.Value);
        if (subType.HasValue) q = q.Where(x => x.SubType == subType.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(x => x.Code.ToLower().Contains(s) || x.Name.ToLower().Contains(s) || (x.IsinCode != null && x.IsinCode.ToLower().Contains(s)));
        }

        return (await q.OrderBy(x => x.InstrumentGroup).ThenBy(x => x.Code).ToListAsync(ct))
            .Select(x => new MiInstrumentDto(
                x.Id, x.Code, x.Name, x.ShortName, x.IsinCode, x.BloombergIsin, x.BloombergCode,
                x.Sedol, x.CountryCode, x.InstrumentGroup, x.SubType,
                x.IssuerId, x.Issuer?.Name, x.SubSectorId, x.SubSector?.Name, x.InstrumentUniverseId, x.InstrumentUniverse?.Name,
                x.CurrencyId, x.Currency.Code, x.MarketCode, x.LotSize, x.LotInShare,
                x.CouponRatePct, x.IssueDate, x.MaturityDate, x.CouponFrequencyPerYear, x.InterestDaysBasis,
                x.IsAffiliated, x.IsOffshore, x.IsActive, MapMeta(x)))
            .ToList();
    }

    public async Task<MiInstrumentDto> SaveInstrumentAsync(Guid? id, SaveMiInstrumentRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Code) || string.IsNullOrWhiteSpace(req.Name))
            throw new ValidationException("Instrument Code and Name are required.");
        if (req.IssueDate.HasValue && req.MaturityDate.HasValue && req.MaturityDate <= req.IssueDate)
            throw new ValidationException("Maturity Date must be strictly after Issue Date.");
        if (req.CouponRatePct.HasValue && (req.CouponRatePct < 0 || req.CouponRatePct > 100))
            throw new ValidationException("Coupon Rate % must be between 0 and 100.");
        if (req.LotInShare.HasValue && req.LotInShare.Value <= 0)
            throw new ValidationException("Lot In Share must be greater than zero.");

        var code = req.Code.Trim().ToUpperInvariant();
        if (await dbContext.MiInstruments.AnyAsync(x => x.Code == code && x.Id != id, ct))
            throw new ConflictException($"Instrument '{code}' already exists.");

        MiInstrument entity;
        if (id.HasValue)
        {
            entity = await dbContext.MiInstruments.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Instrument not found.");
            if (!entity.IsEditable) throw new ConflictException("Only Draft instruments can be edited.");
        }
        else
        {
            entity = new MiInstrument { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_INSTRUMENT", "INS", ct: ct) };
            dbContext.MiInstruments.Add(entity);
        }

        entity.Code = code;
        entity.Name = req.Name.Trim();
        entity.ShortName = req.ShortName?.Trim();
        entity.IsinCode = req.IsinCode?.Trim().ToUpperInvariant();
        entity.BloombergIsin = req.BloombergIsin?.Trim().ToUpperInvariant();
        entity.BloombergCode = req.BloombergCode?.Trim().ToUpperInvariant();
        entity.Sedol = req.Sedol?.Trim().ToUpperInvariant();
        entity.CountryCode = string.IsNullOrWhiteSpace(req.CountryCode) ? "ID" : req.CountryCode.Trim().ToUpperInvariant();
        entity.InstrumentGroup = req.InstrumentGroup;
        entity.SubType = req.SubType;
        entity.IssuerId = req.IssuerId;
        entity.SubSectorId = req.SubSectorId;
        entity.InstrumentUniverseId = req.InstrumentUniverseId;
        entity.CurrencyId = req.CurrencyId;
        entity.MarketCode = string.IsNullOrWhiteSpace(req.MarketCode) ? "IDX" : req.MarketCode.Trim().ToUpperInvariant();
        entity.LotSize = req.LotSize > 0 ? req.LotSize : (req.InstrumentGroup == MiInstrumentGroup.Equity ? 100 : 1);
        entity.LotInShare = req.LotInShare is > 0 ? req.LotInShare.Value : (req.InstrumentGroup == MiInstrumentGroup.Equity ? 100 : 1);
        entity.CouponRatePct = req.CouponRatePct;
        entity.IssueDate = req.IssueDate;
        entity.MaturityDate = req.MaturityDate;
        entity.CouponFrequencyPerYear = req.CouponFrequencyPerYear;
        entity.InterestDaysBasis = req.InterestDaysBasis;
        entity.IsAffiliated = req.IsAffiliated;
        entity.IsOffshore = req.IsOffshore;
        entity.IsActive = req.IsActive;

        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && entity.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(entity, "SUBMIT", MenuInstruments, $"Instrument {entity.Code}", $"{entity.InstrumentGroup}/{entity.SubType} - {entity.Name}", null, ct);

        return (await GetInstrumentsAsync(null, null, null, null, ct)).First(x => x.Id == entity.Id);
    }

    public async Task<MiInstrumentDto> WorkflowInstrumentAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiInstruments.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Instrument not found.");
        await ApplyWorkflowActionAsync(e, action, MenuInstruments, $"Instrument {e.Code}", e.Name, remarks, ct);
        return (await GetInstrumentsAsync(null, null, null, null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiInstrumentSyariahDto>> GetInstrumentSyariahAsync(CancellationToken ct) =>
        (await dbContext.MiInstrumentSyariahs.AsNoTracking().Include(x => x.Instrument).OrderByDescending(x => x.EffectiveDate).ToListAsync(ct))
            .Select(x => new MiInstrumentSyariahDto(x.Id, x.EffectiveDate, x.InstrumentId, x.Instrument.Code, x.Instrument.Name, x.PeriodLabel, x.IsSyariahCompliant, MapMeta(x))).ToList();

    public async Task<MiInstrumentSyariahDto> SaveInstrumentSyariahAsync(Guid? id, SaveMiInstrumentSyariahRequest req, CancellationToken ct)
    {
        var e = id.HasValue
            ? await dbContext.MiInstrumentSyariahs.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Syariah record not found.")
            : new MiInstrumentSyariah { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_SYARIAH", "SYR", ct: ct) };
        if (!id.HasValue) dbContext.MiInstrumentSyariahs.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.EffectiveDate = req.EffectiveDate;
        e.InstrumentId = req.InstrumentId;
        e.PeriodLabel = req.PeriodLabel.Trim();
        e.IsSyariahCompliant = req.IsSyariahCompliant;
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"Syariah List {e.PeriodLabel}", null, null, ct);
        return (await GetInstrumentSyariahAsync(ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiBenchmarkIndexDto>> GetBenchmarkIndicesAsync(CancellationToken ct) =>
        (await dbContext.MiBenchmarkIndices.AsNoTracking().OrderByDescending(x => x.IndexDate).ThenBy(x => x.IndexCode).ToListAsync(ct))
            .Select(x => new MiBenchmarkIndexDto(x.Id, x.IndexDate, x.IndexCode, x.IndexName, x.IndexValue, x.Source, MapMeta(x))).ToList();

    public async Task<MiBenchmarkIndexDto> SaveBenchmarkIndexAsync(Guid? id, SaveMiBenchmarkIndexRequest req, CancellationToken ct)
    {
        var e = id.HasValue
            ? await dbContext.MiBenchmarkIndices.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Benchmark not found.")
            : new MiBenchmarkIndex { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_BENCHMARK", "BMK", ct: ct) };
        if (!id.HasValue) dbContext.MiBenchmarkIndices.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.IndexDate = req.IndexDate;
        e.IndexCode = req.IndexCode.Trim().ToUpperInvariant();
        e.IndexName = req.IndexName.Trim();
        e.IndexValue = req.IndexValue;
        e.Source = req.Source?.Trim();
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"Benchmark {e.IndexCode} {e.IndexDate:yyyy-MM-dd}", null, null, ct);
        return new MiBenchmarkIndexDto(e.Id, e.IndexDate, e.IndexCode, e.IndexName, e.IndexValue, e.Source, MapMeta(e));
    }

    public async Task<IReadOnlyList<MiClosePriceDto>> GetClosePricesAsync(ApprovalStatus? status, DateOnly? date, CancellationToken ct)
    {
        var q = dbContext.MiClosePrices.AsNoTracking().Include(x => x.Instrument).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (date.HasValue) q = q.Where(x => x.PriceDate == date.Value);
        return (await q.OrderByDescending(x => x.PriceDate).ThenBy(x => x.Instrument.Code).ToListAsync(ct))
            .Select(x => new MiClosePriceDto(
                x.Id, x.PriceDate, x.InstrumentId, x.Instrument.Code, x.Instrument.Name, x.PriceSource,
                x.ClosePrice, x.LowPrice, x.HighPrice, x.BidPrice, x.AskPrice, x.DirtyPrice, x.AccruedInterest, MapMeta(x)))
            .ToList();
    }

    public async Task<MiClosePriceDto> SaveClosePriceAsync(Guid? id, SaveMiClosePriceRequest req, CancellationToken ct)
    {
        if (req.ClosePrice <= 0) throw new ValidationException("Close Price must be greater than zero.");
        if (req.LowPrice.HasValue && req.LowPrice.Value < 0) throw new ValidationException("Low Price cannot be negative.");
        if (req.HighPrice.HasValue && req.HighPrice.Value < 0) throw new ValidationException("High Price cannot be negative.");
        if (req.LowPrice.HasValue && req.HighPrice.HasValue && req.LowPrice.Value > req.HighPrice.Value)
            throw new ValidationException("Low Price cannot exceed High Price.");
        if (req.LowPrice.HasValue && req.ClosePrice < req.LowPrice.Value)
            throw new ValidationException("Close Price cannot be lower than Low Price.");
        if (req.HighPrice.HasValue && req.ClosePrice > req.HighPrice.Value)
            throw new ValidationException("Close Price cannot exceed High Price.");

        var e = id.HasValue
            ? await dbContext.MiClosePrices.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Close price not found.")
            : new MiClosePrice { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_CLOSEPRICE", "CPR", ct: ct) };
        if (!id.HasValue) dbContext.MiClosePrices.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.PriceDate = req.PriceDate;
        e.InstrumentId = req.InstrumentId;
        e.PriceSource = req.PriceSource;
        e.ClosePrice = req.ClosePrice;
        e.LowPrice = req.LowPrice;
        e.HighPrice = req.HighPrice;
        e.BidPrice = req.BidPrice;
        e.AskPrice = req.AskPrice;
        e.DirtyPrice = req.DirtyPrice;
        e.AccruedInterest = req.AccruedInterest;
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"Close Price {e.PriceDate:yyyy-MM-dd}", $"Price: {e.ClosePrice}", null, ct);
        return (await GetClosePricesAsync(null, null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<MiClosePriceDto> WorkflowClosePriceAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiClosePrices.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Close price not found.");
        await ApplyWorkflowActionAsync(e, action, MenuInstruments, $"Close Price {e.PriceDate:yyyy-MM-dd}", $"Price: {e.ClosePrice}", remarks, ct);
        return (await GetClosePricesAsync(null, null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiInternalClosePriceDto>> GetInternalClosePricesAsync(ApprovalStatus? status, DateOnly? date, CancellationToken ct)
    {
        var q = dbContext.MiInternalClosePrices.AsNoTracking().Include(x => x.Fund).Include(x => x.Instrument).AsQueryable();
        if (status.HasValue) q = q.Where(x => x.ApprovalStatus == status.Value);
        if (date.HasValue) q = q.Where(x => x.PriceDate == date.Value);
        return (await q.OrderByDescending(x => x.PriceDate).ThenBy(x => x.Fund.FundCode).ToListAsync(ct))
            .Select(x => new MiInternalClosePriceDto(x.Id, x.PriceDate, x.FundId, x.Fund.FundCode, x.InstrumentId, x.Instrument.Code, x.Instrument.Name, x.ClosePrice, x.Remarks, MapMeta(x)))
            .ToList();
    }

    public async Task<MiInternalClosePriceDto> SaveInternalClosePriceAsync(Guid? id, SaveMiInternalClosePriceRequest req, CancellationToken ct)
    {
        if (req.ClosePrice <= 0) throw new ValidationException("Internal Close Price must be greater than zero.");
        var fund = await dbContext.MiFunds.AsNoTracking().FirstOrDefaultAsync(f => f.Id == req.FundId, ct) ?? throw new NotFoundException("Fund not found.");
        if (fund.IsDormant) throw new ValidationException($"Fund '{fund.FundCode}' is dormant and cannot receive Internal Close Price.");

        var e = id.HasValue
            ? await dbContext.MiInternalClosePrices.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("Internal close price not found.")
            : new MiInternalClosePrice { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_INTPRICE", "ICP", ct: ct) };
        if (!id.HasValue) dbContext.MiInternalClosePrices.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.PriceDate = req.PriceDate;
        e.FundId = req.FundId;
        e.InstrumentId = req.InstrumentId;
        e.ClosePrice = req.ClosePrice;
        e.Remarks = req.Remarks?.Trim();
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"Internal Price {fund.FundCode} {e.PriceDate:yyyy-MM-dd}", $"Price: {e.ClosePrice}", null, ct);
        return (await GetInternalClosePricesAsync(null, null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<MiInternalClosePriceDto> WorkflowInternalClosePriceAsync(Guid id, string action, string? remarks, CancellationToken ct)
    {
        var e = await dbContext.MiInternalClosePrices.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Internal close price not found.");
        await ApplyWorkflowActionAsync(e, action, MenuInstruments, $"Internal Close Price {e.PriceDate:yyyy-MM-dd}", $"Price: {e.ClosePrice}", remarks, ct);
        return (await GetInternalClosePricesAsync(null, null, ct)).First(x => x.Id == e.Id);
    }

    public async Task<IReadOnlyList<MiAumMarketDto>> GetAumMarketsAsync(CancellationToken ct) =>
        (await dbContext.MiAumMarkets.AsNoTracking().Include(x => x.Currency).OrderByDescending(x => x.ReportDate).ToListAsync(ct))
            .Select(x => new MiAumMarketDto(x.Id, x.ReportDate, x.FundManagerCode, x.FundManagerName, x.FundCategory, x.TotalAumAmount, x.CurrencyId, x.Currency.Code, MapMeta(x))).ToList();

    public async Task<MiAumMarketDto> SaveAumMarketAsync(Guid? id, SaveMiAumMarketRequest req, CancellationToken ct)
    {
        var e = id.HasValue
            ? await dbContext.MiAumMarkets.FirstOrDefaultAsync(x => x.Id == id.Value, ct) ?? throw new NotFoundException("AUM market record not found.")
            : new MiAumMarket { Id = Guid.NewGuid(), DocumentNumber = await sequenceService.NextAsync("MI_AUM", "AUM", ct: ct) };
        if (!id.HasValue) dbContext.MiAumMarkets.Add(e); else if (!e.IsEditable) throw new ConflictException("Only Draft records can be edited.");
        e.ReportDate = req.ReportDate;
        e.FundManagerCode = req.FundManagerCode.Trim().ToUpperInvariant();
        e.FundManagerName = req.FundManagerName.Trim();
        e.FundCategory = req.FundCategory?.Trim();
        e.TotalAumAmount = req.TotalAumAmount;
        e.CurrencyId = req.CurrencyId;
        await dbContext.SaveChangesAsync(ct);
        if (req.SubmitImmediately && e.ApprovalStatus == ApprovalStatus.Draft)
            await ApplyWorkflowActionAsync(e, "SUBMIT", MenuInstruments, $"AUM Market {e.FundManagerCode}", null, null, ct);
        return (await GetAumMarketsAsync(ct)).First(x => x.Id == e.Id);
    }
}
