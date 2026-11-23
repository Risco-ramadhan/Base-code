using EnterpriseBase.Domain.Constants;
using EnterpriseBase.Domain.Entities;
using EnterpriseBase.Domain.Entities.Hris;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EnterpriseBase.Infrastructure.Persistence;

internal static class HrisPhase5SeedExtensions
{
    public static async Task SeedHrisPhase5AdvancedAsync(
        this AppDbContext db,
        Dictionary<string, AppRole> roles,
        ILogger logger,
        CancellationToken ct = default)
    {
        // 1. Seed HR_ANALYTICS & HR_BENEFITS Menus idempotently
        var existingMenuCodes = (await db.Menus.IgnoreQueryFilters().Select(m => m.Code).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var phase5Menus = new List<AppMenu>
        {
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_ANALYTICS", Title = "HRIS Analytics",
                SectionTitle = "OVERVIEW", Icon = "mdi-chart-box-outline", RoutePath = "/hris/analytics",
                PermissionCode = Permissions.Hris.AnalyticsView, RequiredModule = ClientModules.HrisCore,
                BadgeText = "BI", BadgeColor = "primary", SortOrder = 2, IsVisible = true, IsSystemMenu = true
            },
            new()
            {
                Id = Guid.NewGuid(), Code = "HR_BENEFITS", Title = "Benefits Enrollment",
                SectionTitle = "PAYROLL & FINANCE", Icon = "mdi-heart-pulse", RoutePath = "/hris/benefits",
                PermissionCode = Permissions.Hris.BenefitsView, RequiredModule = ClientModules.HrisPayroll,
                BadgeText = "PLAN", BadgeColor = "success", SortOrder = 24, IsVisible = true, IsSystemMenu = true,
                RequiresApproval = true
            }
        };

        var newMenus = phase5Menus.Where(m => !existingMenuCodes.Contains(m.Code)).ToList();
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
                if (roles.TryGetValue("STAFF", out var stf) && m.Code == "HR_BENEFITS")
                    db.RoleMenus.Add(new RoleMenu { RoleId = stf.Id, MenuId = m.Id });
            }

            var allPerms = await db.Permissions.ToListAsync(ct);
            var adminCodes = new HashSet<string>
            {
                Permissions.Hris.AnalyticsView,
                Permissions.Hris.BenefitsView, Permissions.Hris.BenefitsManage, Permissions.Hris.BenefitsSubmit, Permissions.Hris.BenefitsVoid
            };
            if (roles.TryGetValue("ADMIN", out var adminRole))
            {
                var existing = (await db.RolePermissions.Where(rp => rp.RoleId == adminRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct)).ToHashSet();
                foreach (var p in allPerms.Where(p => adminCodes.Contains(p.Code) && !existing.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = adminRole.Id, PermissionId = p.Id });
            }

            if (roles.TryGetValue("STAFF", out var staffRole))
            {
                var existing = (await db.RolePermissions.Where(rp => rp.RoleId == staffRole.Id).Select(rp => rp.PermissionId).ToListAsync(ct)).ToHashSet();
                var staffCodes = new HashSet<string> { Permissions.Hris.BenefitsView, Permissions.Hris.BenefitsManage, Permissions.Hris.BenefitsSubmit };
                foreach (var p in allPerms.Where(p => staffCodes.Contains(p.Code) && !existing.Contains(p.Id)))
                    db.RolePermissions.Add(new RolePermission { RoleId = staffRole.Id, PermissionId = p.Id });
            }

