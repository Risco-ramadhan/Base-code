using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using EnterpriseBase.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence;

internal static class HrisPayrollSeedExtensions
{
    public static async Task SeedHrisPhase3PayrollAsync(
        this AppDbContext db,
        Dictionary<string, AppRole> roles,
        ILogger logger,
        CancellationToken ct = default)
    {
        // 1. Seed PAYROLL & FINANCE Navigation Menus idempotently
        var existingMenuCodes = (await db.Menus.IgnoreQueryFilters().Select(m => m.Code).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var phase3Menus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_PAYROLL_SETUP", Title = "Payroll & Tax Setup",
                SectionTitle = "PAYROLL & FINANCE", Icon = "mdi-cash-cog", RoutePath = "/hris/payroll-setup",
                PermissionCode = Permissions.Hris.PayrollSetupView, RequiredModule = ClientModules.HrisPayroll,
                BadgeText = "TER/BPJS", BadgeColor = "info", SortOrder = 21, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_PAYROLL_RUNS", Title = "Payroll Runs & Slips",
                SectionTitle = "PAYROLL & FINANCE", Icon = "mdi-file-chart-outline", RoutePath = "/hris/payroll-runs",
                PermissionCode = Permissions.Hris.PayrollRunsView, RequiredModule = ClientModules.HrisPayroll,
                BadgeText = "2-STEP", BadgeColor = "primary", SortOrder = 22, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_LOANS", Title = "Loans & Expenses",
                SectionTitle = "PAYROLL & FINANCE", Icon = "mdi-receipt-text-check-outline", RoutePath = "/hris/loans-expenses",
                PermissionCode = Permissions.Hris.LoansView, RequiredModule = ClientModules.HrisPayroll,
                BadgeText = "CLAIM", BadgeColor = "warning", SortOrder = 23, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_EXPENSES", Title = "Expense Claims",
                SectionTitle = "PAYROLL & FINANCE", Icon = "mdi-airplane-takeoff", RoutePath = "/hris/loans-expenses?tab=expenses",
                PermissionCode = Permissions.Hris.ExpensesView, RequiredModule = ClientModules.HrisPayroll,
                SortOrder = 24, IsVisible = false, IsSystemMenu = true, RequiresApproval = true
            }
        };

        var newMenus = phase3Menus.Where(m => !existingMenuCodes.Contains(m.Code)).ToList();
        if (newMenus.Count > 0)
        {
            db.Menus.AddRange(newMenus);
            await db.SaveChangesAsync(ct);

            foreach (var m in newMenus)
            {
                if (roles.TryGetValue("SUPER_ADMIN", out var sa))
                    db.RoleMenus.Add(new RoleMenu { RoleId = sa.Id, MenuId = m.Id });
                if (roles.TryGetValue("ADMIN", out var adm))
                    db.RoleMenus.Add(new RoleMenu { RoleId = adm.Id, MenuId = m.Id });
                if (roles.TryGetValue("STAFF", out var stf) && m.Code is "HR_LOANS" or "HR_EXPENSES")
                    db.RoleMenus.Add(new RoleMenu { RoleId = stf.Id, MenuId = m.Id });
            }

            var allPerms = await db.Permissions.ToListAsync(ct);
            if (roles.TryGetValue("ADMIN", out var adminRole))
            {
                var existing = (await db.RolePermissions.Where(rp => rp.RoleId == adminRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct)).ToHashSet();
                foreach (var p in allPerms.Where(p => p.RequiredModule == ClientModules.HrisPayroll && !existing.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = p.Id });
            }

            if (roles.TryGetValue("STAFF", out var staffRole))
            {
                var existing = (await db.RolePermissions.Where(rp => rp.RoleId == staffRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct)).ToHashSet();
                var staffCodes = new HashSet<string>
                {
                    Permissions.Hris.LoansView, Permissions.Hris.LoansCreate, Permissions.Hris.LoansSubmit,
                    Permissions.Hris.ExpensesView, Permissions.Hris.ExpensesCreate, Permissions.Hris.ExpensesSubmit
                };
                foreach (var p in allPerms.Where(p => staffCodes.Contains(p.Code) && !existing.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = staffRole.Id, PermissionId = p.Id });
            }

            await db.SaveChangesAsync(ct);
        }

