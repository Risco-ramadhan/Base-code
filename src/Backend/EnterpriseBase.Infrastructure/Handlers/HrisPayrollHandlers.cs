using System.Data;
using System.Globalization;
using System.Text.Json;
using Dapper;
using EnterpriseBase.Application.Common.CQRS;
using EnterpriseBase.Application.Features.HrisPayroll;
using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Exceptions;
using EnterpriseBase.Infrastructure.Persistence.Dapper;
using EnterpriseBase.Infrastructure.Services;

namespace EnterpriseBase.Infrastructure.Handlers;

public sealed class HrisPayrollHandlers(
    ISqlConnectionFactory connectionFactory,
    IDapperUnitOfWork unitOfWork,
    IDapperAuditService auditService,
    HrisScopeService scopeService,
    BpjsCalculationService bpjsService,
    Pph21CalculationService pph21Service,
    ApprovalWorkflowService workflowService) :
    IQueryHandler<GetSalaryComponentsQuery, IReadOnlyList<SalaryComponentDto>>,
    ICommandHandler<SaveSalaryComponentCommand, SalaryComponentDto>,
    ICommandHandler<DeleteSalaryComponentCommand, bool>,
    IQueryHandler<PreviewFormulaQuery, FormulaPreviewResultDto>,
    IQueryHandler<GetStatutoryRulesQuery, IReadOnlyList<StatutoryRuleVersionDto>>,
    ICommandHandler<SaveStatutoryRuleCommand, StatutoryRuleVersionDto>,
    IQueryHandler<SimulatePph21Query, Pph21SimulationResultDto>,
    IQueryHandler<GetEmployeeCompensationsQuery, IReadOnlyList<EmployeeCompensationSummaryDto>>,
    IQueryHandler<GetEmployeeCompensationHistoryQuery, IReadOnlyList<EmployeeCompensationDetailDto>>,
    ICommandHandler<SaveEmployeeCompensationCommand, EmployeeCompensationDetailDto>,
    IQueryHandler<GetRecurringAdjustmentsQuery, IReadOnlyList<RecurringAdjustmentDto>>,
    ICommandHandler<CreateRecurringAdjustmentCommand, RecurringAdjustmentDto>,
    ICommandHandler<DeleteRecurringAdjustmentCommand, bool>,
    IQueryHandler<GetPayrollPeriodsQuery, IReadOnlyList<PayrollPeriodDto>>,
    ICommandHandler<SavePayrollPeriodCommand, PayrollPeriodDto>,
    IQueryHandler<GetPayrollRunsQuery, IReadOnlyList<PayrollRunDto>>,
    IQueryHandler<GetPayrollRunDetailQuery, PayrollRunDetailDto>,
    ICommandHandler<CreatePayrollRunCommand, PayrollRunDto>,
    ICommandHandler<CalculatePayrollRunCommand, PayrollRunDetailDto>,
    ICommandHandler<AddAdHocInputCommand, AdHocInputDto>,
    ICommandHandler<DeleteAdHocInputCommand, bool>,
    ICommandHandler<SubmitPayrollRunCommand, PayrollRunDto>,
    ICommandHandler<ActOnPayrollRunCommand, PayrollRunDto>,
    ICommandHandler<LockPayrollRunCommand, PayrollRunDto>,
    ICommandHandler<VoidPayrollRunCommand, PayrollRunDto>,
    IQueryHandler<GetMyPayslipsQuery, IReadOnlyList<MyPayslipSummaryDto>>,
    IQueryHandler<GetPayslipDetailQuery, PayrollRunItemDto>,
    IQueryHandler<GetPayslipHtmlQuery, string>,
    IQueryHandler<GetBankExportTemplatesQuery, IReadOnlyList<BankExportTemplateDto>>,
    IQueryHandler<ExportBankCsvQuery, CsvExportFileDto>,
    IQueryHandler<ExportCoretaxCsvQuery, CsvExportFileDto>,
    IQueryHandler<ExportGlCsvQuery, CsvExportFileDto>
{
    public const string PayrollRunMenuCode = "HRIS_PAYROLL_RUNS";

    // =========================================================================
    // 1. Salary Components & Safe Formula Preview
    // =========================================================================
    public async Task<IReadOnlyList<SalaryComponentDto>> HandleAsync(GetSalaryComponentsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var sql = query.IncludeInactive
            ? "SELECT * FROM HrisSalaryComponents WHERE IsDeleted = 0 ORDER BY SortOrder ASC, Code ASC;"
            : "SELECT * FROM HrisSalaryComponents WHERE IsDeleted = 0 AND IsActive = 1 ORDER BY SortOrder ASC, Code ASC;";
        var rows = await lease.Connection.QueryAsync<HrisSalaryComponent>(new CommandDefinition(sql, cancellationToken: ct));
        return rows.Select(MapComponent).ToList();
    }

    public async Task<SalaryComponentDto> HandleAsync(SaveSalaryComponentCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Code) || string.IsNullOrWhiteSpace(cmd.Name))
            throw new ValidationException("Component Code and Name are required.");

        if (!string.IsNullOrWhiteSpace(cmd.FormulaExpression))
        {
            var sampleVars = SafeFormulaEvaluator.KnownVariables.ToDictionary(v => v, v => v.Contains("SALARY") ? 10_000_000m : 1m);
            var (ok, _, err) = SafeFormulaEvaluator.TryEvaluate(cmd.FormulaExpression, sampleVars);
            if (!ok) throw new ValidationException($"Invalid formula expression: {err}");
        }

        var code = cmd.Code.Trim().ToUpperInvariant();
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;

        if (!cmd.Id.HasValue)
        {
            var dup = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(1) FROM HrisSalaryComponents WHERE UPPER(Code) = @Code AND IsDeleted = 0;",
                new { Code = code }, scope.Transaction, cancellationToken: ct));
            if (dup > 0) throw new ConflictException($"Salary component code '{code}' already exists.");

            var ent = new HrisSalaryComponent
            {
                Id = Guid.NewGuid(), Code = code, Name = cmd.Name.Trim(),
                ComponentType = cmd.ComponentType, CalculationType = cmd.CalculationType,
                FormulaExpression = cmd.FormulaExpression?.Trim(), IsFixedWage = cmd.IsFixedWage,
                IsTaxablePph21 = cmd.IsTaxablePph21, TaxIncomeCategory = cmd.TaxIncomeCategory,
                IsBpjsBase = cmd.IsBpjsBase, IsProrated = cmd.IsProrated,
                GlAccountDebit = cmd.GlAccountDebit?.Trim(), GlAccountCredit = cmd.GlAccountCredit?.Trim(),
                SortOrder = cmd.SortOrder, IsSystemComponent = false, IsActive = cmd.IsActive,
                CreatedAt = now, CreatedBy = actor
            };

            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisSalaryComponents
                    (Id, Code, Name, ComponentType, CalculationType, FormulaExpression, IsFixedWage, IsTaxablePph21,
                     TaxIncomeCategory, IsBpjsBase, IsProrated, GlAccountDebit, GlAccountCredit, SortOrder,
                     IsSystemComponent, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @ComponentType, @CalculationType, @FormulaExpression, @IsFixedWage, @IsTaxablePph21,
                     @TaxIncomeCategory, @IsBpjsBase, @IsProrated, @GlAccountDebit, @GlAccountCredit, @SortOrder,
                     @IsSystemComponent, @IsActive, @CreatedAt, @CreatedBy, 0);
                """, ent, scope.Transaction, cancellationToken: ct));

            await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisSalaryComponent), ent.Id, ent, ct);
            await scope.CommitAsync(ct);
            return MapComponent(ent);
        }

        var existing = await scope.Connection.QueryFirstOrDefaultAsync<HrisSalaryComponent>(new CommandDefinition(
            "SELECT * FROM HrisSalaryComponents WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.Id.Value }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Salary component not found.");

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisSalaryComponents
            SET Name = @Name, ComponentType = @ComponentType, CalculationType = @CalculationType,
                FormulaExpression = @FormulaExpression, IsFixedWage = @IsFixedWage, IsTaxablePph21 = @IsTaxablePph21,
                TaxIncomeCategory = @TaxIncomeCategory, IsBpjsBase = @IsBpjsBase, IsProrated = @IsProrated,
                GlAccountDebit = @GlAccountDebit, GlAccountCredit = @GlAccountCredit, SortOrder = @SortOrder,
                IsActive = @IsActive, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id;
            """,
            new
            {
                existing.Id, Name = cmd.Name.Trim(), cmd.ComponentType, cmd.CalculationType,
                FormulaExpression = cmd.FormulaExpression?.Trim(), cmd.IsFixedWage, cmd.IsTaxablePph21,
                cmd.TaxIncomeCategory, cmd.IsBpjsBase, cmd.IsProrated,
                GlAccountDebit = cmd.GlAccountDebit?.Trim(), GlAccountCredit = cmd.GlAccountCredit?.Trim(),
                cmd.SortOrder, cmd.IsActive, Now = now, Actor = actor
            }, scope.Transaction, cancellationToken: ct));

        var updated = await scope.Connection.QueryFirstAsync<HrisSalaryComponent>(new CommandDefinition(
            "SELECT * FROM HrisSalaryComponents WHERE Id = @Id;", new { existing.Id }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return MapComponent(updated);
    }

    public async Task<bool> HandleAsync(DeleteSalaryComponentCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var existing = await scope.Connection.QueryFirstOrDefaultAsync<HrisSalaryComponent>(new CommandDefinition(
            "SELECT * FROM HrisSalaryComponents WHERE Id = @Id AND IsDeleted = 0;",
            new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Salary component not found.");
        if (existing.IsSystemComponent)
            throw new ConflictException("System salary components cannot be deleted.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisSalaryComponents SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { cmd.Id, Now = DateTime.UtcNow, Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    public Task<FormulaPreviewResultDto> HandleAsync(PreviewFormulaQuery query, CancellationToken ct = default)
    {
        var vars = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["BASIC_SALARY"] = 10_000_000m,
            ["FIXED_ALLOWANCES"] = 2_000_000m,
            ["FIXED_WAGE"] = 12_000_000m,
            ["WORK_DAYS_IN_PERIOD"] = 22m,
            ["ATTENDANCE_DAYS"] = 22m,
            ["LATE_MINUTES"] = 15m,
            ["ABSENT_DAYS"] = 0m,
            ["UNPAID_LEAVE_DAYS"] = 0m,
            ["OT_INDEX_UNITS"] = 7.5m,
            ["OT_MEAL_COUNT"] = 1m,
            ["RETRO_OT_INDEX_UNITS"] = 0m,
            ["RETRO_WORKED_MINUTES"] = 0m,
            ["TENURE_MONTHS"] = 18m,
            ["PRORATE_FACTOR"] = 1m
        };
        if (query.Variables is not null)
        {
            foreach (var (k, v) in query.Variables)
                vars[k.ToUpperInvariant()] = v;
        }

        var (ok, res, err) = SafeFormulaEvaluator.TryEvaluate(query.FormulaExpression, vars);
        return Task.FromResult(new FormulaPreviewResultDto(ok, res, err, SafeFormulaEvaluator.KnownVariables));
    }

    // =========================================================================
    // 2. Statutory Rule Versions & Interactive Simulator
    // =========================================================================
    public async Task<IReadOnlyList<StatutoryRuleVersionDto>> HandleAsync(GetStatutoryRulesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var sql = string.IsNullOrWhiteSpace(query.RuleCategory)
            ? "SELECT * FROM HrisStatutoryRuleVersions WHERE IsDeleted = 0 ORDER BY RuleCategory ASC, EffectiveFrom DESC;"
            : "SELECT * FROM HrisStatutoryRuleVersions WHERE IsDeleted = 0 AND RuleCategory = @Cat ORDER BY EffectiveFrom DESC;";
        var rows = await lease.Connection.QueryAsync<HrisStatutoryRuleVersion>(
            new CommandDefinition(sql, new { Cat = query.RuleCategory }, cancellationToken: ct));
        return rows.Select(MapRule).ToList();
    }

    public async Task<StatutoryRuleVersionDto> HandleAsync(SaveStatutoryRuleCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.VersionCode) || string.IsNullOrWhiteSpace(cmd.ConfigJson))
            throw new ValidationException("VersionCode and ConfigJson are required.");
        try { JsonDocument.Parse(cmd.ConfigJson); }
        catch (Exception ex) { throw new ValidationException($"Invalid ConfigJson: {ex.Message}"); }

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;

        if (!cmd.Id.HasValue)
        {
            var ent = new HrisStatutoryRuleVersion
            {
                Id = Guid.NewGuid(), CountryCode = cmd.CountryCode.Trim().ToUpperInvariant(),
                RuleCategory = cmd.RuleCategory.Trim().ToUpperInvariant(),
                VersionCode = cmd.VersionCode.Trim().ToUpperInvariant(),
                EffectiveFrom = cmd.EffectiveFrom, EffectiveTo = cmd.EffectiveTo,
                ConfigJson = cmd.ConfigJson, Description = cmd.Description?.Trim(),
                IsActive = cmd.IsActive, CreatedAt = now, CreatedBy = actor
            };
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisStatutoryRuleVersions
                    (Id, CountryCode, RuleCategory, VersionCode, EffectiveFrom, EffectiveTo, ConfigJson, Description, IsActive, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @CountryCode, @RuleCategory, @VersionCode, @EffectiveFrom, @EffectiveTo, @ConfigJson, @Description, @IsActive, @CreatedAt, @CreatedBy, 0);
                """, ent, scope.Transaction, cancellationToken: ct));
            await scope.CommitAsync(ct);
            return MapRule(ent);
        }

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisStatutoryRuleVersions
            SET EffectiveFrom = @EffectiveFrom, EffectiveTo = @EffectiveTo, ConfigJson = @ConfigJson,
                Description = @Description, IsActive = @IsActive, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id AND IsDeleted = 0;
            """,
            new { cmd.Id, cmd.EffectiveFrom, cmd.EffectiveTo, cmd.ConfigJson, cmd.Description, cmd.IsActive, Now = now, Actor = actor },
            scope.Transaction, cancellationToken: ct));
        var updated = await scope.Connection.QueryFirstOrDefaultAsync<HrisStatutoryRuleVersion>(new CommandDefinition(
            "SELECT * FROM HrisStatutoryRuleVersions WHERE Id = @Id;", new { cmd.Id }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Statutory rule version not found.");
        await scope.CommitAsync(ct);
        return MapRule(updated);
    }

    public async Task<Pph21SimulationResultDto> HandleAsync(SimulatePph21Query q, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var asOf = q.AsOfDate ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var (terCfg, p17Cfg, ptkpMap, bpjsCfg) = await LoadStatutoryConfigsAsync(lease.Connection, null, asOf, ct);

        var bpjs = bpjsService.Calculate(bpjsCfg, q.FixedWage, q.JkkRiskGroup);
        var cashGross = q.FixedWage + q.VariableTaxableEarnings;
        var baseTaxable = cashGross + bpjs.TaxableEmployerAdditions;

        var tax = pph21Service.Calculate(
            terCfg, p17Cfg, ptkpMap, q.PtkpStatus, q.TaxCalculationMethod, baseTaxable,
            q.IsFinalTaxPeriod, q.MonthsWorkedInYear, q.YtdGrossBefore, q.YtdJhtJpEmployeeBefore,
            bpjs.JhtEmployee + bpjs.JpEmployee, q.YtdPph21PaidBefore);

        var employeeTaxDeduction = q.TaxCalculationMethod.Equals("Net", StringComparison.OrdinalIgnoreCase) ? 0m : tax.Pph21Amount;
        var netPay = cashGross + tax.TaxAllowanceGrossUp - bpjs.TotalEmployee - employeeTaxDeduction;

        return new Pph21SimulationResultDto(
            tax.TerCategory, tax.TerRatePercent,
            bpjs.KesEmployee, bpjs.JhtEmployee, bpjs.JpEmployee,
            bpjs.KesEmployer, bpjs.JkkEmployer, bpjs.JkmEmployer, bpjs.JhtEmployer, bpjs.JpEmployer,
            tax.TaxAllowanceGrossUp, tax.TaxableGross, tax.Pph21Amount, netPay, tax.TraceSummary);
    }

    // =========================================================================
    // 3. Employee Compensation (SCD Type-2) & Recurring Adjustments
    // =========================================================================
    public async Task<IReadOnlyList<EmployeeCompensationSummaryDto>> HandleAsync(GetEmployeeCompensationsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var scope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);

        var employees = (await lease.Connection.QueryAsync<EmployeePayrollRow>(new CommandDefinition("""
            SELECT e.Id AS EmployeeId, e.EmployeeNumber, e.FullName AS EmployeeName, e.PtkpStatus,
                   ou.Name AS OrgUnitName, jp.Title AS JobPositionTitle,
                   a.LegalEntityId, ou.HierarchyPath, a.DirectManagerEmployeeId, a.MatrixManagerEmployeeId
            FROM HrisEmployees e
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.IsDeleted = 0 AND a.EffectiveTo IS NULL
            LEFT JOIN HrisOrgUnits ou ON ou.Id = a.OrgUnitId
            LEFT JOIN HrisJobPositions jp ON jp.Id = a.JobPositionId
            WHERE e.IsDeleted = 0
            ORDER BY e.EmployeeNumber ASC;
            """, cancellationToken: ct))).ToList();

        employees = employees.Where(e => scopeService.CanAccessEmployee(
            scope, e.EmployeeId, e.LegalEntityId, e.HierarchyPath, e.DirectManagerEmployeeId, e.MatrixManagerEmployeeId)).ToList();

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = query.Search.Trim();
            employees = employees.Where(e =>
                e.EmployeeName.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                e.EmployeeNumber.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var comps = (await lease.Connection.QueryAsync<HrisEmployeeCompensation>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeCompensations WHERE IsDeleted = 0 AND EffectiveTo IS NULL;", cancellationToken: ct)))
            .ToDictionary(c => c.EmployeeId);

        var compLines = (await lease.Connection.QueryAsync<(Guid CompensationId, string Code, bool IsFixedWage, string ComponentType, decimal Amount)>(
            new CommandDefinition("""
                SELECT l.CompensationId, c.Code, c.IsFixedWage, c.ComponentType, l.Amount
                FROM HrisEmployeeCompensationLines l
                INNER JOIN HrisSalaryComponents c ON c.Id = l.SalaryComponentId
                WHERE c.IsDeleted = 0;
                """, cancellationToken: ct))).ToLookup(x => x.CompensationId);

        return employees.Select(e =>
        {
            comps.TryGetValue(e.EmployeeId, out var comp);
            decimal basic = 0m, fixedAlw = 0m;
            if (comp is not null)
            {
                foreach (var l in compLines[comp.Id])
                {
                    if (l.Code == "BASIC") basic += l.Amount;
                    else if (l.IsFixedWage && l.ComponentType == "Earning") fixedAlw += l.Amount;
                }
            }
            return new EmployeeCompensationSummaryDto(
                e.EmployeeId, e.EmployeeNumber, e.EmployeeName, e.OrgUnitName, e.JobPositionTitle, e.PtkpStatus,
                comp?.Id, comp?.EffectiveFrom, comp?.TaxCalculationMethod ?? "Gross", comp?.JkkRiskGroup ?? 1,
                basic, fixedAlw, basic + fixedAlw,
                comp?.ParticipatesBpjsKesehatan ?? true, comp?.ParticipatesBpjsJht ?? true, comp?.ParticipatesBpjsJp ?? true);
        }).ToList();
    }

    public async Task<IReadOnlyList<EmployeeCompensationDetailDto>> HandleAsync(GetEmployeeCompensationHistoryQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var comps = (await lease.Connection.QueryAsync<HrisEmployeeCompensation>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeCompensations WHERE EmployeeId = @EmpId AND IsDeleted = 0 ORDER BY EffectiveFrom DESC;",
            new { EmpId = query.EmployeeId }, cancellationToken: ct))).ToList();

        var lines = (await lease.Connection.QueryAsync<(Guid CompensationId, Guid SalaryComponentId, string Code, string Name, string ComponentType, bool IsFixedWage, decimal Amount, string? CustomFormulaOverride)>(
            new CommandDefinition("""
                SELECT l.CompensationId, l.SalaryComponentId, c.Code, c.Name, c.ComponentType, c.IsFixedWage, l.Amount, l.CustomFormulaOverride
                FROM HrisEmployeeCompensationLines l
                INNER JOIN HrisSalaryComponents c ON c.Id = l.SalaryComponentId
                INNER JOIN HrisEmployeeCompensations ec ON ec.Id = l.CompensationId
                WHERE ec.EmployeeId = @EmpId
                ORDER BY c.SortOrder ASC;
                """, new { EmpId = query.EmployeeId }, cancellationToken: ct))).ToLookup(x => x.CompensationId);

        return comps.Select(c => new EmployeeCompensationDetailDto(
            c.Id, c.EmployeeId, c.EffectiveFrom, c.EffectiveTo, c.ChangeReason, c.TaxCalculationMethod,
            c.IsNpwpRegistered, c.JkkRiskGroup, c.ParticipatesBpjsKesehatan, c.ParticipatesBpjsJht,
            c.ParticipatesBpjsJp, c.Currency, c.Notes, !c.EffectiveTo.HasValue,
            lines[c.Id].Select(l => new EmployeeCompensationLineDto(
                l.SalaryComponentId, l.Code, l.Name, l.ComponentType, l.IsFixedWage, l.Amount, l.CustomFormulaOverride)).ToList())).ToList();
    }

    public async Task<EmployeeCompensationDetailDto> HandleAsync(SaveEmployeeCompensationCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;

        var current = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployeeCompensation>(new CommandDefinition(
            "SELECT * FROM HrisEmployeeCompensations WHERE EmployeeId = @EmpId AND EffectiveTo IS NULL AND IsDeleted = 0 ORDER BY EffectiveFrom DESC;",
            new { EmpId = cmd.EmployeeId }, scope.Transaction, cancellationToken: ct));

        if (current is not null)
        {
            if (cmd.EffectiveFrom < current.EffectiveFrom)
                throw new ValidationException($"EffectiveFrom must be >= current compensation start date ({current.EffectiveFrom:yyyy-MM-dd}).");

            if (cmd.EffectiveFrom == current.EffectiveFrom)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE HrisEmployeeCompensations SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
                    new { current.Id, Now = now, Actor = actor }, scope.Transaction, cancellationToken: ct));
            }
            else
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition(
                    "UPDATE HrisEmployeeCompensations SET EffectiveTo = @EffTo, UpdatedAt = @Now, UpdatedBy = @Actor WHERE Id = @Id;",
                    new { current.Id, EffTo = cmd.EffectiveFrom.AddDays(-1), Now = now, Actor = actor }, scope.Transaction, cancellationToken: ct));
            }
        }

        var compId = Guid.NewGuid();
        var ent = new HrisEmployeeCompensation
        {
            Id = compId, EmployeeId = cmd.EmployeeId, EffectiveFrom = cmd.EffectiveFrom, EffectiveTo = null,
            ChangeReason = string.IsNullOrWhiteSpace(cmd.ChangeReason) ? "Adjustment" : cmd.ChangeReason.Trim(),
            TaxCalculationMethod = cmd.TaxCalculationMethod, IsNpwpRegistered = cmd.IsNpwpRegistered,
            JkkRiskGroup = Math.Clamp(cmd.JkkRiskGroup, 1, 5),
            ParticipatesBpjsKesehatan = cmd.ParticipatesBpjsKesehatan,
            ParticipatesBpjsJht = cmd.ParticipatesBpjsJht,
            ParticipatesBpjsJp = cmd.ParticipatesBpjsJp,
            Currency = string.IsNullOrWhiteSpace(cmd.Currency) ? "IDR" : cmd.Currency.Trim().ToUpperInvariant(),
            Notes = cmd.Notes?.Trim(), CreatedAt = now, CreatedBy = actor
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisEmployeeCompensations
                (Id, EmployeeId, EffectiveFrom, EffectiveTo, ChangeReason, TaxCalculationMethod, IsNpwpRegistered,
                 JkkRiskGroup, ParticipatesBpjsKesehatan, ParticipatesBpjsJht, ParticipatesBpjsJp, Currency, Notes,
                 CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @EmployeeId, @EffectiveFrom, NULL, @ChangeReason, @TaxCalculationMethod, @IsNpwpRegistered,
                 @JkkRiskGroup, @ParticipatesBpjsKesehatan, @ParticipatesBpjsJht, @ParticipatesBpjsJp, @Currency, @Notes,
                 @CreatedAt, @CreatedBy, 0);
            """, ent, scope.Transaction, cancellationToken: ct));

        foreach (var line in cmd.Lines)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisEmployeeCompensationLines (Id, CompensationId, SalaryComponentId, Amount, CustomFormulaOverride)
                VALUES (@Id, @CompId, @CompDefId, @Amount, @Override);
                """,
                new { Id = Guid.NewGuid(), CompId = compId, CompDefId = line.SalaryComponentId, line.Amount, Override = line.CustomFormulaOverride },
                scope.Transaction, cancellationToken: ct));
        }

        await auditService.WriteCreateAsync(scope.Connection, scope.Transaction, nameof(HrisEmployeeCompensation), compId, new { ent.EmployeeId, ent.EffectiveFrom, ent.ChangeReason }, ct);
        await scope.CommitAsync(ct);

        var history = await HandleAsync(new GetEmployeeCompensationHistoryQuery(cmd.EmployeeId), ct);
        return history.First(h => h.Id == compId);
    }

    public async Task<IReadOnlyList<RecurringAdjustmentDto>> HandleAsync(GetRecurringAdjustmentsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<RecurringAdjustmentRow>(new CommandDefinition("""
            SELECT r.Id, r.EmployeeId, e.EmployeeNumber, e.FullName AS EmployeeName,
                   r.SalaryComponentId, c.Code AS ComponentCode, c.Name AS ComponentName, c.ComponentType,
                   r.Amount, r.StartYearMonth, r.EndYearMonth, r.RemainingInstallments, r.Notes, r.IsActive
            FROM HrisEmployeeRecurringAdjustments r
            INNER JOIN HrisEmployees e ON e.Id = r.EmployeeId
            INNER JOIN HrisSalaryComponents c ON c.Id = r.SalaryComponentId
            WHERE r.IsDeleted = 0 AND (@EmpId IS NULL OR r.EmployeeId = @EmpId)
            ORDER BY r.StartYearMonth DESC, e.EmployeeNumber ASC;
            """, new { EmpId = query.EmployeeId }, cancellationToken: ct));
        return rows.Select(r => new RecurringAdjustmentDto(
            r.Id, r.EmployeeId, r.EmployeeNumber, r.EmployeeName, r.SalaryComponentId,
            r.ComponentCode, r.ComponentName, r.ComponentType, r.Amount,
            r.StartYearMonth, r.EndYearMonth, r.RemainingInstallments, r.Notes, r.IsActive)).ToList();
    }

    public async Task<RecurringAdjustmentDto> HandleAsync(CreateRecurringAdjustmentCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisEmployeeRecurringAdjustments
                (Id, EmployeeId, SalaryComponentId, Amount, StartYearMonth, EndYearMonth, RemainingInstallments, Notes, IsActive, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @EmployeeId, @SalaryComponentId, @Amount, @StartYearMonth, @EndYearMonth, @RemainingInstallments, @Notes, 1, @Now, @Actor, 0);
            """,
            new
            {
                Id = id, cmd.EmployeeId, cmd.SalaryComponentId, cmd.Amount,
                cmd.StartYearMonth, cmd.EndYearMonth, cmd.RemainingInstallments,
                Notes = cmd.Notes?.Trim(), Now = DateTime.UtcNow, Actor = auditService.CurrentActor
            }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);

        var all = await HandleAsync(new GetRecurringAdjustmentsQuery(cmd.EmployeeId), ct);
        return all.First(r => r.Id == id);
    }

    public async Task<bool> HandleAsync(DeleteRecurringAdjustmentCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisEmployeeRecurringAdjustments SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { cmd.Id, Now = DateTime.UtcNow, Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 4. Payroll Periods & Runs
    // =========================================================================
    public async Task<IReadOnlyList<PayrollPeriodDto>> HandleAsync(GetPayrollPeriodsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<HrisPayrollPeriod>(new CommandDefinition(
            "SELECT * FROM HrisPayrollPeriods WHERE IsDeleted = 0 ORDER BY Year DESC, Month DESC;", cancellationToken: ct));
        return rows.Select(p => new PayrollPeriodDto(p.Id, p.Code, p.Name, p.Year, p.Month, p.AttendanceStartDate, p.AttendanceEndDate, p.PayDate, p.IsClosed)).ToList();
    }

    public async Task<PayrollPeriodDto> HandleAsync(SavePayrollPeriodCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        var code = cmd.Code.Trim().ToUpperInvariant();

        if (!cmd.Id.HasValue)
        {
            var id = Guid.NewGuid();
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisPayrollPeriods
                    (Id, Code, Name, [Year], [Month], AttendanceStartDate, AttendanceEndDate, PayDate, IsClosed, CreatedAt, CreatedBy, IsDeleted)
                VALUES
                    (@Id, @Code, @Name, @Year, @Month, @AttStart, @AttEnd, @PayDate, @IsClosed, @Now, @Actor, 0);
                """,
                new
                {
                    Id = id, Code = code, Name = cmd.Name.Trim(), cmd.Year, cmd.Month,
                    AttStart = cmd.AttendanceStartDate, AttEnd = cmd.AttendanceEndDate, cmd.PayDate, cmd.IsClosed, Now = now, Actor = actor
                }, scope.Transaction, cancellationToken: ct));
            await scope.CommitAsync(ct);
            return new PayrollPeriodDto(id, code, cmd.Name.Trim(), cmd.Year, cmd.Month, cmd.AttendanceStartDate, cmd.AttendanceEndDate, cmd.PayDate, cmd.IsClosed);
        }

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisPayrollPeriods
            SET Name = @Name, AttendanceStartDate = @AttStart, AttendanceEndDate = @AttEnd,
                PayDate = @PayDate, IsClosed = @IsClosed, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id AND IsDeleted = 0;
            """,
            new
            {
                cmd.Id, Name = cmd.Name.Trim(), AttStart = cmd.AttendanceStartDate, AttEnd = cmd.AttendanceEndDate,
                cmd.PayDate, cmd.IsClosed, Now = now, Actor = actor
            }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return new PayrollPeriodDto(cmd.Id.Value, code, cmd.Name.Trim(), cmd.Year, cmd.Month, cmd.AttendanceStartDate, cmd.AttendanceEndDate, cmd.PayDate, cmd.IsClosed);
    }

    public async Task<IReadOnlyList<PayrollRunDto>> HandleAsync(GetPayrollRunsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = (await lease.Connection.QueryAsync<PayrollRunQueryRow>(new CommandDefinition("""
            SELECT r.*, p.Code AS PeriodCode, p.Name AS PeriodName, p.PayDate, le.Name AS LegalEntityName
            FROM HrisPayrollRuns r
            INNER JOIN HrisPayrollPeriods p ON p.Id = r.PayrollPeriodId
            LEFT JOIN HrisLegalEntities le ON le.Id = r.LegalEntityId
            WHERE r.IsDeleted = 0
            ORDER BY r.CreatedAt DESC;
            """, cancellationToken: ct))).ToList();

        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);
        var instIds = rows.Where(r => r.ApprovalInstanceId.HasValue && r.ApprovalStatus == ApprovalStatus.Pending)
            .Select(r => r.ApprovalInstanceId!.Value).ToList();
        var canMap = await workflowService.ComputeCanApproveMapAsync(lease.Connection, null, actor, instIds, ct);

        return rows.Select(r => MapRunDto(r, r.ApprovalInstanceId.HasValue && canMap.GetValueOrDefault(r.ApprovalInstanceId.Value))).ToList();
    }

    public async Task<PayrollRunDetailDto> HandleAsync(GetPayrollRunDetailQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var runRow = await lease.Connection.QueryFirstOrDefaultAsync<PayrollRunQueryRow>(new CommandDefinition("""
            SELECT r.*, p.Code AS PeriodCode, p.Name AS PeriodName, p.PayDate, le.Name AS LegalEntityName
            FROM HrisPayrollRuns r
            INNER JOIN HrisPayrollPeriods p ON p.Id = r.PayrollPeriodId
            LEFT JOIN HrisLegalEntities le ON le.Id = r.LegalEntityId
            WHERE r.Id = @Id AND r.IsDeleted = 0;
            """, new { query.Id }, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll run not found.");

        var actor = await workflowService.GetCurrentActorAsync(lease.Connection, null, ct);
        var canAct = false;
        if (runRow.ApprovalInstanceId.HasValue && runRow.ApprovalStatus == ApprovalStatus.Pending)
        {
            var canMap = await workflowService.ComputeCanApproveMapAsync(lease.Connection, null, actor, [runRow.ApprovalInstanceId.Value], ct);
            canAct = canMap.GetValueOrDefault(runRow.ApprovalInstanceId.Value);
        }

        var items = (await lease.Connection.QueryAsync<HrisPayrollRunItem>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRunItems WHERE PayrollRunId = @RunId ORDER BY EmployeeNumber ASC;",
            new { RunId = query.Id }, cancellationToken: ct))).ToList();

        var lines = (await lease.Connection.QueryAsync<HrisPayrollRunItemLine>(new CommandDefinition("""
            SELECT l.* FROM HrisPayrollRunItemLines l
            INNER JOIN HrisPayrollRunItems i ON i.Id = l.PayrollRunItemId
            WHERE i.PayrollRunId = @RunId;
            """, new { RunId = query.Id }, cancellationToken: ct))).ToLookup(x => x.PayrollRunItemId);

        var adHocRows = await lease.Connection.QueryAsync<AdHocInputRow>(new CommandDefinition("""
            SELECT a.Id, a.PayrollRunId, a.EmployeeId, e.EmployeeNumber, e.FullName AS EmployeeName,
                   a.SalaryComponentId, c.Code AS ComponentCode, c.Name AS ComponentName, c.ComponentType, a.Amount, a.Notes
            FROM HrisPayrollRunAdHocInputs a
            INNER JOIN HrisEmployees e ON e.Id = a.EmployeeId
            INNER JOIN HrisSalaryComponents c ON c.Id = a.SalaryComponentId
            WHERE a.PayrollRunId = @RunId AND a.IsDeleted = 0
            ORDER BY e.EmployeeNumber ASC;
            """, new { RunId = query.Id }, cancellationToken: ct));
        var adHoc = adHocRows.Select(a => new AdHocInputDto(
            a.Id, a.PayrollRunId, a.EmployeeId, a.EmployeeNumber, a.EmployeeName,
            a.SalaryComponentId, a.ComponentCode, a.ComponentName, a.ComponentType, a.Amount, a.Notes)).ToList();

        var glRows = await lease.Connection.QueryAsync<HrisPayrollGlJournalLine>(new CommandDefinition(
            "SELECT * FROM HrisPayrollGlJournalLines WHERE PayrollRunId = @RunId ORDER BY EntryType DESC, CostCenterCode ASC, AccountCode ASC;",
            new { RunId = query.Id }, cancellationToken: ct));
        var glLines = glRows.Select(g => new PayrollGlJournalLineDto(
            g.Id, g.LegalEntityId, g.CostCenterCode, g.AccountCode, g.AccountName, g.EntryType, g.Amount, g.Description)).ToList();

        var totDebit = glLines.Where(g => g.EntryType == "Debit").Sum(g => g.Amount);
        var totCredit = glLines.Where(g => g.EntryType == "Credit").Sum(g => g.Amount);

        // Pre-Flight diagnostics & Variance vs previous locked run
        var period = await lease.Connection.QueryFirstAsync<HrisPayrollPeriod>(new CommandDefinition(
            "SELECT * FROM HrisPayrollPeriods WHERE Id = @Id;", new { Id = runRow.PayrollPeriodId }, cancellationToken: ct));

        var unlockedAttCount = await lease.Connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM HrisAttendanceDailySummaries
            WHERE WorkDate >= @Start AND WorkDate <= @End AND IsLockedForPayroll = 0;
            """, new { Start = period.AttendanceStartDate, End = period.AttendanceEndDate }, cancellationToken: ct));

        var unappliedRetroCount = await lease.Connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(1) FROM HrisAttendanceDeltaAdjustments
            WHERE AppliedToPayrollRunId IS NULL AND WorkDate < @Start;
            """, new { Start = period.AttendanceStartDate }, cancellationToken: ct));

        var prevNetPay = await lease.Connection.QueryFirstOrDefaultAsync<decimal?>(new CommandDefinition("""
            SELECT r.TotalNetPay
            FROM HrisPayrollRuns r
            INNER JOIN HrisPayrollPeriods p ON p.Id = r.PayrollPeriodId
            WHERE r.Id != @RunId AND r.RunType = @RunType AND r.RunStatus = 'Locked' AND r.IsDeleted = 0
              AND (p.[Year] < @Year OR (p.[Year] = @Year AND p.[Month] < @Month))
            ORDER BY p.[Year] DESC, p.[Month] DESC, r.LockedAtUtc DESC;
            """, new { RunId = runRow.Id, runRow.RunType, period.Year, period.Month }, cancellationToken: ct));

        decimal? variancePct = prevNetPay.HasValue && prevNetPay.Value > 0m && runRow.TotalNetPay > 0m
            ? Math.Round(((runRow.TotalNetPay - prevNetPay.Value) / prevNetPay.Value) * 100m, 2)
            : null;

        return new PayrollRunDetailDto(
            MapRunDto(runRow, canAct),
            items.Select(i => MapItemDto(i, lines[i.Id].ToList())).ToList(),
            adHoc,
            glLines,
            totDebit,
            totCredit,
            Math.Abs(totDebit - totCredit) < 0.01m,
            unlockedAttCount,
            unappliedRetroCount,
            prevNetPay,
            variancePct);
    }

    public async Task<PayrollRunDto> HandleAsync(CreatePayrollRunCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var period = await scope.Connection.QueryFirstOrDefaultAsync<HrisPayrollPeriod>(new CommandDefinition(
            "SELECT * FROM HrisPayrollPeriods WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.PayrollPeriodId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll period not found.");

        var runType = string.IsNullOrWhiteSpace(cmd.RunType) ? "Monthly" : cmd.RunType.Trim();

        // Guard duplicate active Monthly run for same period + legal entity
        if (runType.Equals("Monthly", StringComparison.OrdinalIgnoreCase))
        {
            var dupCount = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(1) FROM HrisPayrollRuns
                WHERE PayrollPeriodId = @PeriodId AND RunType = 'Monthly' AND RunStatus != 'Void' AND IsDeleted = 0
                  AND ((@LeId IS NULL AND LegalEntityId IS NULL) OR LegalEntityId = @LeId);
                """, new { PeriodId = cmd.PayrollPeriodId, LeId = cmd.LegalEntityId }, scope.Transaction, cancellationToken: ct));
            if (dupCount > 0)
                throw new ConflictException($"An active Monthly payroll run already exists for period '{period.Code}'. Void it first or create an OffCycle run.");
        }

        var seq = await scope.Connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM HrisPayrollRuns;", transaction: scope.Transaction, cancellationToken: ct)) + 1;
        var suffix = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
        var docNo = $"PAY-{period.Year:D4}{period.Month:D2}-{seq:D4}-{suffix}";
        var id = Guid.NewGuid();
        var now = DateTime.UtcNow;

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisPayrollRuns
                (Id, DocumentNumber, PayrollPeriodId, LegalEntityId, RunType, RunStatus, Notes,
                 ApprovalStatus, CurrentStepOrder, TotalSteps, CreatedAt, CreatedBy, IsDeleted)
            VALUES
                (@Id, @DocNo, @PeriodId, @LeId, @RunType, 'Draft', @Notes,
                 0, 0, 0, @Now, @Actor, 0);
            """,
            new
            {
                Id = id, DocNo = docNo, PeriodId = cmd.PayrollPeriodId, LeId = cmd.LegalEntityId,
                RunType = runType,
                Notes = cmd.Notes?.Trim(), Now = now, Actor = auditService.CurrentActor
            }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);

        var runs = await HandleAsync(new GetPayrollRunsQuery(), ct);
        return runs.First(r => r.Id == id);
    }

    public async Task<AdHocInputDto> HandleAsync(AddAdHocInputCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var run = await scope.Connection.QueryFirstOrDefaultAsync<HrisPayrollRun>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRuns WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.PayrollRunId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll run not found.");
        if (run.RunStatus is "Locked" or "Void")
            throw new ConflictException("Cannot modify ad-hoc inputs on a Locked or Void payroll run.");

        var id = Guid.NewGuid();
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO HrisPayrollRunAdHocInputs (Id, PayrollRunId, EmployeeId, SalaryComponentId, Amount, Notes, CreatedAt, CreatedBy, IsDeleted)
            VALUES (@Id, @RunId, @EmpId, @CompId, @Amount, @Notes, @Now, @Actor, 0);
            """,
            new { Id = id, RunId = cmd.PayrollRunId, EmpId = cmd.EmployeeId, CompId = cmd.SalaryComponentId, cmd.Amount, cmd.Notes, Now = DateTime.UtcNow, Actor = auditService.CurrentActor },
            scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);

        var detail = await HandleAsync(new GetPayrollRunDetailQuery(cmd.PayrollRunId), ct);
        return detail.AdHocInputs.First(a => a.Id == id);
    }

    public async Task<bool> HandleAsync(DeleteAdHocInputCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var runStatus = await scope.Connection.ExecuteScalarAsync<string?>(new CommandDefinition("""
            SELECT r.RunStatus
            FROM HrisPayrollRunAdHocInputs a
            INNER JOIN HrisPayrollRuns r ON r.Id = a.PayrollRunId
            WHERE a.Id = @Id AND a.IsDeleted = 0;
            """, new { Id = cmd.InputId }, scope.Transaction, cancellationToken: ct));
        if (runStatus is null)
            throw new NotFoundException("Ad-hoc payroll input not found.");
        if (runStatus is "Locked" or "Void")
            throw new ConflictException($"Cannot delete ad-hoc inputs on a '{runStatus}' payroll run.");

        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisPayrollRunAdHocInputs SET IsDeleted = 1, DeletedAt = @Now, DeletedBy = @Actor WHERE Id = @Id;",
            new { Id = cmd.InputId, Now = DateTime.UtcNow, Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));
        await scope.CommitAsync(ct);
        return true;
    }

    // =========================================================================
    // 5. Deterministic Payroll Calculation Engine (Full Fase 1 + 2 -> Fase 3)
    // =========================================================================
    public async Task<PayrollRunDetailDto> HandleAsync(CalculatePayrollRunCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var conn = scope.Connection;
        var tx = scope.Transaction;

        var run = await conn.QueryFirstOrDefaultAsync<HrisPayrollRun>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRuns WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.RunId }, tx, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll run not found.");
        if (run.RunStatus is "Locked" or "Void")
            throw new ConflictException($"Cannot recalculate payroll run in '{run.RunStatus}' status.");

        var period = await conn.QueryFirstAsync<HrisPayrollPeriod>(new CommandDefinition(
            "SELECT * FROM HrisPayrollPeriods WHERE Id = @Id;", new { Id = run.PayrollPeriodId }, tx, cancellationToken: ct));

        var (terCfg, p17Cfg, ptkpMap, bpjsCfg) = await LoadStatutoryConfigsAsync(conn, tx, period.PayDate, ct);
        var components = (await conn.QueryAsync<HrisSalaryComponent>(new CommandDefinition(
            "SELECT * FROM HrisSalaryComponents WHERE IsDeleted = 0;", transaction: tx, cancellationToken: ct)))
            .ToDictionary(c => c.Code, StringComparer.OrdinalIgnoreCase);
        var compById = components.Values.ToDictionary(c => c.Id);

        // Clear previous calculated snapshots
        await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM HrisPayrollRunItems WHERE PayrollRunId = @RunId;", new { RunId = run.Id }, tx, cancellationToken: ct));
        await conn.ExecuteAsync(new CommandDefinition(
            "DELETE FROM HrisPayrollGlJournalLines WHERE PayrollRunId = @RunId;", new { RunId = run.Id }, tx, cancellationToken: ct));

        var employees = (await conn.QueryAsync<PayrollEmployeeCtx>(new CommandDefinition("""
            SELECT e.Id AS EmployeeId, e.EmployeeNumber, e.FullName AS EmployeeName, e.PtkpStatus, e.TaxId,
                   e.BankName, e.BankAccountNumber, e.BankAccountHolder, e.JoinDate, e.ResignDate, e.EmploymentStatus,
                   a.LegalEntityId, le.Name AS LegalEntityName, ou.Name AS OrgUnitName, ou.CostCenterCode, jp.Title AS JobPositionTitle
            FROM HrisEmployees e
            LEFT JOIN HrisEmployeeAssignments a ON a.EmployeeId = e.Id AND a.IsDeleted = 0 AND a.EffectiveTo IS NULL
            LEFT JOIN HrisLegalEntities le ON le.Id = a.LegalEntityId
            LEFT JOIN HrisOrgUnits ou ON ou.Id = a.OrgUnitId
            LEFT JOIN HrisJobPositions jp ON jp.Id = a.JobPositionId
            WHERE e.IsDeleted = 0
              AND e.EmploymentStatus IN ('Active', 'Probation', 'Resigned')
              AND (@LeId IS NULL OR a.LegalEntityId = @LeId)
            ORDER BY e.EmployeeNumber ASC;
            """, new { LeId = run.LegalEntityId }, tx, cancellationToken: ct))).ToList();

        var adHocByEmp = (await conn.QueryAsync<HrisPayrollRunAdHocInput>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRunAdHocInputs WHERE PayrollRunId = @RunId AND IsDeleted = 0;",
            new { RunId = run.Id }, tx, cancellationToken: ct))).ToLookup(x => x.EmployeeId);

        var periodYm = $"{period.Year:D4}-{period.Month:D2}";
        var recurringByEmp = (await conn.QueryAsync<HrisEmployeeRecurringAdjustment>(new CommandDefinition("""
            SELECT * FROM HrisEmployeeRecurringAdjustments
            WHERE IsDeleted = 0 AND IsActive = 1
              AND StartYearMonth <= @Ym
              AND (EndYearMonth IS NULL OR EndYearMonth >= @Ym)
              AND (RemainingInstallments IS NULL OR RemainingInstallments > 0);
            """, new { Ym = periodYm }, tx, cancellationToken: ct))).ToLookup(x => x.EmployeeId);

        var workDaysInPeriod = CountWeekdays(period.AttendanceStartDate, period.AttendanceEndDate);
        if (workDaysInPeriod <= 0) workDaysInPeriod = 22;

        decimal totGross = 0m, totDed = 0m, totTax = 0m, totEmployer = 0m, totNet = 0m;
        int empCount = 0;

        // GL aggregation buckets: (LegalEntityId, CostCenter, AccountCode, AccountName, EntryType) -> Amount
        var glBuckets = new Dictionary<(Guid? LeId, string Cc, string Acct, string Name, string Type), decimal>();
        void AddGl(Guid? leId, string? cc, string acct, string name, string entryType, decimal amount)
        {
            if (amount <= 0m) return;
            var key = (leId, string.IsNullOrWhiteSpace(cc) ? "GENERAL" : cc, acct, name, entryType);
            glBuckets[key] = glBuckets.GetValueOrDefault(key) + amount;
        }

        foreach (var emp in employees)
        {
            // Skip employees who resigned before the period or joined after the period
            if (emp.ResignDate.HasValue && emp.ResignDate.Value < period.AttendanceStartDate)
                continue;
            if (emp.JoinDate > period.AttendanceEndDate)
                continue;

            // Load all overlapping SCD-2 compensation records for split-period proration
            var overlappingComps = (await conn.QueryAsync<HrisEmployeeCompensation>(new CommandDefinition("""
                SELECT * FROM HrisEmployeeCompensations
                WHERE EmployeeId = @EmpId AND IsDeleted = 0 AND EffectiveFrom <= @EndDate
                  AND (EffectiveTo IS NULL OR EffectiveTo >= @StartDate)
                ORDER BY EffectiveFrom ASC;
                """, new { EmpId = emp.EmployeeId, StartDate = period.AttendanceStartDate, EndDate = period.AttendanceEndDate }, tx, cancellationToken: ct))).ToList();

            if (overlappingComps.Count == 0) continue;
            var comp = overlappingComps.Last(); // latest effective settings (TaxMode, BPJS flags, JKK)

            var compIds = overlappingComps.Select(c => c.Id).ToArray();
            var allCompLines = (await conn.QueryAsync<(Guid CompensationId, Guid SalaryComponentId, decimal Amount, string? CustomFormulaOverride)>(
                new CommandDefinition("SELECT CompensationId, SalaryComponentId, Amount, CustomFormulaOverride FROM HrisEmployeeCompensationLines WHERE CompensationId IN @CompIds;",
                    new { CompIds = compIds }, tx, cancellationToken: ct))).ToLookup(x => x.CompensationId);
            var compLines = allCompLines[comp.Id].ToList();

            // Attendance & Delta data from Phase 2
            var dailyRows = (await conn.QueryAsync<HrisAttendanceDailySummary>(new CommandDefinition("""
                SELECT * FROM HrisAttendanceDailySummaries
                WHERE EmployeeId = @EmpId AND WorkDate >= @StartDate AND WorkDate <= @EndDate;
                """, new { EmpId = emp.EmployeeId, StartDate = period.AttendanceStartDate, EndDate = period.AttendanceEndDate }, tx, cancellationToken: ct))).ToList();

            var attDays = dailyRows.Count(d => d.AttendanceStatus is "Present" or "Late" or "HalfDay");
            var absDays = dailyRows.Count(d => d.AttendanceStatus == "Absent");
            var lateMins = dailyRows.Sum(d => d.LateMinutes);
            var otIndex = dailyRows.Sum(d => d.OvertimeIndexUnits);
            var otMeals = dailyRows.Count(d => d.OvertimeMealAllowanceEligible);

            // Overlapping Unpaid Leave across cut-off boundaries (exact weekday intersection)
            var unpaidLeaves = (await conn.QueryAsync<(DateOnly StartDate, DateOnly EndDate, bool IsHalfDay, decimal TotalDays)>(new CommandDefinition("""
                SELECT r.StartDate, r.EndDate, r.IsHalfDay, r.TotalDays
                FROM HrisLeaveRequests r
                INNER JOIN HrisLeaveTypes t ON t.Id = r.LeaveTypeId
                WHERE r.EmployeeId = @EmpId AND t.IsPaid = 0 AND r.ApprovalStatus = @Approved AND r.IsDeleted = 0
                  AND r.StartDate <= @EndDate AND r.EndDate >= @StartDate;
                """, new { EmpId = emp.EmployeeId, Approved = (int)ApprovalStatus.Approved, StartDate = period.AttendanceStartDate, EndDate = period.AttendanceEndDate }, tx, cancellationToken: ct))).ToList();

            decimal unpaidDays = 0m;
            foreach (var ul in unpaidLeaves)
            {
                if (ul.IsHalfDay)
                {
                    unpaidDays += 0.5m;
                }
                else
                {
                    var overlapStart = ul.StartDate > period.AttendanceStartDate ? ul.StartDate : period.AttendanceStartDate;
                    var overlapEnd = ul.EndDate < period.AttendanceEndDate ? ul.EndDate : period.AttendanceEndDate;
                    unpaidDays += CountWeekdays(overlapStart, overlapEnd);
                }
            }

            var unappliedDeltas = run.RunType == "Monthly"
                ? (await conn.QueryAsync<HrisAttendanceDeltaAdjustment>(new CommandDefinition("""
                    SELECT * FROM HrisAttendanceDeltaAdjustments
                    WHERE EmployeeId = @EmpId AND AppliedToPayrollRunId IS NULL AND WorkDate < @StartDate;
                    """, new { EmpId = emp.EmployeeId, StartDate = period.AttendanceStartDate }, tx, cancellationToken: ct))).ToList()
                : [];

            var retroOtIdx = unappliedDeltas.Sum(d => d.DeltaOvertimeIndexUnits);
            var retroWorkedMin = unappliedDeltas.Sum(d => d.DeltaWorkedMinutes);

            // Active employment window inside period (handles BOTH mid-month Join AND mid-month Resign!)
            var activeStart = emp.JoinDate > period.AttendanceStartDate ? emp.JoinDate : period.AttendanceStartDate;
            var activeEnd = emp.ResignDate.HasValue && emp.ResignDate.Value < period.AttendanceEndDate
                ? emp.ResignDate.Value
                : period.AttendanceEndDate;
            var activeWorkDays = activeEnd >= activeStart ? CountWeekdays(activeStart, activeEnd) : 0;
            decimal prorate = activeWorkDays >= workDaysInPeriod ? 1m : Math.Round((decimal)activeWorkDays / workDaysInPeriod, 4);

            var tenureMonths = Math.Max(0, ((period.Year - emp.JoinDate.Year) * 12) + (period.Month - emp.JoinDate.Month));
            var itemLines = new List<HrisPayrollRunItemLine>();
            var itemId = Guid.NewGuid();

            decimal basicSalary = 0m, fixedAllowances = 0m, variableEarnings = 0m, otPay = 0m, retroPay = 0m, otherDeductions = 0m;
            decimal bpjsBaseWage = 0m, taxableEarnings = 0m;
            var processedCompCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Base salary & fixed components (with SCD-2 mid-period split-proration!)
            if (run.RunType == "Monthly")
            {
                var compTotals = new Dictionary<Guid, (decimal Amount, decimal FullBase, string? OverrideFormula, string? Note)>();
                foreach (var seg in overlappingComps)
                {
                    var segStart = seg.EffectiveFrom > activeStart ? seg.EffectiveFrom : activeStart;
                    var segEnd = seg.EffectiveTo.HasValue && seg.EffectiveTo.Value < activeEnd ? seg.EffectiveTo.Value : activeEnd;
                    if (segEnd < segStart) continue;
                    var segDays = CountWeekdays(segStart, segEnd);
                    var segWeight = overlappingComps.Count == 1 ? prorate : Math.Round((decimal)segDays / workDaysInPeriod, 4);

                    foreach (var cl in allCompLines[seg.Id])
                    {
                        if (!compById.TryGetValue(cl.SalaryComponentId, out var def) || def.ComponentType != "Earning") continue;
                        var segAmt = def.IsProrated
                            ? Math.Round(cl.Amount * segWeight, 0, MidpointRounding.AwayFromZero)
                            : (seg.Id == comp.Id ? cl.Amount : 0m);
                        var prev = compTotals.GetValueOrDefault(cl.SalaryComponentId);
                        var note = overlappingComps.Count > 1
                            ? "Split-period revision"
                            : (prorate < 1m && def.IsProrated ? $"Prorated {prorate:P1}" : null);
                        compTotals[cl.SalaryComponentId] = (prev.Amount + segAmt, seg.Id == comp.Id ? cl.Amount : prev.FullBase, cl.CustomFormulaOverride ?? prev.OverrideFormula, note);
                    }
                }

                // Pass 1: FixedAmount components
                foreach (var (compDefId, entry) in compTotals)
                {
                    var def = compById[compDefId];
                    if (def.CalculationType is "Formula" or "PercentageOfBase" || !string.IsNullOrWhiteSpace(entry.OverrideFormula)) continue;
                    processedCompCodes.Add(def.Code);
                    if (def.Code == "BASIC") basicSalary += entry.Amount;
                    else if (def.IsFixedWage) fixedAllowances += entry.Amount;
                    else variableEarnings += entry.Amount;
                    if (def.IsBpjsBase) bpjsBaseWage += entry.FullBase;
                    if (def.IsTaxablePph21) taxableEarnings += entry.Amount;

                    itemLines.Add(MakeLine(itemId, def, entry.Amount, entry.Note));
                }

                // Pass 2: PercentageOfBase & per-employee CustomFormulaOverride
                var prelimVars = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                {
                    ["BASIC_SALARY"] = basicSalary, ["FIXED_ALLOWANCES"] = fixedAllowances, ["FIXED_WAGE"] = basicSalary + fixedAllowances,
                    ["WORK_DAYS_IN_PERIOD"] = workDaysInPeriod, ["ATTENDANCE_DAYS"] = attDays, ["LATE_MINUTES"] = lateMins,
                    ["ABSENT_DAYS"] = absDays, ["UNPAID_LEAVE_DAYS"] = unpaidDays, ["OT_INDEX_UNITS"] = otIndex,
                    ["OT_MEAL_COUNT"] = otMeals, ["RETRO_OT_INDEX_UNITS"] = retroOtIdx, ["RETRO_WORKED_MINUTES"] = retroWorkedMin,
                    ["TENURE_MONTHS"] = tenureMonths, ["PRORATE_FACTOR"] = prorate
                };
                foreach (var (compDefId, entry) in compTotals)
                {
                    var def = compById[compDefId];
                    if (processedCompCodes.Contains(def.Code)) continue;
                    processedCompCodes.Add(def.Code);

                    decimal amt = 0m;
                    if (!string.IsNullOrWhiteSpace(entry.OverrideFormula))
                        amt = Math.Round(SafeFormulaEvaluator.Evaluate(entry.OverrideFormula, prelimVars), 0, MidpointRounding.AwayFromZero);
                    else if (def.CalculationType == "PercentageOfBase")
                        amt = Math.Round(basicSalary * (entry.FullBase / 100m) * (def.IsProrated ? prorate : 1m), 0, MidpointRounding.AwayFromZero);
                    else if (!string.IsNullOrWhiteSpace(def.FormulaExpression))
                        amt = Math.Round(SafeFormulaEvaluator.Evaluate(def.FormulaExpression, prelimVars), 0, MidpointRounding.AwayFromZero);

                    if (amt == 0m) continue;
                    if (def.IsFixedWage) fixedAllowances += amt; else variableEarnings += amt;
                    if (def.IsBpjsBase) bpjsBaseWage += amt;
                    if (def.IsTaxablePph21) taxableEarnings += amt;
                    itemLines.Add(MakeLine(itemId, def, amt, "Formula/Pct"));
                }
            }
            else if (run.RunType == "THR")
            {
                var fullFixed = compLines.Where(cl => compById.TryGetValue(cl.SalaryComponentId, out var d) && d.IsFixedWage).Sum(cl => cl.Amount);
                var thrAmt = tenureMonths >= 12 ? fullFixed : (tenureMonths >= 1 ? Math.Round(fullFixed * (tenureMonths / 12m), 0, MidpointRounding.AwayFromZero) : 0m);
                if (components.TryGetValue("THR", out var thrDef) && thrAmt > 0)
                {
                    variableEarnings += thrAmt;
                    taxableEarnings += thrAmt;
                    itemLines.Add(MakeLine(itemId, thrDef, thrAmt, $"Tenure {tenureMonths}m"));
                }
            }
            else if (run.RunType == "SeverancePkwt")
            {
                var contract = await conn.QueryFirstOrDefaultAsync<HrisEmployeeContract>(new CommandDefinition("""
                    SELECT * FROM HrisEmployeeContracts
                    WHERE EmployeeId = @EmpId AND ContractType = 'PKWT' AND IsDeleted = 0
                    ORDER BY StartDate DESC;
                    """, new { EmpId = emp.EmployeeId }, tx, cancellationToken: ct));
                if (contract is null) continue;
                var endRef = contract.EndDate ?? period.AttendanceEndDate;
                var durMonths = Math.Max(1, ((endRef.Year - contract.StartDate.Year) * 12) + (endRef.Month - contract.StartDate.Month));
                var fullFixed = compLines.Where(cl => compById.TryGetValue(cl.SalaryComponentId, out var d) && d.IsFixedWage).Sum(cl => cl.Amount);
                var compAmt = Math.Round(fullFixed * (durMonths / 12m), 0, MidpointRounding.AwayFromZero);
                if (components.TryGetValue("PKWT_COMP", out var pkwtDef) && compAmt > 0)
                {
                    variableEarnings += compAmt;
                    taxableEarnings += compAmt;
                    itemLines.Add(MakeLine(itemId, pkwtDef, compAmt, $"PKWT {durMonths}m"));
                }
            }

            var fixedWage = basicSalary + fixedAllowances;
            var vars = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                ["BASIC_SALARY"] = basicSalary,
                ["FIXED_ALLOWANCES"] = fixedAllowances,
                ["FIXED_WAGE"] = fixedWage,
                ["WORK_DAYS_IN_PERIOD"] = workDaysInPeriod,
                ["ATTENDANCE_DAYS"] = attDays,
                ["LATE_MINUTES"] = lateMins,
                ["ABSENT_DAYS"] = absDays,
                ["UNPAID_LEAVE_DAYS"] = unpaidDays,
                ["OT_INDEX_UNITS"] = otIndex,
                ["OT_MEAL_COUNT"] = otMeals,
                ["RETRO_OT_INDEX_UNITS"] = retroOtIdx,
                ["RETRO_WORKED_MINUTES"] = retroWorkedMin,
                ["TENURE_MONTHS"] = tenureMonths,
                ["PRORATE_FACTOR"] = prorate
            };

            if (run.RunType == "Monthly")
            {
                // Formula-driven overtime pay (1/173 * Fixed Wage * OT Index Units)
                if (otIndex > 0 && components.TryGetValue("OT_PAY", out var otDef))
                {
                    processedCompCodes.Add("OT_PAY");
                    var expr = !string.IsNullOrWhiteSpace(otDef.FormulaExpression) ? otDef.FormulaExpression : "ROUND(FIXED_WAGE / 173 * OT_INDEX_UNITS, 0)";
                    var amt = Math.Round(SafeFormulaEvaluator.Evaluate(expr, vars), 0, MidpointRounding.AwayFromZero);
                    if (amt > 0)
                    {
                        otPay += amt;
                        if (otDef.IsTaxablePph21) taxableEarnings += amt;
                        itemLines.Add(MakeLine(itemId, otDef, amt, $"{otIndex:0.##} index units"));
                    }
                }

                // Auto-evaluate ALL other active Formula components (e.g., OT_MEAL & custom HR formulas!)
                foreach (var fDef in components.Values.Where(c =>
                    c.IsActive &&
                    c.CalculationType.Equals("Formula", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(c.FormulaExpression) &&
                    !processedCompCodes.Contains(c.Code) &&
                    !c.Code.Equals("OT_PAY", StringComparison.OrdinalIgnoreCase)))
                {
                    var amt = Math.Round(SafeFormulaEvaluator.Evaluate(fDef.FormulaExpression!, vars), 0, MidpointRounding.AwayFromZero);
                    if (amt <= 0m) continue;
                    processedCompCodes.Add(fDef.Code);
                    if (fDef.ComponentType == "Deduction")
                    {
                        otherDeductions += amt;
                        if (fDef.IsTaxablePph21) taxableEarnings = Math.Max(0m, taxableEarnings - amt);
                    }
                    else
                    {
                        variableEarnings += amt;
                        if (fDef.IsTaxablePph21) taxableEarnings += amt;
                    }
                    itemLines.Add(MakeLine(itemId, fDef, amt, "Auto formula"));
                }

                // Retroactive delta from locked Phase 2 attendance edits
                if (retroOtIdx != 0 && components.TryGetValue("RETRO_DELTA", out var retroDef))
                {
                    var rAmt = Math.Round((fixedWage / 173m) * retroOtIdx, 0, MidpointRounding.AwayFromZero);
                    if (rAmt != 0)
                    {
                        retroPay += rAmt;
                        if (retroDef.IsTaxablePph21) taxableEarnings += rAmt;
                        itemLines.Add(MakeLine(itemId, retroDef, rAmt, $"{unappliedDeltas.Count} delta(s)"));
                    }
                }

                // Unpaid leave deduction
                if (unpaidDays > 0 && components.TryGetValue("DED_UNPAID", out var unpaidDef))
                {
                    var dAmt = Math.Round((fixedWage / workDaysInPeriod) * unpaidDays, 0, MidpointRounding.AwayFromZero);
                    if (dAmt > 0)
                    {
                        otherDeductions += dAmt;
                        if (unpaidDef.IsTaxablePph21) taxableEarnings = Math.Max(0m, taxableEarnings - dAmt);
                        itemLines.Add(MakeLine(itemId, unpaidDef, dAmt, $"{unpaidDays:0.#} unpaid day(s)"));
                    }
                }

                // Recurring adjustments
                foreach (var rec in recurringByEmp[emp.EmployeeId])
                {
                    if (!compById.TryGetValue(rec.SalaryComponentId, out var def)) continue;
                    if (def.ComponentType == "Deduction") otherDeductions += rec.Amount;
                    else
                    {
                        variableEarnings += rec.Amount;
                        if (def.IsTaxablePph21) taxableEarnings += rec.Amount;
                    }
                    itemLines.Add(MakeLine(itemId, def, rec.Amount, rec.Notes ?? "Recurring"));
                }
            }

            // Ad-hoc one-off inputs for this run
            foreach (var ah in adHocByEmp[emp.EmployeeId])
            {
                if (!compById.TryGetValue(ah.SalaryComponentId, out var def)) continue;
                if (def.ComponentType == "Deduction") otherDeductions += ah.Amount;
                else
                {
                    variableEarnings += ah.Amount;
                    if (def.IsTaxablePph21) taxableEarnings += ah.Amount;
                }
                itemLines.Add(MakeLine(itemId, def, ah.Amount, ah.Notes ?? "Ad-hoc"));
            }

            // BPJS (only on Monthly run)
            var bpjs = run.RunType == "Monthly"
                ? bpjsService.Calculate(bpjsCfg, bpjsBaseWage, comp.JkkRiskGroup, comp.ParticipatesBpjsKesehatan, comp.ParticipatesBpjsJht, comp.ParticipatesBpjsJp)
                : new BpjsResult(0, 0, 0, 0, 0, 0, 0, 0);

            // PMK 168/2023: Aggregate prior Locked runs in SAME month for TER (e.g., Monthly + THR/OffCycle)
            var sameMonthPrior = await conn.QueryFirstOrDefaultAsync<(decimal PriorGross, decimal PriorTax)>(new CommandDefinition("""
                SELECT COALESCE(SUM(CASE WHEN i.TaxableGross > 0 THEN i.TaxableGross ELSE i.GrossEarnings + i.BpjsKesEmployer + i.BpjsJkkEmployer + i.BpjsJkmEmployer END), 0) AS PriorGross,
                       COALESCE(SUM(i.Pph21Amount), 0) AS PriorTax
                FROM HrisPayrollRunItems i
                INNER JOIN HrisPayrollRuns r ON r.Id = i.PayrollRunId
                INNER JOIN HrisPayrollPeriods p ON p.Id = r.PayrollPeriodId
                WHERE i.EmployeeId = @EmpId AND r.RunStatus = 'Locked' AND r.IsDeleted = 0
                  AND r.Id != @RunId AND p.[Year] = @Year AND p.[Month] = @Month;
                """, new { EmpId = emp.EmployeeId, RunId = run.Id, period.Year, period.Month }, tx, cancellationToken: ct));

            // YTD Locked history for December / Resign Pasal 17 reconciliation (includes same-month prior locked runs!)
            var ytd = await conn.QueryFirstOrDefaultAsync<(decimal YtdGross, decimal YtdTax, decimal YtdJhtJp)>(new CommandDefinition("""
                SELECT COALESCE(SUM(CASE WHEN i.TaxableGross > 0 THEN i.TaxableGross ELSE i.GrossEarnings + i.BpjsKesEmployer + i.BpjsJkkEmployer + i.BpjsJkmEmployer END), 0) AS YtdGross,
                       COALESCE(SUM(i.Pph21Amount), 0) AS YtdTax,
                       COALESCE(SUM(i.BpjsJhtEmployee + i.BpjsJpEmployee), 0) AS YtdJhtJp
                FROM HrisPayrollRunItems i
                INNER JOIN HrisPayrollRuns r ON r.Id = i.PayrollRunId
                INNER JOIN HrisPayrollPeriods p ON p.Id = r.PayrollPeriodId
                WHERE i.EmployeeId = @EmpId AND r.RunStatus = 'Locked' AND r.IsDeleted = 0
                  AND r.Id != @RunId AND p.[Year] = @Year AND p.[Month] <= @Month;
                """, new { EmpId = emp.EmployeeId, RunId = run.Id, period.Year, period.Month }, tx, cancellationToken: ct));

            var isFinalPeriod = run.RunType == "Monthly" && (period.Month == 12 || (emp.ResignDate.HasValue && emp.ResignDate.Value >= period.AttendanceStartDate && emp.ResignDate.Value <= period.AttendanceEndDate));
            var monthsWorked = Math.Clamp(period.Month - (emp.JoinDate.Year == period.Year ? emp.JoinDate.Month - 1 : 0), 1, 12);

            var baseTaxableGross = taxableEarnings + bpjs.TaxableEmployerAdditions;
            var tax = pph21Service.Calculate(
                terCfg, p17Cfg, ptkpMap, emp.PtkpStatus ?? "TK/0", comp.TaxCalculationMethod, baseTaxableGross,
                isFinalPeriod, monthsWorked, ytd.YtdGross, ytd.YtdJhtJp, bpjs.JhtEmployee + bpjs.JpEmployee, ytd.YtdTax,
                sameMonthPrior.PriorGross, sameMonthPrior.PriorTax);

            if (tax.TaxAllowanceGrossUp > 0 && components.TryGetValue("TAX_ALW_GROSSUP", out var guDef))
                itemLines.Add(MakeLine(itemId, guDef, tax.TaxAllowanceGrossUp, "Gross-Up Allowance"));

            AddSysLine(itemLines, itemId, components, "BPJS_KES_EMP", bpjs.KesEmployee);
            AddSysLine(itemLines, itemId, components, "BPJS_JHT_EMP", bpjs.JhtEmployee);
            AddSysLine(itemLines, itemId, components, "BPJS_JP_EMP", bpjs.JpEmployee);
            AddSysLine(itemLines, itemId, components, "PPH21", tax.Pph21Amount, tax.TraceSummary);
            AddSysLine(itemLines, itemId, components, "BPJS_KES_ER", bpjs.KesEmployer);
            AddSysLine(itemLines, itemId, components, "BPJS_JKK_ER", bpjs.JkkEmployer);
            AddSysLine(itemLines, itemId, components, "BPJS_JKM_ER", bpjs.JkmEmployer);
            AddSysLine(itemLines, itemId, components, "BPJS_JHT_ER", bpjs.JhtEmployer);
            AddSysLine(itemLines, itemId, components, "BPJS_JP_ER", bpjs.JpEmployer);

            var grossEarnings = basicSalary + fixedAllowances + variableEarnings + otPay + retroPay + tax.TaxAllowanceGrossUp;
            var isNetTaxMode = comp.TaxCalculationMethod.Equals("Net", StringComparison.OrdinalIgnoreCase);
            var taxDeductedFromEmployee = isNetTaxMode ? 0m : tax.Pph21Amount;
            var totalDeductions = bpjs.TotalEmployee + taxDeductedFromEmployee + otherDeductions;
            var netPay = grossEarnings - totalDeductions;

            var runItem = new HrisPayrollRunItem
            {
                Id = itemId, PayrollRunId = run.Id, EmployeeId = emp.EmployeeId,
                EmployeeNumber = emp.EmployeeNumber, EmployeeName = emp.EmployeeName,
                LegalEntityName = emp.LegalEntityName, OrgUnitName = emp.OrgUnitName,
                CostCenterCode = emp.CostCenterCode, JobPositionTitle = emp.JobPositionTitle,
                PtkpStatus = emp.PtkpStatus ?? "TK/0", TaxId = emp.TaxId,
                BankName = emp.BankName, BankAccountNumber = emp.BankAccountNumber, BankAccountHolder = emp.BankAccountHolder,
                TaxCalculationMethod = comp.TaxCalculationMethod, TerCategory = tax.TerCategory, TerRatePercent = tax.TerRatePercent,
                ProrateFactor = prorate, AttendanceDays = attDays, AbsentDays = absDays, UnpaidLeaveDays = unpaidDays,
                LateMinutes = lateMins, OvertimeIndexUnits = otIndex, OvertimeMealCount = otMeals, RetroDeltaCount = unappliedDeltas.Count,
                BasicSalary = basicSalary, FixedAllowances = fixedAllowances, VariableEarnings = variableEarnings,
                OvertimePay = otPay, RetroPay = retroPay, TaxAllowanceGrossUp = tax.TaxAllowanceGrossUp, TaxableGross = tax.TaxableGross, GrossEarnings = grossEarnings,
                BpjsKesEmployee = bpjs.KesEmployee, BpjsJhtEmployee = bpjs.JhtEmployee, BpjsJpEmployee = bpjs.JpEmployee,
                Pph21Amount = tax.Pph21Amount, OtherDeductions = otherDeductions, TotalDeductions = totalDeductions,
                BpjsKesEmployer = bpjs.KesEmployer, BpjsJkkEmployer = bpjs.JkkEmployer, BpjsJkmEmployer = bpjs.JkmEmployer,
                BpjsJhtEmployer = bpjs.JhtEmployer, BpjsJpEmployer = bpjs.JpEmployer,
                TotalEmployerContributions = bpjs.TotalEmployer, NetPay = netPay,
                YtdGrossBefore = ytd.YtdGross, YtdPph21Before = ytd.YtdTax,
                CalculationTraceJson = JsonSerializer.Serialize(new { tax.TraceSummary, isFinalPeriod, monthsWorked, workDaysInPeriod, prorate, sameMonthPrior.PriorGross, sameMonthPrior.PriorTax })
            };

            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisPayrollRunItems
                    (Id, PayrollRunId, EmployeeId, EmployeeNumber, EmployeeName, LegalEntityName, OrgUnitName, CostCenterCode,
                     JobPositionTitle, PtkpStatus, TaxId, BankName, BankAccountNumber, BankAccountHolder, TaxCalculationMethod,
                     TerCategory, TerRatePercent, ProrateFactor, AttendanceDays, AbsentDays, UnpaidLeaveDays, LateMinutes,
                     OvertimeIndexUnits, OvertimeMealCount, RetroDeltaCount, BasicSalary, FixedAllowances, VariableEarnings,
                     OvertimePay, RetroPay, TaxAllowanceGrossUp, TaxableGross, GrossEarnings, BpjsKesEmployee, BpjsJhtEmployee, BpjsJpEmployee,
                     Pph21Amount, OtherDeductions, TotalDeductions, BpjsKesEmployer, BpjsJkkEmployer, BpjsJkmEmployer,
                     BpjsJhtEmployer, BpjsJpEmployer, TotalEmployerContributions, NetPay, YtdGrossBefore, YtdPph21Before, CalculationTraceJson)
                VALUES
                    (@Id, @PayrollRunId, @EmployeeId, @EmployeeNumber, @EmployeeName, @LegalEntityName, @OrgUnitName, @CostCenterCode,
                     @JobPositionTitle, @PtkpStatus, @TaxId, @BankName, @BankAccountNumber, @BankAccountHolder, @TaxCalculationMethod,
                     @TerCategory, @TerRatePercent, @ProrateFactor, @AttendanceDays, @AbsentDays, @UnpaidLeaveDays, @LateMinutes,
                     @OvertimeIndexUnits, @OvertimeMealCount, @RetroDeltaCount, @BasicSalary, @FixedAllowances, @VariableEarnings,
                     @OvertimePay, @RetroPay, @TaxAllowanceGrossUp, @TaxableGross, @GrossEarnings, @BpjsKesEmployee, @BpjsJhtEmployee, @BpjsJpEmployee,
                     @Pph21Amount, @OtherDeductions, @TotalDeductions, @BpjsKesEmployer, @BpjsJkkEmployer, @BpjsJkmEmployer,
                     @BpjsJhtEmployer, @BpjsJpEmployer, @TotalEmployerContributions, @NetPay, @YtdGrossBefore, @YtdPph21Before, @CalculationTraceJson);
                """, runItem, tx, cancellationToken: ct));

            foreach (var ln in itemLines)
            {
                await conn.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO HrisPayrollRunItemLines
                        (Id, PayrollRunItemId, SalaryComponentId, ComponentCode, ComponentName, ComponentType, Amount, IsTaxablePph21, GlAccountDebit, GlAccountCredit, FormulaNote)
                    VALUES
                        (@Id, @PayrollRunItemId, @SalaryComponentId, @ComponentCode, @ComponentName, @ComponentType, @Amount, @IsTaxablePph21, @GlAccountDebit, @GlAccountCredit, @FormulaNote);
                    """, ln, tx, cancellationToken: ct));
            }

            // Balanced COA-Driven GL Journal Entries per Cost Center:
            // 1) Earnings debited to each component's configured GL Debit COA (e.g. 6100 Salary, 6110 OT, 6130 Bonus, 6140 THR, 6160 GrossUp)
            foreach (var ln in itemLines.Where(l => l.ComponentType is "Earning" or "BenefitInKind"))
            {
                var drAcct = string.IsNullOrWhiteSpace(ln.GlAccountDebit) ? "6100" : ln.GlAccountDebit;
                if (ln.Amount >= 0m)
                    AddGl(emp.LegalEntityId, emp.CostCenterCode, drAcct, ResolveGlAccountName(drAcct, ln.ComponentName), "Debit", ln.Amount);
                else
                    AddGl(emp.LegalEntityId, emp.CostCenterCode, drAcct, ResolveGlAccountName(drAcct, ln.ComponentName), "Credit", Math.Abs(ln.Amount));
            }

            // 2) Employer BPJS Expense (Debit) + Combined BPJS Payable (Credit)
            AddGl(emp.LegalEntityId, emp.CostCenterCode, "6120", "BPJS Employer Expense", "Debit", bpjs.TotalEmployer);
            AddGl(emp.LegalEntityId, emp.CostCenterCode, "2130", "BPJS Payable", "Credit", bpjs.TotalEmployee + bpjs.TotalEmployer);

            // 3) PPh 21 Accounting — handles Gross, Gross-Up, Net (Company-Borne), AND Negative December Refund!
            if (isNetTaxMode)
            {
                if (tax.Pph21Amount > 0m)
                {
                    AddGl(emp.LegalEntityId, emp.CostCenterCode, "6165", "PPh 21 Borne by Company", "Debit", tax.Pph21Amount);
                    AddGl(emp.LegalEntityId, emp.CostCenterCode, "2120", "PPh 21 Tax Payable", "Credit", tax.Pph21Amount);
                }
                else if (tax.Pph21Amount < 0m)
                {
                    AddGl(emp.LegalEntityId, emp.CostCenterCode, "2120", "PPh 21 Tax Payable", "Debit", Math.Abs(tax.Pph21Amount));
                    AddGl(emp.LegalEntityId, emp.CostCenterCode, "6165", "PPh 21 Borne by Company", "Credit", Math.Abs(tax.Pph21Amount));
                }
            }
            else
            {
                if (tax.Pph21Amount > 0m)
                    AddGl(emp.LegalEntityId, emp.CostCenterCode, "2120", "PPh 21 Tax Payable", "Credit", tax.Pph21Amount);
                else if (tax.Pph21Amount < 0m)
                    AddGl(emp.LegalEntityId, emp.CostCenterCode, "2120", "PPh 21 Tax Payable", "Debit", Math.Abs(tax.Pph21Amount));
            }

            // 4) Other Deductions credited to each component's configured GL Credit COA (e.g. 1150 Loan Receivable, 6100 Unpaid Leave offset)
            foreach (var ln in itemLines.Where(l =>
                l.ComponentType == "Deduction" &&
                l.ComponentCode is not ("BPJS_KES_EMP" or "BPJS_JHT_EMP" or "BPJS_JP_EMP" or "PPH21")))
            {
                var crAcct = string.IsNullOrWhiteSpace(ln.GlAccountCredit) ? "2140" : ln.GlAccountCredit;
                AddGl(emp.LegalEntityId, emp.CostCenterCode, crAcct, ResolveGlAccountName(crAcct, ln.ComponentName), "Credit", ln.Amount);
            }

            // 5) Net Salaries Payable (Credit, or Debit if negative net edge case)
            if (netPay >= 0m)
                AddGl(emp.LegalEntityId, emp.CostCenterCode, "2110", "Salaries Payable", "Credit", netPay);
            else
                AddGl(emp.LegalEntityId, emp.CostCenterCode, "2110", "Salaries Payable", "Debit", Math.Abs(netPay));

            empCount++;
            totGross += grossEarnings;
            totDed += totalDeductions;
            totTax += tax.Pph21Amount;
            totEmployer += bpjs.TotalEmployer;
            totNet += netPay;
        }

        foreach (var (k, amt) in glBuckets)
        {
            await conn.ExecuteAsync(new CommandDefinition("""
                INSERT INTO HrisPayrollGlJournalLines (Id, PayrollRunId, LegalEntityId, CostCenterCode, AccountCode, AccountName, EntryType, Amount, Description)
                VALUES (@Id, @RunId, @LeId, @Cc, @Acct, @Name, @EntryType, @Amt, @Desc);
                """,
                new { Id = Guid.NewGuid(), RunId = run.Id, k.LeId, k.Cc, k.Acct, k.Name, EntryType = k.Type, Amt = Math.Round(amt, 2), Desc = $"{period.Code} {run.RunType}" },
                tx, cancellationToken: ct));
        }

        await conn.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisPayrollRuns
            SET RunStatus = 'Calculated', EmployeeCount = @EmpCount, TotalGrossEarnings = @Gross,
                TotalDeductions = @Ded, TotalPph21 = @Tax, TotalEmployerContributions = @EmpCont,
                TotalNetPay = @Net, CalculatedAtUtc = @Now, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id;
            """,
            new
            {
                run.Id, EmpCount = empCount, Gross = totGross, Ded = totDed, Tax = totTax,
                EmpCont = totEmployer, Net = totNet, Now = DateTime.UtcNow, Actor = auditService.CurrentActor
            }, tx, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return await HandleAsync(new GetPayrollRunDetailQuery(run.Id), ct);
    }

    public async Task<PayrollRunDto> HandleAsync(SubmitPayrollRunCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var run = await scope.Connection.QueryFirstOrDefaultAsync<HrisPayrollRun>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRuns WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.RunId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll run not found.");
        if (run.RunStatus != "Calculated")
            throw new ConflictException("Only Calculated payroll runs can be submitted for approval.");

        await workflowService.SubmitAsync(
            scope.Connection, scope.Transaction, run, PayrollRunMenuCode,
            $"Payroll Run {run.DocumentNumber} ({run.RunType})",
            $"{run.EmployeeCount} employees • Net Pay IDR {run.TotalNetPay:N0}",
            run.Notes, ct);

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisPayrollRuns
            SET RunStatus = @RunStatus, ApprovalStatus = @Status, CurrentStepOrder = @Step, TotalSteps = @Total,
                ApprovalInstanceId = @InstId, SubmittedAt = @SubAt, SubmittedBy = @SubBy,
                FinalizedAt = @FinAt, FinalizedBy = @FinBy, StatusRemarks = @Remarks
            WHERE Id = @Id;
            """,
            new
            {
                run.Id, RunStatus = run.ApprovalStatus == ApprovalStatus.Approved ? "Approved" : "PendingApproval",
                Status = (int)run.ApprovalStatus, Step = run.CurrentStepOrder, Total = run.TotalSteps,
                InstId = run.ApprovalInstanceId, SubAt = run.SubmittedAt, SubBy = run.SubmittedBy,
                FinAt = run.FinalizedAt, FinBy = run.FinalizedBy, Remarks = run.StatusRemarks
            }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return (await HandleAsync(new GetPayrollRunsQuery(), ct)).First(r => r.Id == run.Id);
    }

    public async Task<PayrollRunDto> HandleAsync(ActOnPayrollRunCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var run = await scope.Connection.QueryFirstOrDefaultAsync<HrisPayrollRun>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRuns WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.RunId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll run not found.");
        if (!run.ApprovalInstanceId.HasValue)
            throw new ConflictException("Payroll run has no active approval instance.");

        if (cmd.Decision.Equals("APPROVE", StringComparison.OrdinalIgnoreCase))
            await workflowService.ApproveAsync(scope.Connection, scope.Transaction, run.ApprovalInstanceId.Value, run, cmd.Comments, ct);
        else if (cmd.Decision.Equals("REJECT", StringComparison.OrdinalIgnoreCase))
            await workflowService.RejectAsync(scope.Connection, scope.Transaction, run.ApprovalInstanceId.Value, run, cmd.Comments ?? string.Empty, ct);
        else
            throw new ValidationException("Decision must be 'APPROVE' or 'REJECT'.");

        var runStatus = run.ApprovalStatus switch
        {
            ApprovalStatus.Approved => "Approved",
            ApprovalStatus.Rejected => "Draft",
            _ => "PendingApproval"
        };

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisPayrollRuns
            SET RunStatus = @RunStatus, ApprovalStatus = @Status, CurrentStepOrder = @Step,
                FinalizedAt = @FinAt, FinalizedBy = @FinBy, StatusRemarks = @Remarks
            WHERE Id = @Id;
            """,
            new
            {
                run.Id, RunStatus = runStatus, Status = (int)run.ApprovalStatus, Step = run.CurrentStepOrder,
                FinAt = run.FinalizedAt, FinBy = run.FinalizedBy, Remarks = run.StatusRemarks
            }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return (await HandleAsync(new GetPayrollRunsQuery(), ct)).First(r => r.Id == run.Id);
    }

    public async Task<PayrollRunDto> HandleAsync(LockPayrollRunCommand cmd, CancellationToken ct = default)
    {
        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var run = await scope.Connection.QueryFirstOrDefaultAsync<HrisPayrollRun>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRuns WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.RunId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll run not found.");
        if (run.RunStatus != "Approved")
            throw new ConflictException("Only Approved payroll runs can be locked and marked Paid.");

        var period = await scope.Connection.QueryFirstAsync<HrisPayrollPeriod>(new CommandDefinition(
            "SELECT * FROM HrisPayrollPeriods WHERE Id = @Id;", new { Id = run.PayrollPeriodId }, scope.Transaction, cancellationToken: ct));

        // Consume unapplied Phase 2 retroactive deltas atomically
        var empIds = (await scope.Connection.QueryAsync<Guid>(new CommandDefinition(
            "SELECT EmployeeId FROM HrisPayrollRunItems WHERE PayrollRunId = @RunId;",
            new { RunId = run.Id }, scope.Transaction, cancellationToken: ct))).ToList();

        if (run.RunType == "Monthly" && empIds.Count > 0)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisAttendanceDeltaAdjustments
                SET AppliedToPayrollRunId = @RunId
                WHERE AppliedToPayrollRunId IS NULL AND WorkDate < @StartDate AND EmployeeId IN @EmpIds;
                """, new { RunId = run.Id, StartDate = period.AttendanceStartDate, EmpIds = empIds }, scope.Transaction, cancellationToken: ct));

            // Consume active installment-based recurring adjustments atomically
            var ym = $"{period.Year:D4}-{period.Month:D2}";
            var installmentIds = (await scope.Connection.QueryAsync<Guid>(new CommandDefinition("""
                SELECT Id FROM HrisEmployeeRecurringAdjustments
                WHERE IsDeleted = 0 AND IsActive = 1 AND EmployeeId IN @EmpIds
                  AND StartYearMonth <= @Ym AND (EndYearMonth IS NULL OR EndYearMonth >= @Ym)
                  AND RemainingInstallments IS NOT NULL AND RemainingInstallments > 0;
                """, new { EmpIds = empIds, Ym = ym }, scope.Transaction, cancellationToken: ct))).ToList();

            foreach (var adjId in installmentIds)
            {
                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    UPDATE HrisEmployeeRecurringAdjustments
                    SET RemainingInstallments = RemainingInstallments - 1,
                        IsActive = CASE WHEN RemainingInstallments - 1 <= 0 THEN 0 ELSE IsActive END,
                        UpdatedAt = @Now, UpdatedBy = @Actor
                    WHERE Id = @AdjId;
                    """, new { AdjId = adjId, Now = DateTime.UtcNow, Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));

                await scope.Connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO HrisPayrollRecurringConsumptions (Id, PayrollRunId, RecurringAdjustmentId, ConsumedAtUtc)
                    VALUES (@Id, @RunId, @AdjId, @Now);
                    """, new { Id = Guid.NewGuid(), RunId = run.Id, AdjId = adjId, Now = DateTime.UtcNow }, scope.Transaction, cancellationToken: ct));

                // Sync Wave 4.1 Employee Loan installment if this recurring adjustment belongs to a Loan
                var linkedLoan = await scope.Connection.QueryFirstOrDefaultAsync<HrisEmployeeLoan>(new CommandDefinition(
                    "SELECT * FROM HrisEmployeeLoans WHERE RecurringAdjustmentId = @AdjId AND LoanStatus = 'Active' AND IsDeleted = 0;",
                    new { AdjId = adjId }, scope.Transaction, cancellationToken: ct));
                if (linkedLoan is not null)
                {
                    var nextInst = await scope.Connection.QueryFirstOrDefaultAsync<HrisLoanInstallment>(new CommandDefinition("""
                        SELECT * FROM HrisLoanInstallments
                        WHERE LoanId = @LoanId AND Status = 'Scheduled'
                        ORDER BY InstallmentNumber ASC;
                        """, new { LoanId = linkedLoan.Id }, scope.Transaction, cancellationToken: ct));
                    if (nextInst is not null)
                    {
                        await scope.Connection.ExecuteAsync(new CommandDefinition("""
                            UPDATE HrisLoanInstallments
                            SET Status = 'PaidViaPayroll', PaidInPayrollRunId = @RunId, PaidAtUtc = @Now
                            WHERE Id = @Id;
                            """, new { RunId = run.Id, Now = DateTime.UtcNow, nextInst.Id }, scope.Transaction, cancellationToken: ct));

                        var newBal = Math.Max(0m, linkedLoan.RemainingBalance - nextInst.TotalAmount);
                        await scope.Connection.ExecuteAsync(new CommandDefinition("""
                            UPDATE HrisEmployeeLoans
                            SET RemainingBalance = @Bal,
                                LoanStatus = CASE WHEN @Bal <= 0 THEN 'PaidOff' ELSE 'Active' END,
                                UpdatedAt = @Now, UpdatedBy = @Actor
                            WHERE Id = @Id;
                            """, new { Bal = newBal, Now = DateTime.UtcNow, Actor = auditService.CurrentActor, linkedLoan.Id }, scope.Transaction, cancellationToken: ct));
                    }
                }
            }

            // Sync Wave 4.1 queued Reimbursement claims -> Paid upon Payroll Lock
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisReimbursementClaims
                SET PaymentStatus = 'Paid', PaidAtUtc = @Now, PaidReference = @Ref, UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE PayrollRunId = @RunId AND PaymentStatus = 'QueuedForPayroll' AND IsDeleted = 0;
                """, new { RunId = run.Id, Now = DateTime.UtcNow, Ref = $"PAYROLL:{run.DocumentNumber}", Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));
        }

        var now = DateTime.UtcNow;
        var actor = auditService.CurrentActor;
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisPayrollRuns
            SET RunStatus = 'Locked', LockedAtUtc = @Now, LockedBy = @Actor, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id;
            """, new { run.Id, Now = now, Actor = actor }, scope.Transaction, cancellationToken: ct));

        await auditService.WriteEventAsync(
            scope.Connection, scope.Transaction, "LOCK", nameof(HrisPayrollRun), run.Id, actor,
            new Dictionary<string, object?> { ["DocumentNumber"] = run.DocumentNumber, ["TotalNetPay"] = run.TotalNetPay }, ct);
        await scope.CommitAsync(ct);
        return (await HandleAsync(new GetPayrollRunsQuery(), ct)).First(r => r.Id == run.Id);
    }

    public async Task<PayrollRunDto> HandleAsync(VoidPayrollRunCommand cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.Reason))
            throw new ValidationException("Void reason is required.");

        await using var scope = await unitOfWork.BeginTransactionAsync(ct: ct);
        var run = await scope.Connection.QueryFirstOrDefaultAsync<HrisPayrollRun>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRuns WHERE Id = @Id AND IsDeleted = 0;",
            new { Id = cmd.RunId }, scope.Transaction, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll run not found.");

        // Release consumed attendance deltas & restore consumed installments on Void
        await scope.Connection.ExecuteAsync(new CommandDefinition(
            "UPDATE HrisAttendanceDeltaAdjustments SET AppliedToPayrollRunId = NULL WHERE AppliedToPayrollRunId = @RunId;",
            new { RunId = run.Id }, scope.Transaction, cancellationToken: ct));

        var consumedAdjIds = (await scope.Connection.QueryAsync<Guid>(new CommandDefinition(
            "SELECT RecurringAdjustmentId FROM HrisPayrollRecurringConsumptions WHERE PayrollRunId = @RunId;",
            new { RunId = run.Id }, scope.Transaction, cancellationToken: ct))).ToList();
        if (consumedAdjIds.Count > 0)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisEmployeeRecurringAdjustments
                SET RemainingInstallments = COALESCE(RemainingInstallments, 0) + 1, IsActive = 1, UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id IN @Ids;
                """, new { Ids = consumedAdjIds, Now = DateTime.UtcNow, Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));

            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "DELETE FROM HrisPayrollRecurringConsumptions WHERE PayrollRunId = @RunId;",
                new { RunId = run.Id }, scope.Transaction, cancellationToken: ct));
        }

        // Restore Wave 4.1 Loan installments paid by this voided payroll run
        var paidInsts = (await scope.Connection.QueryAsync<(Guid InstId, Guid LoanId, decimal TotalAmount)>(new CommandDefinition(
            "SELECT Id AS InstId, LoanId, TotalAmount FROM HrisLoanInstallments WHERE PaidInPayrollRunId = @RunId AND Status = 'PaidViaPayroll';",
            new { RunId = run.Id }, scope.Transaction, cancellationToken: ct))).ToList();
        foreach (var pi in paidInsts)
        {
            await scope.Connection.ExecuteAsync(new CommandDefinition(
                "UPDATE HrisLoanInstallments SET Status = 'Scheduled', PaidInPayrollRunId = NULL, PaidAtUtc = NULL WHERE Id = @Id;",
                new { Id = pi.InstId }, scope.Transaction, cancellationToken: ct));
            await scope.Connection.ExecuteAsync(new CommandDefinition("""
                UPDATE HrisEmployeeLoans
                SET RemainingBalance = RemainingBalance + @Amt, LoanStatus = 'Active', UpdatedAt = @Now, UpdatedBy = @Actor
                WHERE Id = @LoanId;
                """, new { Amt = pi.TotalAmount, Now = DateTime.UtcNow, Actor = auditService.CurrentActor, pi.LoanId }, scope.Transaction, cancellationToken: ct));
        }

        // Revert Wave 4.1 Reimbursement claims settled by this voided payroll run
        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisReimbursementClaims
            SET PaymentStatus = 'Unpaid', PayrollRunId = NULL, PaidAtUtc = NULL, PaidReference = NULL, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE PayrollRunId = @RunId AND IsDeleted = 0;
            """, new { RunId = run.Id, Now = DateTime.UtcNow, Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));

        await scope.Connection.ExecuteAsync(new CommandDefinition("""
            UPDATE HrisPayrollRuns
            SET RunStatus = 'Void', ApprovalStatus = @VoidStatus, StatusRemarks = @Reason, UpdatedAt = @Now, UpdatedBy = @Actor
            WHERE Id = @Id;
            """, new { run.Id, VoidStatus = (int)ApprovalStatus.Void, Reason = cmd.Reason.Trim(), Now = DateTime.UtcNow, Actor = auditService.CurrentActor }, scope.Transaction, cancellationToken: ct));

        await scope.CommitAsync(ct);
        return (await HandleAsync(new GetPayrollRunsQuery(), ct)).First(r => r.Id == run.Id);
    }

    // =========================================================================
    // 6. ESS Payslips & Printable HTML
    // =========================================================================
    public async Task<IReadOnlyList<MyPayslipSummaryDto>> HandleAsync(GetMyPayslipsQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var scope = await scopeService.ResolveScopeAsync(lease.Connection, null, ct);
        if (!scope.EmployeeId.HasValue) return [];
        var myEmpId = scope.EmployeeId;

        var rows = await lease.Connection.QueryAsync<MyPayslipRow>(new CommandDefinition("""
            SELECT r.Id AS RunId, i.Id AS ItemId, p.Code AS PeriodCode, p.Name AS PeriodName,
                   r.RunType, p.PayDate, i.GrossEarnings, i.TotalDeductions, i.Pph21Amount, i.NetPay
            FROM HrisPayrollRunItems i
            INNER JOIN HrisPayrollRuns r ON r.Id = i.PayrollRunId
            INNER JOIN HrisPayrollPeriods p ON p.Id = r.PayrollPeriodId
            WHERE i.EmployeeId = @EmpId AND r.RunStatus = 'Locked' AND r.IsDeleted = 0
            ORDER BY p.Year DESC, p.Month DESC, r.LockedAtUtc DESC;
            """, new { EmpId = myEmpId.Value }, cancellationToken: ct));
        return rows.Select(r => new MyPayslipSummaryDto(
            r.RunId, r.ItemId, r.PeriodCode, r.PeriodName, r.RunType, r.PayDate,
            r.GrossEarnings, r.TotalDeductions, r.Pph21Amount, r.NetPay)).ToList();
    }

    public async Task<PayrollRunItemDto> HandleAsync(GetPayslipDetailQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var item = await lease.Connection.QueryFirstOrDefaultAsync<HrisPayrollRunItem>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRunItems WHERE Id = @ItemId AND PayrollRunId = @RunId;",
            new { query.ItemId, query.RunId }, cancellationToken: ct))
            ?? throw new NotFoundException("Payslip not found.");

        await EnsureCanViewPayslipAsync(lease.Connection, query.RunId, item.EmployeeId, ct);

        var lines = (await lease.Connection.QueryAsync<HrisPayrollRunItemLine>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRunItemLines WHERE PayrollRunItemId = @ItemId;",
            new { query.ItemId }, cancellationToken: ct))).ToList();
        return MapItemDto(item, lines);
    }

    public async Task<string> HandleAsync(GetPayslipHtmlQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var item = await lease.Connection.QueryFirstOrDefaultAsync<HrisPayrollRunItem>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRunItems WHERE Id = @ItemId AND PayrollRunId = @RunId;",
            new { query.ItemId, query.RunId }, cancellationToken: ct))
            ?? throw new NotFoundException("Payslip not found.");

        await EnsureCanViewPayslipAsync(lease.Connection, query.RunId, item.EmployeeId, ct);

        var meta = await lease.Connection.QueryFirstAsync<(string DocNo, string PeriodName, DateOnly PayDate)>(new CommandDefinition("""
            SELECT r.DocumentNumber AS DocNo, p.Name AS PeriodName, p.PayDate
            FROM HrisPayrollRuns r INNER JOIN HrisPayrollPeriods p ON p.Id = r.PayrollPeriodId
            WHERE r.Id = @RunId;
            """, new { query.RunId }, cancellationToken: ct));

        var lines = (await lease.Connection.QueryAsync<HrisPayrollRunItemLine>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRunItemLines WHERE PayrollRunItemId = @ItemId;",
            new { query.ItemId }, cancellationToken: ct))).ToList();

        return PayrollExportHelper.BuildPrintablePayslipHtml(item.LegalEntityName ?? "EnterpriseBase", meta.DocNo, meta.PeriodName, meta.PayDate, item, lines);
    }

    // =========================================================================
    // 7. Bank, Coretax & GL Exports
    // =========================================================================
    public async Task<IReadOnlyList<BankExportTemplateDto>> HandleAsync(GetBankExportTemplatesQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var rows = await lease.Connection.QueryAsync<HrisBankExportTemplate>(new CommandDefinition(
            "SELECT * FROM HrisBankExportTemplates WHERE IsDeleted = 0 ORDER BY IsDefault DESC, BankName ASC;", cancellationToken: ct));
        return rows.Select(t => new BankExportTemplateDto(t.Id, t.Code, t.BankName, t.Delimiter, t.IncludeHeader, t.ColumnsConfigJson, t.IsDefault)).ToList();
    }

    public async Task<CsvExportFileDto> HandleAsync(ExportBankCsvQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var run = await lease.Connection.QueryFirstOrDefaultAsync<PayrollRunQueryRow>(new CommandDefinition("""
            SELECT r.*, p.Code AS PeriodCode, p.Name AS PeriodName, p.PayDate, le.Name AS LegalEntityName
            FROM HrisPayrollRuns r INNER JOIN HrisPayrollPeriods p ON p.Id = r.PayrollPeriodId
            LEFT JOIN HrisLegalEntities le ON le.Id = r.LegalEntityId
            WHERE r.Id = @RunId AND r.IsDeleted = 0;
            """, new { query.RunId }, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll run not found.");

        var tpl = await lease.Connection.QueryFirstOrDefaultAsync<HrisBankExportTemplate>(new CommandDefinition(
            string.IsNullOrWhiteSpace(query.TemplateCode)
                ? "SELECT * FROM HrisBankExportTemplates WHERE IsDeleted = 0 ORDER BY IsDefault DESC;"
                : "SELECT * FROM HrisBankExportTemplates WHERE Code = @Code AND IsDeleted = 0;",
            new { Code = query.TemplateCode }, cancellationToken: ct))
            ?? new HrisBankExportTemplate { Code = "GENERIC_CSV", BankName = "Generic", Delimiter = ",", IncludeHeader = true };

        var items = await lease.Connection.QueryAsync<HrisPayrollRunItem>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRunItems WHERE PayrollRunId = @RunId ORDER BY EmployeeNumber ASC;",
            new { query.RunId }, cancellationToken: ct));

        var csv = PayrollExportHelper.BuildBankCsv(tpl, items, run.PeriodCode);
        return new CsvExportFileDto($"BankTransfer_{run.DocumentNumber}_{tpl.Code}.csv", "text/csv", csv);
    }

    public async Task<CsvExportFileDto> HandleAsync(ExportCoretaxCsvQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var meta = await lease.Connection.QueryFirstOrDefaultAsync<(string DocNo, int Year, int Month)>(new CommandDefinition("""
            SELECT r.DocumentNumber AS DocNo, p.[Year], p.[Month]
            FROM HrisPayrollRuns r INNER JOIN HrisPayrollPeriods p ON p.Id = r.PayrollPeriodId
            WHERE r.Id = @RunId AND r.IsDeleted = 0;
            """, new { query.RunId }, cancellationToken: ct));
        if (string.IsNullOrEmpty(meta.DocNo)) throw new NotFoundException("Payroll run not found.");

        var items = await lease.Connection.QueryAsync<HrisPayrollRunItem>(new CommandDefinition(
            "SELECT * FROM HrisPayrollRunItems WHERE PayrollRunId = @RunId ORDER BY EmployeeNumber ASC;",
            new { query.RunId }, cancellationToken: ct));
        return new CsvExportFileDto($"Coretax_PPh21_{meta.DocNo}.csv", "text/csv", PayrollExportHelper.BuildCoretaxCsv(items, meta.Year, meta.Month));
    }

    public async Task<CsvExportFileDto> HandleAsync(ExportGlCsvQuery query, CancellationToken ct = default)
    {
        await using var lease = await connectionFactory.OpenConnectionAsync(ct);
        var docNo = await lease.Connection.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT DocumentNumber FROM HrisPayrollRuns WHERE Id = @RunId AND IsDeleted = 0;",
            new { query.RunId }, cancellationToken: ct))
            ?? throw new NotFoundException("Payroll run not found.");
        var lines = await lease.Connection.QueryAsync<HrisPayrollGlJournalLine>(new CommandDefinition(
            "SELECT * FROM HrisPayrollGlJournalLines WHERE PayrollRunId = @RunId ORDER BY EntryType DESC, CostCenterCode ASC, AccountCode ASC;",
            new { query.RunId }, cancellationToken: ct));
        return new CsvExportFileDto($"GL_Journal_{docNo}.csv", "text/csv", PayrollExportHelper.BuildGlCsv(lines, docNo));
    }

    // =========================================================================
    // Helpers
    // =========================================================================
    private async Task EnsureCanViewPayslipAsync(IDbConnection conn, Guid runId, Guid ownerEmployeeId, CancellationToken ct)
    {
        var scope = await scopeService.ResolveScopeAsync(conn, null, ct);
        var isPayrollAdmin = scope.IsSuperAdmin || (scope.EffectiveScope == RoleDataScopes.All && scopeService.HasPermission(Permissions.HrisPayroll.View));
        if (isPayrollAdmin) return;

        if (!scope.EmployeeId.HasValue || scope.EmployeeId.Value != ownerEmployeeId)
            throw new ForbiddenException("You do not have permission to view another employee's payslip.");

        // SEC-1: ESS employees may ONLY view payslips from Locked (finalized/paid) payroll runs
        var runStatus = await conn.ExecuteScalarAsync<string?>(new CommandDefinition(
            "SELECT RunStatus FROM HrisPayrollRuns WHERE Id = @RunId AND IsDeleted = 0;",
            new { RunId = runId }, cancellationToken: ct));
        if (!string.Equals(runStatus, "Locked", StringComparison.OrdinalIgnoreCase))
            throw new ForbiddenException("This payslip is not finalized yet.");
    }

    private static string ResolveGlAccountName(string acctCode, string fallback) => acctCode switch
    {
        "6100" => "Salaries & Wages Expense",
        "6110" => "Overtime & Attendance Expense",
        "6120" => "BPJS Employer Expense",
        "6130" => "Bonus Expense",
        "6140" => "THR Expense",
        "6150" => "PKWT Compensation Expense",
        "6160" => "PPh 21 Tax Allowance Expense",
        "6165" => "PPh 21 Borne by Company",
        "1150" => "Employee Loan Receivable",
        "2110" => "Salaries Payable",
        "2120" => "PPh 21 Tax Payable",
        "2130" => "BPJS Payable",
        "2140" => "Other Payroll Deductions Payable",
        _ => fallback
    };

    private static async Task<(TerRuleConfig Ter, Pasal17Config P17, Dictionary<string, decimal> Ptkp, BpjsRatesConfig Bpjs)>
        LoadStatutoryConfigsAsync(IDbConnection conn, IDbTransaction? tx, DateOnly asOf, CancellationToken ct)
    {
        var rules = (await conn.QueryAsync<HrisStatutoryRuleVersion>(new CommandDefinition("""
            SELECT * FROM HrisStatutoryRuleVersions
            WHERE IsDeleted = 0 AND IsActive = 1 AND EffectiveFrom <= @AsOf
              AND (EffectiveTo IS NULL OR EffectiveTo >= @AsOf)
            ORDER BY EffectiveFrom DESC;
            """, new { AsOf = asOf }, tx, cancellationToken: ct))).ToList();

        string? Find(string cat) => rules.FirstOrDefault(r => r.RuleCategory.Equals(cat, StringComparison.OrdinalIgnoreCase))?.ConfigJson;

        var ter = DeserializeOrDefault(Find("PPH21_TER") ?? IndonesiaStatutoryDefaults.TerJson, new TerRuleConfig());
        var p17 = DeserializeOrDefault(Find("PPH21_PASAL17") ?? IndonesiaStatutoryDefaults.Pasal17Json, new Pasal17Config());
        var ptkp = DeserializeOrDefault(Find("PTKP_TABLE") ?? IndonesiaStatutoryDefaults.PtkpJson, new Dictionary<string, decimal>());
        var bpjs = DeserializeOrDefault(Find("BPJS_RATES") ?? IndonesiaStatutoryDefaults.BpjsJson, new BpjsRatesConfig());
        return (ter, p17, ptkp, bpjs);
    }

    private static T DeserializeOrDefault<T>(string json, T fallback)
    {
        try { return JsonSerializer.Deserialize<T>(json) ?? fallback; }
        catch { return fallback; }
    }

    private static int CountWeekdays(DateOnly start, DateOnly end)
    {
        int count = 0;
        for (var d = start; d <= end; d = d.AddDays(1))
            if (d.DayOfWeek is not DayOfWeek.Saturday and not DayOfWeek.Sunday) count++;
        return count;
    }

    private static HrisPayrollRunItemLine MakeLine(Guid itemId, HrisSalaryComponent def, decimal amount, string? note = null) => new()
    {
        Id = Guid.NewGuid(), PayrollRunItemId = itemId, SalaryComponentId = def.Id,
        ComponentCode = def.Code, ComponentName = def.Name, ComponentType = def.ComponentType,
        Amount = amount, IsTaxablePph21 = def.IsTaxablePph21,
        GlAccountDebit = def.GlAccountDebit, GlAccountCredit = def.GlAccountCredit, FormulaNote = note
    };

    private static void AddSysLine(List<HrisPayrollRunItemLine> lines, Guid itemId, Dictionary<string, HrisSalaryComponent> map, string code, decimal amount, string? note = null)
    {
        if (amount == 0m) return;
        if (map.TryGetValue(code, out var def))
            lines.Add(MakeLine(itemId, def, amount, note));
    }

    private static SalaryComponentDto MapComponent(HrisSalaryComponent c) => new(
        c.Id, c.Code, c.Name, c.ComponentType, c.CalculationType, c.FormulaExpression,
        c.IsFixedWage, c.IsTaxablePph21, c.TaxIncomeCategory, c.IsBpjsBase, c.IsProrated,
        c.GlAccountDebit, c.GlAccountCredit, c.SortOrder, c.IsSystemComponent, c.IsActive);

    private static StatutoryRuleVersionDto MapRule(HrisStatutoryRuleVersion r) => new(
        r.Id, r.CountryCode, r.RuleCategory, r.VersionCode, r.EffectiveFrom, r.EffectiveTo, r.ConfigJson, r.Description, r.IsActive);

    private static PayrollRunDto MapRunDto(PayrollRunQueryRow r, bool canAct) => new(
        r.Id, r.DocumentNumber, r.PayrollPeriodId, r.PeriodCode, r.PeriodName, r.PayDate,
        r.LegalEntityId, r.LegalEntityName, r.RunType, r.RunStatus, r.EmployeeCount,
        r.TotalGrossEarnings, r.TotalDeductions, r.TotalPph21, r.TotalEmployerContributions, r.TotalNetPay,
        r.CalculatedAtUtc, r.LockedAtUtc, r.LockedBy, r.Notes,
        r.ApprovalStatus, r.CurrentStepOrder, r.TotalSteps, r.ApprovalInstanceId, r.StatusRemarks, canAct);

    private static PayrollRunItemDto MapItemDto(HrisPayrollRunItem i, IReadOnlyList<HrisPayrollRunItemLine> lines) => new(
        i.Id, i.PayrollRunId, i.EmployeeId, i.EmployeeNumber, i.EmployeeName,
        i.LegalEntityName, i.OrgUnitName, i.CostCenterCode, i.JobPositionTitle,
        i.PtkpStatus, i.TaxId, i.BankName, i.BankAccountNumber, i.BankAccountHolder,
        i.TaxCalculationMethod, i.TerCategory, i.TerRatePercent, i.ProrateFactor,
        i.AttendanceDays, i.AbsentDays, i.UnpaidLeaveDays, i.LateMinutes,
        i.OvertimeIndexUnits, i.OvertimeMealCount, i.RetroDeltaCount,
        i.BasicSalary, i.FixedAllowances, i.VariableEarnings, i.OvertimePay, i.RetroPay, i.TaxAllowanceGrossUp, i.GrossEarnings,
        i.BpjsKesEmployee, i.BpjsJhtEmployee, i.BpjsJpEmployee, i.Pph21Amount, i.OtherDeductions, i.TotalDeductions,
        i.BpjsKesEmployer, i.BpjsJkkEmployer, i.BpjsJkmEmployer, i.BpjsJhtEmployer, i.BpjsJpEmployer,
        i.TotalEmployerContributions, i.NetPay, i.YtdGrossBefore, i.YtdPph21Before, i.CalculationTraceJson,
        lines.Select(l => new PayrollRunItemLineDto(l.Id, l.ComponentCode, l.ComponentName, l.ComponentType, l.Amount, l.IsTaxablePph21, l.GlAccountDebit, l.GlAccountCredit, l.FormulaNote)).ToList());

    private sealed class EmployeePayrollRow
    {
        public Guid EmployeeId { get; set; }
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string? OrgUnitName { get; set; }
        public string? JobPositionTitle { get; set; }
        public string? PtkpStatus { get; set; }
        public Guid? LegalEntityId { get; set; }
        public string? HierarchyPath { get; set; }
        public Guid? DirectManagerEmployeeId { get; set; }
        public Guid? MatrixManagerEmployeeId { get; set; }
    }

    private sealed class PayrollEmployeeCtx
    {
        public Guid EmployeeId { get; set; }
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public string? PtkpStatus { get; set; }
        public string? TaxId { get; set; }
        public string? BankName { get; set; }
        public string? BankAccountNumber { get; set; }
        public string? BankAccountHolder { get; set; }
        public DateOnly JoinDate { get; set; }
        public DateOnly? ResignDate { get; set; }
        public string EmploymentStatus { get; set; } = "Active";
        public Guid? LegalEntityId { get; set; }
        public string? LegalEntityName { get; set; }
        public string? OrgUnitName { get; set; }
        public string? CostCenterCode { get; set; }
        public string? JobPositionTitle { get; set; }
    }

    private sealed class PayrollRunQueryRow : HrisPayrollRun
    {
        public string PeriodCode { get; set; } = string.Empty;
        public string PeriodName { get; set; } = string.Empty;
        public DateOnly PayDate { get; set; }
        public string? LegalEntityName { get; set; }
    }

    private sealed class RecurringAdjustmentRow
    {
        public Guid Id { get; set; }
        public Guid EmployeeId { get; set; }
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public Guid SalaryComponentId { get; set; }
        public string ComponentCode { get; set; } = string.Empty;
        public string ComponentName { get; set; } = string.Empty;
        public string ComponentType { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string StartYearMonth { get; set; } = string.Empty;
        public string? EndYearMonth { get; set; }
        public int? RemainingInstallments { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; }
    }

    private sealed class AdHocInputRow
    {
        public Guid Id { get; set; }
        public Guid PayrollRunId { get; set; }
        public Guid EmployeeId { get; set; }
        public string EmployeeNumber { get; set; } = string.Empty;
        public string EmployeeName { get; set; } = string.Empty;
        public Guid SalaryComponentId { get; set; }
        public string ComponentCode { get; set; } = string.Empty;
        public string ComponentName { get; set; } = string.Empty;
        public string ComponentType { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string? Notes { get; set; }
    }

    private sealed class MyPayslipRow
    {
        public Guid RunId { get; set; }
        public Guid ItemId { get; set; }
        public string PeriodCode { get; set; } = string.Empty;
        public string PeriodName { get; set; } = string.Empty;
        public string RunType { get; set; } = string.Empty;
        public DateOnly PayDate { get; set; }
        public decimal GrossEarnings { get; set; }
        public decimal TotalDeductions { get; set; }
        public decimal Pph21Amount { get; set; }
        public decimal NetPay { get; set; }
    }
}