            await db.SaveChangesAsync(ct);
        }

        // 2. Seed 1-step Approval Rule on HR_BENEFITS
        var benMenu = await db.Menus.FirstOrDefaultAsync(m => m.Code == "HR_BENEFITS", ct);
        if (benMenu is not null && !await db.MenuApprovalSteps.AnyAsync(s => s.MenuId == benMenu.Id, ct))
        {
            db.MenuApprovalSteps.Add(new MenuApprovalStep
            {
                Id = Guid.NewGuid(), MenuId = benMenu.Id, StepOrder = 1,
                StepName = "HR Benefits & Comp Approval", ApproverRoleId = roles["ADMIN"].Id, IsMandatory = true
            });
            await db.SaveChangesAsync(ct);
        }

        if (await db.HrisBenefitPlans.AnyAsync(ct))
            return;

        // 3. Seed Benefit Plans & Coverage Tiers
        var planMedical = new HrisBenefitPlan
        {
            Id = Guid.NewGuid(), Code = "MED-PRIV", Name = "Private Inpatient & Outpatient Health Insurance",
            BenefitType = "HealthInsurance", Provider = "Allianz SmartHealth Corporate",
            Description = "Cashless hospital coverage across Indonesia & Singapore for employee + eligible dependents.",
            Coverages =
            [
                new HrisBenefitCoverage { Id = Guid.NewGuid(), Code = "VIP-FAM", Name = "VIP Executive + Family (Max 4)", AnnualLimitAmount = 250_000_000m, MonthlyEmployerCost = 1_450_000m, MonthlyEmployeeShare = 150_000m },
                new HrisBenefitCoverage { Id = Guid.NewGuid(), Code = "STD-FAM", Name = "Standard Plus + Family", AnnualLimitAmount = 120_000_000m, MonthlyEmployerCost = 850_000m, MonthlyEmployeeShare = 100_000m },
                new HrisBenefitCoverage { Id = Guid.NewGuid(), Code = "STD-IND", Name = "Standard Individual", AnnualLimitAmount = 75_000_000m, MonthlyEmployerCost = 450_000m, MonthlyEmployeeShare = 0m }
            ]
        };

        var planDental = new HrisBenefitPlan
        {
            Id = Guid.NewGuid(), Code = "OPT-DENT", Name = "Optical & Dental Care Plan",
            BenefitType = "OpticalDental", Provider = "Prudential PRUworks",
            Description = "Annual eyeglasses frames/lenses and comprehensive dental care reimbursement.",
            Coverages =
            [
                new HrisBenefitCoverage { Id = Guid.NewGuid(), Code = "DENT-PLUS", Name = "Optical + Dental Plus", AnnualLimitAmount = 12_000_000m, MonthlyEmployerCost = 225_000m, MonthlyEmployeeShare = 25_000m }
            ]
        };

        var planWellness = new HrisBenefitPlan
        {
            Id = Guid.NewGuid(), Code = "WELL-FIT", Name = "Flexible Gym & Wellness Stipend",
            BenefitType = "Wellness", Provider = "Celebrity Fitness / Reimburse",
            Description = "Monthly gym membership and mental wellness program.",
            Coverages =
            [
                new HrisBenefitCoverage { Id = Guid.NewGuid(), Code = "FIT-PRO", Name = "Wellness Pro Tier", AnnualLimitAmount = 6_000_000m, MonthlyEmployerCost = 500_000m, MonthlyEmployeeShare = 0m }
            ]
        };

        db.HrisBenefitPlans.AddRange(planMedical, planDental, planWellness);
        await db.SaveChangesAsync(ct);

        var employees = await db.HrisEmployees.ToListAsync(ct);
        var risco = employees.FirstOrDefault(e => e.EmployeeNo == "TECH-2023-001") ?? employees.FirstOrDefault();
        var nadia = employees.FirstOrDefault(e => e.EmployeeNo == "HQ-2023-002") ?? risco;
        var budi = employees.FirstOrDefault(e => e.EmployeeNo == "HQ-2024-003") ?? nadia;
        if (risco is null || nadia is null || budi is null) return;

        var vipFam = planMedical.Coverages.First(c => c.Code == "VIP-FAM");
        var stdInd = planMedical.Coverages.First(c => c.Code == "STD-IND");
        var dentPlus = planDental.Coverages.First();

        db.HrisBenefitEnrollments.AddRange(
            new HrisBenefitEnrollment
            {
                Id = Guid.NewGuid(), DocumentNumber = "BEN-202611-0001",
                CompanyId = risco.CompanyId, EmployeeId = risco.Id, BenefitCoverageId = vipFam.Id,
                EffectiveFrom = new DateTime(2026, 1, 1), EffectiveTo = new DateTime(2026, 12, 31),
                DependentCount = 2, MonthlyEmployerCost = vipFam.MonthlyEmployerCost, MonthlyEmployeeShare = vipFam.MonthlyEmployeeShare,
                PolicyNumber = "ALZ-2026-VIP-001", Notes = "Executive family inpatient coverage.",
                ApprovalStatus = ApprovalStatus.Approved, CurrentStepOrder = 1, TotalSteps = 1,
                FinalizedAt = DateTime.UtcNow.AddDays(-10), FinalizedBy = "Nadia Kusuma"
            },
            new HrisBenefitEnrollment
            {
                Id = Guid.NewGuid(), DocumentNumber = "BEN-202611-0002",
                CompanyId = nadia.CompanyId, EmployeeId = nadia.Id, BenefitCoverageId = dentPlus.Id,
                EffectiveFrom = new DateTime(2026, 1, 1), EffectiveTo = new DateTime(2026, 12, 31),
                DependentCount = 1, MonthlyEmployerCost = dentPlus.MonthlyEmployerCost, MonthlyEmployeeShare = dentPlus.MonthlyEmployeeShare,
                PolicyNumber = "PRU-2026-DEN-002", Notes = "Annual optical & dental corporate plan.",
                ApprovalStatus = ApprovalStatus.Approved, CurrentStepOrder = 1, TotalSteps = 1,
                FinalizedAt = DateTime.UtcNow.AddDays(-8), FinalizedBy = "Super Administrator"
            },
            new HrisBenefitEnrollment
            {
                Id = Guid.NewGuid(), DocumentNumber = "BEN-202611-0003",
                CompanyId = budi.CompanyId, EmployeeId = budi.Id, BenefitCoverageId = stdInd.Id,
                EffectiveFrom = new DateTime(2026, 11, 1), EffectiveTo = new DateTime(2027, 10, 31),
                DependentCount = 0, MonthlyEmployerCost = stdInd.MonthlyEmployerCost, MonthlyEmployeeShare = stdInd.MonthlyEmployeeShare,
                PolicyNumber = "ALZ-2026-STD-003", Notes = "Standard individual health plan enrollment.",
                ApprovalStatus = ApprovalStatus.Approved, CurrentStepOrder = 1, TotalSteps = 1,
                FinalizedAt = DateTime.UtcNow.AddDays(-5), FinalizedBy = "Nadia Kusuma"
            });

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded HRIS Phase 5 Advanced data: HRIS Analytics menu, 3 Benefit Plans, 5 Coverage Tiers & 3 Approved Enrollments.");
    }
}