        // 2. Seed Approval Steps on HR_PAYROLL_RUNS, HR_LOANS, HR_EXPENSES
        await EnsureStepsAsync(db, "HR_PAYROLL_RUNS",
        [
            (1, "Finance & HR Manager Verification", roles["ADMIN"].Id),
            (2, "Director Final Payroll Disbursement Approval", roles["SUPER_ADMIN"].Id)
        ], ct);
        await EnsureStepsAsync(db, "HR_LOANS",
        [
            (1, "HR / Finance Loan Assessment", roles["ADMIN"].Id),
            (2, "Executive Loan Approval", roles["SUPER_ADMIN"].Id)
        ], ct);
        await EnsureStepsAsync(db, "HR_EXPENSES",
        [
            (1, "Finance Reimbursement Verification", roles["ADMIN"].Id)
        ], ct);

        // 3. Seed Banks, Salary Components, BPJS Config, Compensations, Periods, Loans, Expenses & Sample Draft Payroll Run
        if (await db.HrisBanks.IgnoreQueryFilters().AnyAsync(ct))
            return;

        var bca = new HrisBank { Id = Guid.NewGuid(), Code = "BCA", Name = "Bank Central Asia (BCA)", SwiftCode = "CENAIDJA" };
        var mandiri = new HrisBank { Id = Guid.NewGuid(), Code = "MANDIRI", Name = "Bank Mandiri", SwiftCode = "BMRIIDJA" };
        var bni = new HrisBank { Id = Guid.NewGuid(), Code = "BNI", Name = "Bank Negara Indonesia (BNI)", SwiftCode = "BNINIDJA" };
        db.HrisBanks.AddRange(bca, mandiri, bni);

        db.HrisSalaryComponents.AddRange(
            new HrisSalaryComponent { Id = Guid.NewGuid(), Code = "BASIC", Name = "Basic Salary (Gaji Pokok)", ComponentType = "Earning", IsTaxable = true, IsBpjsBase = true },
            new HrisSalaryComponent { Id = Guid.NewGuid(), Code = "ALW-POS", Name = "Position Allowance", ComponentType = "Earning", IsTaxable = true, IsBpjsBase = true },
            new HrisSalaryComponent { Id = Guid.NewGuid(), Code = "ALW-TRN", Name = "Transport Allowance", ComponentType = "Earning", IsTaxable = true, IsBpjsBase = true },
            new HrisSalaryComponent { Id = Guid.NewGuid(), Code = "ALW-MEAL", Name = "Meal Allowance", ComponentType = "Earning", IsTaxable = true, IsBpjsBase = true },
            new HrisSalaryComponent { Id = Guid.NewGuid(), Code = "OT-PAY", Name = "Overtime Pay (PP 35/2021)", ComponentType = "Earning", IsTaxable = true, IsBpjsBase = false, IsFixedRecurring = false },
            new HrisSalaryComponent { Id = Guid.NewGuid(), Code = "PPH21-TER", Name = "PPh 21 TER (PP 58/2023)", ComponentType = "Deduction", IsTaxable = false, IsBpjsBase = false, IsFixedRecurring = false });

        var catTravel = new HrisExpenseCategory { Id = Guid.NewGuid(), Code = "TRAVEL", Name = "Business Travel & Flight", IsReimbursable = true, MaxLimitPerClaim = 15_000_000m };
        var catHotel = new HrisExpenseCategory { Id = Guid.NewGuid(), Code = "HOTEL", Name = "Hotel & Lodging", IsReimbursable = true, MaxLimitPerClaim = 8_000_000m };
        var catMeal = new HrisExpenseCategory { Id = Guid.NewGuid(), Code = "MEAL", Name = "Client Entertainment & Meals", IsReimbursable = true, MaxLimitPerClaim = 2_500_000m };
        var catEquip = new HrisExpenseCategory { Id = Guid.NewGuid(), Code = "EQUIP", Name = "Work Equipment / Software", IsReimbursable = true, MaxLimitPerClaim = 5_000_000m };
        db.HrisExpenseCategories.AddRange(catTravel, catHotel, catMeal, catEquip);

        var companies = await db.HrisCompanies.OrderBy(c => c.Code).ToListAsync(ct);
        var year = DateTime.UtcNow.Year;
        var month = DateTime.UtcNow.Month;
        var periodStart = new DateTime(year, month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        var periodCode = $"{year}-{month:D2}";
        var periodName = periodStart.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

        var bpjsByCompany = new Dictionary<Guid, HrisBpjsConfig>();
        var periodByCompany = new Dictionary<Guid, HrisPayrollPeriod>();
        foreach (var comp in companies)
        {
            var cfg = new HrisBpjsConfig { Id = Guid.NewGuid(), CompanyId = comp.Id };
            var per = new HrisPayrollPeriod
            {
                Id = Guid.NewGuid(), CompanyId = comp.Id, PeriodCode = periodCode, PeriodName = periodName,
                Year = year, Month = month, StartDate = periodStart, EndDate = periodEnd,
                PayDate = new DateTime(year, month, 25)
            };
            db.HrisBpjsConfigs.Add(cfg);
            db.HrisPayrollPeriods.Add(per);
            bpjsByCompany[comp.Id] = cfg;
            periodByCompany[comp.Id] = per;
        }

        // Seed Compensation & Bank Accounts for all 4 employees
        var employees = await db.HrisEmployees.Include(e => e.PersonalDetail).OrderBy(e => e.EmployeeNo).ToListAsync(ct);
        var compByEmp = new Dictionary<Guid, HrisEmployeeCompensation>();
        var bankByEmp = new Dictionary<Guid, (string BankName, string AccNo)>();

        foreach (var emp in employees)
        {
            var (basic, pos, trn, meal, bank, accNo) = emp.EmployeeNo switch
            {
                "TECH-2023-001" => (45_000_000m, 10_000_000m, 2_500_000m, 1_500_000m, bca, "5270881001"),
                "HQ-2023-002" => (22_000_000m, 5_000_000m, 1_500_000m, 1_000_000m, mandiri, "124000991002"),
                "HQ-2024-003" => (8_500_000m, 1_000_000m, 750_000m, 500_000m, bni, "0899112003"),
                _ => (15_000_000m, 2_000_000m, 1_000_000m, 750_000m, bca, "5270881004")
            };

            var compensation = new HrisEmployeeCompensation
            {
                Id = Guid.NewGuid(), EmployeeId = emp.Id, CompanyId = emp.CompanyId,
                BasicSalary = basic, PositionAllowance = pos, TransportAllowance = trn, MealAllowance = meal,
                EffectiveDate = emp.HireDate, IsActive = true
            };
            db.HrisEmployeeCompensations.Add(compensation);
            compByEmp[emp.Id] = compensation;

            db.HrisEmployeeBankAccounts.Add(new HrisEmployeeBankAccount
            {
                Id = Guid.NewGuid(), EmployeeId = emp.Id, BankId = bank.Id,
                AccountNumber = accNo, AccountHolderName = emp.FullName, BranchName = "Jakarta Main", IsPayrollPrimary = true
            });
            bankByEmp[emp.Id] = (bank.Name, accNo);
        }

        // Seed 1 Approved Loan (Budi Santoso) & 1 Approved Expense Claim (Nadia Kusuma) so Draft Payroll Run showcases them!
        var empBudi = employees.FirstOrDefault(e => e.EmployeeNo == "HQ-2024-003");
        var empNadia = employees.FirstOrDefault(e => e.EmployeeNo == "HQ-2023-002");

        if (empBudi is not null)
        {
            db.HrisEmployeeLoans.Add(new HrisEmployeeLoan
            {
                Id = Guid.NewGuid(), DocumentNumber = $"LN-{year}11-0001",
                EmployeeId = empBudi.Id, CompanyId = empBudi.CompanyId,
                LoanType = "CashAdvance", PrincipalAmount = 6_000_000m, TenorMonths = 6,
                MonthlyInstallment = 1_000_000m, RemainingBalance = 6_000_000m,
                StartDeductionDate = periodStart, Reason = "Home laptop & study allowance cash advance",
                ApprovalStatus = ApprovalStatus.Approved, FinalizedAt = DateTime.UtcNow.AddDays(-5), FinalizedBy = "Super Administrator"
            });
        }

        if (empNadia is not null)
        {
            db.HrisExpenseClaims.Add(new HrisExpenseClaim
            {
                Id = Guid.NewGuid(), DocumentNumber = $"EXP-{year}11-0001",
                EmployeeId = empNadia.Id, CompanyId = empNadia.CompanyId, ExpenseCategoryId = catTravel.Id,
                ExpenseDate = periodStart.AddDays(5), Title = "Bandung Subsidiary Audit Trip", Destination = "Bandung",
                Amount = 1_250_000m, Currency = "IDR", Notes = "Whoosh HSR round-trip & local transport",
                ApprovalStatus = ApprovalStatus.Approved, FinalizedAt = DateTime.UtcNow.AddDays(-3), FinalizedBy = "Super Administrator"
            });
        }

        // Pre-generate 1 Sample Draft Payroll Run for PT Materio Nusantara so Payslip Breakdown is ready immediately!
        var hqComp = companies.FirstOrDefault(c => c.Code == "MTR-HQ") ?? companies.First();
        var hqPeriod = periodByCompany[hqComp.Id];
        var hqBpjs = bpjsByCompany[hqComp.Id];
        var hqRun = new HrisPayrollRun
        {
            Id = Guid.NewGuid(), DocumentNumber = $"PAY-{periodCode}-001",
            CompanyId = hqComp.Id, PayrollPeriodId = hqPeriod.Id,
            Notes = $"Sample Draft Payroll Run for {hqComp.Name} ({periodName}) — includes PPh 21 TER, BPJS, Approved Reimbursement & Active Loan deduction.",
            ApprovalStatus = ApprovalStatus.Draft
        };

        foreach (var emp in employees.Where(e => e.CompanyId == hqComp.Id))
        {
            var reimb = emp.Id == empNadia?.Id ? 1_250_000m : 0m;
            var loanDed = emp.Id == empBudi?.Id ? 1_000_000m : 0m;
            var bankInfo = bankByEmp[emp.Id];
            var slip = IndonesiaPayrollCalculator.CalculateSlip(hqRun.Id, $"{periodCode}-01", new PayrollCalculationInput(
                emp, compByEmp[emp.Id], hqBpjs, emp.PersonalDetail?.TaxStatus ?? "TK/0",
                0, reimb, loanDed, bankInfo.BankName, bankInfo.AccNo));
            hqRun.Slips.Add(slip);
        }

        hqRun.EmployeeCount = hqRun.Slips.Count;
        hqRun.TotalGrossSalary = hqRun.Slips.Sum(s => s.BasicSalary + s.TotalAllowances);
        hqRun.TotalAllowances = hqRun.Slips.Sum(s => s.TotalAllowances);
        hqRun.TotalOvertimePay = hqRun.Slips.Sum(s => s.OvertimePay);
        hqRun.TotalReimbursements = hqRun.Slips.Sum(s => s.Reimbursements);
        hqRun.TotalBpjsEmployee = hqRun.Slips.Sum(s => s.BpjsKesehatanEmployee + s.BpjsJhtEmployee + s.BpjsJpEmployee);
        hqRun.TotalBpjsEmployer = hqRun.Slips.Sum(s => s.BpjsEmployerTotal);
        hqRun.TotalPph21Tax = hqRun.Slips.Sum(s => s.Pph21Tax);
        hqRun.TotalLoanDeductions = hqRun.Slips.Sum(s => s.LoanDeduction);
        hqRun.TotalNetTakeHomePay = hqRun.Slips.Sum(s => s.NetTakeHomePay);

        db.HrisPayrollRuns.Add(hqRun);
        await db.SaveChangesAsync(ct);

        logger.LogInformation("Seeded HRIS Phase 3 Payroll Indonesia data: Banks, BPJS Configs, Compensations, Periods, Loan, Expense Claim & Sample Draft Payroll Run.");
    }

    private static async Task EnsureStepsAsync(AppDbContext db, string menuCode, List<(int Order, string Name, Guid RoleId)> steps, CancellationToken ct)
    {
        var menu = await db.Menus.FirstOrDefaultAsync(m => m.Code == menuCode, ct);
        if (menu is null || await db.MenuApprovalSteps.AnyAsync(s => s.MenuId == menu.Id, ct)) return;

        menu.RequiresApproval = true;
        foreach (var (order, name, roleId) in steps)
        {
            db.MenuApprovalSteps.Add(new MenuApprovalStep
            {
                Id = Guid.NewGuid(), MenuId = menu.Id, StepOrder = order, StepName = name,
                ApproverRoleId = roleId, IsMandatory = true
            });
        }
        await db.SaveChangesAsync(ct);
    }
}
